using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace QuanLyKhoKCN.Services;

/// <summary>Ô đã đọc: chữ (đã cắt khoảng trắng hai đầu) hoặc số Excel (đã làm tròn 15 chữ số như Excel hiển thị).</summary>
public sealed record XlsxCell(string? Text, decimal? Number)
{
    public bool IsEmpty => Number is null && string.IsNullOrEmpty(Text);
}

/// <summary>Một dòng có dữ liệu; RowNumber là số dòng người dùng thấy trong Excel.</summary>
public sealed record XlsxRow(int RowNumber, IReadOnlyDictionary<int, XlsxCell> Cells)
{
    public XlsxCell? this[int column] => Cells.GetValueOrDefault(column);
}

public sealed class XlsxFormatException(string message) : Exception(message);

/// <summary>
/// Đọc tệp .xlsx do người dùng tải lên, không dùng thư viện ngoài. Chống tệp độc hại: giới hạn số mục trong tệp nén,
/// dung lượng sau giải nén của từng phần (tính theo byte thực đọc, không tin kích thước khai báo), cấm DTD,
/// giới hạn số dòng và độ dài ô. Không chạy công thức: ô công thức lấy giá trị Excel đã lưu.
/// </summary>
public static class XlsxReader
{
    public const int MaxEntries = 200;
    public const long MaxPartBytes = 50L * 1024 * 1024;
    public const int MaxCellLength = 32_767;
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>Đọc các trang tính có tên trong <paramref name="sheetNames"/>; trang không có trong tệp thì không có trong kết quả.</summary>
    /// <param name="maxRows">Số dòng có dữ liệu tối đa mỗi trang (kể cả tiêu đề). Vượt quá thì báo lỗi.</param>
    public static Dictionary<string, List<XlsxRow>> Read(Stream input, IReadOnlyCollection<string> sheetNames, int maxRows)
    {
        ZipArchive zip;
        try { zip = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true); }
        catch (InvalidDataException) { throw new XlsxFormatException("Tệp không phải Excel .xlsx hợp lệ. Hãy lưu tệp bằng Excel với định dạng .xlsx."); }
        using (zip)
        {
            if (zip.Entries.Count > MaxEntries) throw new XlsxFormatException("Tệp Excel có cấu trúc bất thường (quá nhiều thành phần).");
            var workbook = Load(zip, "xl/workbook.xml") ?? throw new XlsxFormatException("Tệp không phải Excel .xlsx hợp lệ (thiếu workbook).");
            var relations = Load(zip, "xl/_rels/workbook.xml.rels") ?? throw new XlsxFormatException("Tệp không phải Excel .xlsx hợp lệ (thiếu liên kết trang tính).");
            var targets = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (XmlElement relation in relations.GetElementsByTagName("Relationship"))
                targets[relation.GetAttribute("Id")] = relation.GetAttribute("Target");
            var shared = ReadSharedStrings(zip);
            var result = new Dictionary<string, List<XlsxRow>>(StringComparer.OrdinalIgnoreCase);
            foreach (XmlElement sheet in workbook.GetElementsByTagName("sheet", Main))
            {
                var name = sheet.GetAttribute("name").Trim();
                if (!sheetNames.Contains(name, StringComparer.OrdinalIgnoreCase) || result.ContainsKey(name)) continue;
                if (!targets.TryGetValue(sheet.GetAttribute("id", Office), out var target)) continue;
                var path = target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
                var entry = zip.GetEntry(path.Replace('\\', '/')) ?? throw new XlsxFormatException($"Trang tính \"{name}\" bị hỏng.");
                result[sheetNames.First(item => item.Equals(name, StringComparison.OrdinalIgnoreCase))] = ReadSheet(entry, shared, name, maxRows);
            }
            return result;
        }
    }

    private static List<XlsxRow> ReadSheet(ZipArchiveEntry entry, IReadOnlyList<string> shared, string sheetName, int maxRows)
    {
        var rows = new List<XlsxRow>();
        using var stream = new LimitedStream(entry.Open(), MaxPartBytes);
        using var xml = XmlReader.Create(stream, Settings());
        var nextRow = 1;
        try
        {
            while (xml.ReadToFollowing("row", Main))
            {
                var rowNumber = int.TryParse(xml.GetAttribute("r"), NumberStyles.None, CultureInfo.InvariantCulture, out var r) && r > 0 ? r : nextRow;
                nextRow = rowNumber + 1;
                var cells = new Dictionary<int, XlsxCell>();
                if (!xml.IsEmptyElement)
                {
                    using var rowReader = xml.ReadSubtree();
                    var nextColumn = 0;
                    while (rowReader.ReadToFollowing("c", Main))
                    {
                        var column = ColumnIndex(rowReader.GetAttribute("r")) ?? nextColumn;
                        nextColumn = column + 1;
                        var cell = ReadCell(rowReader, shared);
                        if (!cell.IsEmpty) cells[column] = cell;
                    }
                }
                if (cells.Count == 0) continue;
                if (rows.Count >= maxRows) throw new XlsxFormatException($"Trang \"{sheetName}\" có quá {(maxRows - 1).ToString("N0", CultureInfo.GetCultureInfo("vi-VN"))} dòng dữ liệu. Hãy chia thành nhiều tệp.");
                rows.Add(new(rowNumber, cells));
            }
        }
        catch (XmlException) { throw new XlsxFormatException($"Trang tính \"{sheetName}\" bị hỏng hoặc không đúng định dạng."); }
        return rows;
    }

    private static XlsxCell ReadCell(XmlReader cell, IReadOnlyList<string> shared)
    {
        var type = cell.GetAttribute("t");
        if (cell.IsEmptyElement) return new(null, null);
        string? value = null; string? inline = null;
        using var reader = cell.ReadSubtree();
        reader.Read(); // Đứng tại <c>.
        var depth = reader.Depth;
        reader.Read();
        while (!reader.EOF && reader.Depth > depth)
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == Main && reader.LocalName == "v") { value = reader.ReadElementContentAsString(); continue; }
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == Main && reader.LocalName == "is") { inline = ReadText(reader); continue; }
            if (reader.NodeType == XmlNodeType.Element) { reader.Skip(); continue; } // Ví dụ <f>: không chạy công thức.
            reader.Read();
        }
        switch (type)
        {
            case "s":
                return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < shared.Count
                    ? Text(shared[index]) : throw new XlsxFormatException("Tệp Excel bị hỏng (chuỗi dùng chung không hợp lệ).");
            case "inlineStr": return Text(inline);
            case "str": return Text(value);           // Kết quả chữ của công thức.
            case "b": return Text(value == "1" ? "TRUE" : value == "0" ? "FALSE" : value);
            case "e": return Text(value);             // Lỗi công thức như #N/A: để kiểm tra báo "không hợp lệ".
            default:
                if (string.IsNullOrWhiteSpace(value)) return new(null, null);
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || double.IsNaN(number) || double.IsInfinity(number))
                    return Text(value);
                // Excel lưu số thực nhị phân (ví dụ 1,123 thành 1.1230000000000001) nhưng chỉ hiển thị 15 chữ số.
                var rounded = number.ToString("G15", CultureInfo.InvariantCulture);
                return decimal.TryParse(rounded, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact) ? new(rounded, exact) : Text(value);
        }
    }

    private static XlsxCell Text(string? text)
    {
        text = text?.Trim();
        if (text is { Length: > MaxCellLength }) throw new XlsxFormatException("Tệp có ô quá dài (hơn 32.767 ký tự).");
        return new(string.IsNullOrEmpty(text) ? null : text, null);
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var result = new List<string>();
        var entry = zip.GetEntry("xl/sharedStrings.xml");
        if (entry is null) return result;
        using var stream = new LimitedStream(entry.Open(), MaxPartBytes);
        using var xml = XmlReader.Create(stream, Settings());
        try
        {
            while (xml.ReadToFollowing("si", Main))
            {
                if (xml.IsEmptyElement) { result.Add(string.Empty); continue; }
                using var item = xml.ReadSubtree();
                item.Read(); // Đứng tại <si>.
                result.Add(ReadText(item));
            }
        }
        catch (XmlException) { throw new XlsxFormatException("Tệp Excel bị hỏng (chuỗi dùng chung không đọc được)."); }
        return result;
    }

    /// <summary>
    /// Reader đứng tại phần tử chứa (&lt;si&gt; hoặc &lt;is&gt;). Ghép mọi &lt;t&gt; (kể cả chữ nhiều định dạng &lt;r&gt;),
    /// bỏ phần phiên âm &lt;rPh&gt;. Khi xong, reader đứng sau phần tử chứa.
    /// </summary>
    private static string ReadText(XmlReader reader)
    {
        var text = new StringBuilder();
        var depth = reader.Depth;
        if (reader.IsEmptyElement) { reader.Read(); return string.Empty; }
        reader.Read();
        while (!reader.EOF && reader.Depth > depth)
        {
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == Main && reader.LocalName == "rPh") { reader.Skip(); continue; }
            if (reader.NodeType == XmlNodeType.Element && reader.NamespaceURI == Main && reader.LocalName == "t")
            {
                text.Append(reader.ReadElementContentAsString());
                if (text.Length > MaxCellLength) throw new XlsxFormatException("Tệp có ô quá dài (hơn 32.767 ký tự).");
                continue;
            }
            reader.Read();
        }
        if (!reader.EOF && reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth) reader.Read();
        return text.ToString();
    }

    private static XmlDocument? Load(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path);
        if (entry is null) return null;
        using var stream = new LimitedStream(entry.Open(), 5L * 1024 * 1024);
        using var xml = XmlReader.Create(stream, Settings());
        var document = new XmlDocument { XmlResolver = null };
        try { document.Load(xml); }
        catch (XmlException) { throw new XlsxFormatException("Tệp không phải Excel .xlsx hợp lệ."); }
        return document;
    }

    private static XmlReaderSettings Settings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true,
        MaxCharactersInDocument = MaxPartBytes, MaxCharactersFromEntities = 0
    };

    /// <summary>"BC12" → 54 (từ 0). Null nếu không có tham chiếu.</summary>
    public static int? ColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference)) return null;
        var column = 0;
        foreach (var character in reference)
        {
            if (character is >= 'A' and <= 'Z') column = column * 26 + (character - 'A' + 1);
            else if (character is >= 'a' and <= 'z') column = column * 26 + (character - 'a' + 1);
            else break;
            if (column > 16_384) throw new XlsxFormatException("Tệp Excel có tham chiếu ô không hợp lệ.");
        }
        return column == 0 ? null : column - 1;
    }

    public static string ColumnName(int index)
    {
        var name = string.Empty;
        for (var value = index + 1; value > 0; value = (value - 1) / 26) name = (char)('A' + (value - 1) % 26) + name;
        return name;
    }

    /// <summary>Đếm byte thực sự giải nén; vượt giới hạn thì dừng (chống "zip bomb" khai báo kích thước giả).</summary>
    private sealed class LimitedStream(Stream inner, long limit) : Stream
    {
        private long read;
        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = inner.Read(buffer, offset, count);
            read += n;
            if (read > limit) throw new XlsxFormatException("Tệp Excel quá lớn sau khi giải nén.");
            return n;
        }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => read; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
    }
}
