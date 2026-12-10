using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace QuanLyKhoKCN.Services;

/// <param name="Name">Tên trang tính cố định trong mã nguồn (tối đa 31 ký tự, không chứa : \ / ? * [ ]).</param>
/// <param name="TextColumns">Chỉ số cột (từ 0) định dạng Text.</param>
public sealed record XlsxSheet(string Name, IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows,
    IReadOnlySet<int> TextColumns, IReadOnlyList<int>? Widths = null);

/// <summary>Tạo tệp .xlsx một trang tính. Chữ được ghi là văn bản nên Excel không chạy nội dung như công thức.</summary>
public static class SimpleXlsx
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Header = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";
    private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Package = "http://schemas.openxmlformats.org/package/2006";

    /// <param name="sheetName">Tên cố định trong mã nguồn, không lấy từ người dùng.</param>
    public static byte[] Create(string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(zip, "[Content_Types].xml", $"{Header}<Types xmlns=\"{Package}/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"{ContentType}.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
            Write(zip, "_rels/.rels", $"{Header}<Relationships xmlns=\"{Package}/relationships\"><Relationship Id=\"rId1\" Type=\"{Office}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Write(zip, "xl/workbook.xml", $"{Header}<workbook xmlns=\"{Main}\" xmlns:r=\"{Office}\"><sheets><sheet name=\"{sheetName}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Write(zip, "xl/_rels/workbook.xml.rels", $"{Header}<Relationships xmlns=\"{Package}/relationships\"><Relationship Id=\"rId1\" Type=\"{Office}/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
            using var sheet = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
            using var xml = XmlWriter.Create(sheet, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
            xml.WriteStartDocument(true);
            xml.WriteStartElement("worksheet", Main);
            xml.WriteStartElement("cols", Main);
            xml.WriteStartElement("col", Main);
            xml.WriteAttributeString("min", "1");
            xml.WriteAttributeString("max", headers.Count.ToString(CultureInfo.InvariantCulture));
            xml.WriteAttributeString("width", "20");
            xml.WriteAttributeString("customWidth", "1");
            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteStartElement("sheetData", Main);
            WriteRow(xml, headers);
            foreach (var row in rows) WriteRow(xml, row);
            xml.WriteEndElement();
            xml.WriteEndElement();
            xml.WriteEndDocument();
        }
        return stream.ToArray();
    }

    /// <summary>
    /// Tệp nhiều trang tính có dòng tiêu đề in đậm và cố định. Cột trong <see cref="XlsxSheet.TextColumns"/> được định dạng
    /// "Text" để mã như 001 không bị Excel đổi thành số 1 khi người dùng gõ vào.
    /// </summary>
    public static byte[] CreateWorkbook(IReadOnlyList<XlsxSheet> sheets)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var overrides = string.Concat(sheets.Select((_, index) => $"<Override PartName=\"/xl/worksheets/sheet{index + 1}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"));
            Write(zip, "[Content_Types].xml", $"{Header}<Types xmlns=\"{Package}/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"{ContentType}.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>{overrides}</Types>");
            Write(zip, "_rels/.rels", $"{Header}<Relationships xmlns=\"{Package}/relationships\"><Relationship Id=\"rId1\" Type=\"{Office}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            var sheetList = string.Concat(sheets.Select((sheet, index) => $"<sheet name=\"{SecurityElement(sheet.Name)}\" sheetId=\"{index + 1}\" r:id=\"rId{index + 1}\"/>"));
            Write(zip, "xl/workbook.xml", $"{Header}<workbook xmlns=\"{Main}\" xmlns:r=\"{Office}\"><sheets>{sheetList}</sheets></workbook>");
            var relations = string.Concat(sheets.Select((_, index) => $"<Relationship Id=\"rId{index + 1}\" Type=\"{Office}/worksheet\" Target=\"worksheets/sheet{index + 1}.xml\"/>"));
            Write(zip, "xl/_rels/workbook.xml.rels", $"{Header}<Relationships xmlns=\"{Package}/relationships\">{relations}<Relationship Id=\"rId{sheets.Count + 1}\" Type=\"{Office}/styles\" Target=\"styles.xml\"/></Relationships>");
            // Kiểu 0: mặc định; 1: tiêu đề in đậm; 2: định dạng Text (numFmt 49).
            Write(zip, "xl/styles.xml", $"{Header}<styleSheet xmlns=\"{Main}\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"3\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"49\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyNumberFormat=\"1\"/><xf numFmtId=\"49\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\"/></cellXfs></styleSheet>");
            for (var index = 0; index < sheets.Count; index++)
            {
                var sheet = sheets[index];
                using var part = zip.CreateEntry($"xl/worksheets/sheet{index + 1}.xml").Open();
                using var xml = XmlWriter.Create(part, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
                xml.WriteStartDocument(true);
                xml.WriteStartElement("worksheet", Main);
                xml.WriteStartElement("sheetViews", Main);
                xml.WriteStartElement("sheetView", Main);
                xml.WriteAttributeString("workbookViewId", "0");
                if (sheet.Headers.Count > 0)
                {
                    xml.WriteStartElement("pane", Main);
                    xml.WriteAttributeString("ySplit", "1");
                    xml.WriteAttributeString("topLeftCell", "A2");
                    xml.WriteAttributeString("activePane", "bottomLeft");
                    xml.WriteAttributeString("state", "frozen");
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
                xml.WriteEndElement();
                var columns = Math.Max(sheet.Headers.Count, sheet.Rows.Select(row => row.Count).DefaultIfEmpty(0).Max());
                if (columns > 0)
                {
                    xml.WriteStartElement("cols", Main);
                    for (var column = 1; column <= columns; column++)
                    {
                        xml.WriteStartElement("col", Main);
                        xml.WriteAttributeString("min", column.ToString(CultureInfo.InvariantCulture));
                        xml.WriteAttributeString("max", column.ToString(CultureInfo.InvariantCulture));
                        xml.WriteAttributeString("width", (sheet.Widths is { } widths && column <= widths.Count ? widths[column - 1] : 20).ToString(CultureInfo.InvariantCulture));
                        xml.WriteAttributeString("customWidth", "1");
                        if (sheet.TextColumns.Contains(column - 1)) xml.WriteAttributeString("style", "2");
                        xml.WriteEndElement();
                    }
                    xml.WriteEndElement();
                }
                xml.WriteStartElement("sheetData", Main);
                if (sheet.Headers.Count > 0) WriteRow(xml, sheet.Headers, style: "1");
                foreach (var row in sheet.Rows) WriteRow(xml, row);
                xml.WriteEndElement();
                xml.WriteEndElement();
                xml.WriteEndDocument();
            }
        }
        return stream.ToArray();
    }

    private static string SecurityElement(string text) => System.Security.SecurityElement.Escape(text) ?? string.Empty;

    private static void WriteRow(XmlWriter xml, IEnumerable<object?> cells, string? style = null)
    {
        xml.WriteStartElement("row", Main);
        foreach (var cell in cells)
        {
            xml.WriteStartElement("c", Main);
            if (style is not null) xml.WriteAttributeString("s", style);
            if (cell is decimal number) xml.WriteElementString("v", Main, number.ToString(CultureInfo.InvariantCulture));
            else if (cell is not null)
            {
                xml.WriteAttributeString("t", "inlineStr");
                xml.WriteStartElement("is", Main);
                xml.WriteStartElement("t", Main);
                xml.WriteAttributeString("xml", "space", null, "preserve");
                xml.WriteString(Clean(cell.ToString() ?? string.Empty));
                xml.WriteEndElement();
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
    }

    // Bỏ ký tự điều khiển và nửa cặp surrogate mà XML không cho phép.
    private static string Clean(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
            if (!rune.IsBmp || XmlConvert.IsXmlChar((char)rune.Value)) result.Append(rune.ToString());
        return result.ToString();
    }

    private static void Write(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }
}
