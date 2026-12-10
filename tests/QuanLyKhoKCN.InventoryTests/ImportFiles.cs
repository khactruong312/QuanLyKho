using System.IO.Compression;
using System.Net;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>Tạo tệp .xlsx thử cho chức năng nhập Excel: tệp như Excel thật (chuỗi dùng chung, chữ nhiều định dạng), tệp hỏng và tệp độc hại.</summary>
internal static class ImportFiles
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string Pkg = "http://schemas.openxmlformats.org/package/2006";

    internal static readonly string[] ProductHeaders =
        ["Mã sản phẩm *", "Tên sản phẩm *", "Đơn vị tính *", "Danh mục *", "Mã nhà cung cấp", "Giá nhập tham khảo", "Tồn tối thiểu",
         "Tồn tối đa", "Điểm đặt hàng lại", "Hãng sản xuất", "Model", "Quy cách", "Barcode", "Mô tả"];
    internal static readonly string[] OpeningHeaders = ["Mã sản phẩm *", "Mã kho *", "Mã vị trí *", "Số lượng *", "Đơn giá *"];

    /// <summary>
    /// Tệp kiểu Excel thật. Ô bắt đầu bằng "#" là ô số (giá trị thô như Excel lưu, ví dụ #12.500000000000002);
    /// chữ có "|" được ghi thành nhiều đoạn định dạng kèm phiên âm (phải bị bỏ); null là ô trống.
    /// Dòng có chỉ số chẵn không ghi tham chiếu ô (r) để kiểm tra cách suy ra cột.
    /// </summary>
    internal static byte[] Excel(params (string Name, string?[][] Rows)[] sheets)
    {
        var shared = new List<string>();
        var parts = new List<(string, string)>();
        for (var index = 0; index < sheets.Length; index++)
        {
            var xml = new StringBuilder($"<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"{Main}\"><sheetData>");
            for (var row = 0; row < sheets[index].Rows.Length; row++)
            {
                var withReference = row % 2 == 0;
                xml.Append(withReference ? $"<row r=\"{row + 1}\">" : "<row>");
                var cells = sheets[index].Rows[row];
                for (var column = 0; column < cells.Length; column++)
                {
                    var reference = withReference ? $" r=\"{QuanLyKhoKCN.Services.XlsxReader.ColumnName(column)}{row + 1}\"" : "";
                    var cell = cells[column];
                    if (cell is null) { xml.Append($"<c{reference}/>"); continue; }
                    if (cell.StartsWith('#')) { xml.Append($"<c{reference}><v>{cell[1..]}</v></c>"); continue; }
                    shared.Add(cell);
                    xml.Append($"<c{reference} t=\"s\"><v>{shared.Count - 1}</v></c>");
                }
                xml.Append("</row>");
            }
            xml.Append("</sheetData></worksheet>");
            parts.Add(($"xl/worksheets/sheet{index + 1}.xml", xml.ToString()));
        }
        var strings = new StringBuilder($"<?xml version=\"1.0\" encoding=\"UTF-8\"?><sst xmlns=\"{Main}\" count=\"{shared.Count}\">");
        foreach (var text in shared)
        {
            if (!text.Contains('|')) { strings.Append($"<si><t xml:space=\"preserve\">{SecurityElement.Escape(text)}</t></si>"); continue; }
            strings.Append("<si>");
            foreach (var run in text.Split('|')) strings.Append($"<r><rPr><b/></rPr><t xml:space=\"preserve\">{SecurityElement.Escape(run)}</t></r>");
            strings.Append("<rPh sb=\"0\" eb=\"1\"><t>PHIENAM</t></rPh></si>");
        }
        strings.Append("</sst>");
        parts.Add(("xl/sharedStrings.xml", strings.ToString()));
        return Package(sheets.Select(sheet => sheet.Name).ToArray(), parts);
    }

    internal static byte[] Package(string[] sheetNames, IEnumerable<(string Path, string Content)> parts, string? workbook = null)
    {
        var all = new List<(string, string)>(parts)
        {
            ("[Content_Types].xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"{Pkg}/content-types\"><Default Extension=\"xml\" ContentType=\"application/xml\"/></Types>"),
            ("xl/workbook.xml", workbook ?? $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><workbook xmlns=\"{Main}\" xmlns:r=\"{Office}\"><sheets>"
                + string.Concat(sheetNames.Select((name, index) => $"<sheet name=\"{name}\" sheetId=\"{index + 1}\" r:id=\"rId{index + 1}\"/>")) + "</sheets></workbook>"),
            ("xl/_rels/workbook.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"{Pkg}/relationships\">"
                + string.Concat(sheetNames.Select((_, index) => $"<Relationship Id=\"rId{index + 1}\" Type=\"{Office}/worksheet\" Target=\"worksheets/sheet{index + 1}.xml\"/>")) + "</Relationships>")
        };
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (path, content) in all)
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
        return stream.ToArray();
    }

    /// <summary>Trang tính nhỏ khi nén nhưng giải nén ra hơn 50 MB.</summary>
    internal static byte[] Bomb()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in new[]
            {
                ("xl/workbook.xml", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><workbook xmlns=\"{Main}\" xmlns:r=\"{Office}\"><sheets><sheet name=\"SanPham\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"),
                ("xl/_rels/workbook.xml.rels", $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"{Pkg}/relationships\"><Relationship Id=\"rId1\" Type=\"{Office}/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>")
            })
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
            using var sheet = new StreamWriter(zip.CreateEntry("xl/worksheets/sheet1.xml", CompressionLevel.SmallestSize).Open(), new UTF8Encoding(false));
            sheet.Write($"<?xml version=\"1.0\" encoding=\"UTF-8\"?><worksheet xmlns=\"{Main}\"><sheetData>");
            var block = new string(' ', 1024 * 1024);
            for (var megabyte = 0; megabyte < 60; megabyte++) sheet.Write(block);
            sheet.Write("</sheetData></worksheet>");
        }
        return stream.ToArray();
    }

    /// <summary>Các lỗi trong bảng lỗi của trang kiểm tra: (trang, dòng, cột, nội dung).</summary>
    internal static List<(string Sheet, string Row, string Column, string Message)> Issues(string html)
    {
        var table = Regex.Match(html, "<table[^>]*import-issue-table.*?</table>", RegexOptions.Singleline);
        if (!table.Success) return [];
        return Regex.Matches(table.Value, "<tr><td>(.*?)</td><td>(.*?)</td><td>(.*?)</td><td>(.*?)</td></tr>", RegexOptions.Singleline)
            .Select(match => (WebUtility.HtmlDecode(match.Groups[1].Value), WebUtility.HtmlDecode(match.Groups[2].Value), WebUtility.HtmlDecode(match.Groups[3].Value), WebUtility.HtmlDecode(match.Groups[4].Value)))
            .ToList();
    }

    /// <summary>Mã tệp đã kiểm tra trong form Xác nhận; null nếu không được phép nhập.</summary>
    internal static string? Token(string html)
        => Regex.Match(html, "<input type=\"hidden\" name=\"token\" value=\"([0-9a-f-]{36})\"") is { Success: true } match ? match.Groups[1].Value : null;

    /// <summary>Nội dung khung lỗi chung (validation summary), để in ra khi test thất bại.</summary>
    internal static string Summary(string html)
        => Regex.Match(html, "validation-summary[^>]*>(.{0,400})", RegexOptions.Singleline).Groups[1].Value;
}
