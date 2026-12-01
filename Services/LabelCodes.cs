using System.Text;
using QRCoder;
using QuanLyKhoKCN.Models.ViewModels;

namespace QuanLyKhoKCN.Services;

/// <summary>Sinh Code 128 (bộ ký tự B) và QR dạng SVG cho tem sản phẩm.</summary>
public static class LabelCodes
{
    // Máy in nhiệt 203 dpi cần ít nhất 2 chấm (khoảng 0,25 mm) cho một vạch để đầu đọc nhận được.
    private const double MinimumModule = 0.25;
    private const int QuietZone = 10, StartB = 104, Stop = 106;

    // Độ rộng vạch đen/trắng xen kẽ của 107 ký hiệu Code 128.
    private static readonly string[] Patterns = (
        "212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 " +
        "123122 123221 223211 221132 221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 " +
        "232121 111323 131123 131321 112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 " +
        "313121 211331 231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 " +
        "111422 121124 121421 141122 141221 112214 112412 122114 122411 142112 142211 241211 221114 413111 241112 134111 " +
        "111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 " +
        "114311 411113 411311 113141 114131 311141 411131 211412 211214 211232 2331112").Split(' ');

    public static string QrText(Guid scanCode) => scanCode.ToString("N").ToUpperInvariant();

    /// <summary>Mã vạch có đủ rộng để quét trên khổ tem đã chọn hay không.</summary>
    public static bool BarcodeFits(string text, LabelSize size, LabelCode code)
    {
        var width = (size, code) switch
        {
            (LabelSize.Large, LabelCode.Both) => 62d, (LabelSize.Large, _) => 92d,
            (_, LabelCode.Both) => 29d, _ => 45d
        };
        return CanEncode(text) && width / Modules(text) >= MinimumModule;
    }

    public static string? Barcode(string text)
    {
        if (!CanEncode(text)) return null;
        var symbols = new List<int> { StartB };
        symbols.AddRange(text.Select(character => character - 32));
        symbols.Add((StartB + text.Select((character, index) => (character - 32) * (index + 1)).Sum()) % 103);
        symbols.Add(Stop);

        var svg = new StringBuilder($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Modules(text)} 40\" width=\"{Modules(text) * 2}\" height=\"80\" preserveAspectRatio=\"none\" shape-rendering=\"crispEdges\"><rect width=\"100%\" height=\"100%\" fill=\"#fff\"/><path d=\"");
        var x = QuietZone;
        foreach (var pattern in symbols.Select(symbol => Patterns[symbol]))
            for (var index = 0; index < pattern.Length; index++)
            {
                var width = pattern[index] - '0';
                if (index % 2 == 0) svg.Append($"M{x} 0h{width}v40h-{width}z");
                x += width;
            }
        return svg.Append("\" fill=\"#000\"/></svg>").ToString();
    }

    public static string Qr(string text, string color = "#000000")
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        using var qr = new SvgQRCode(data);
        return qr.GetGraphic(6, color, "#ffffff");
    }

    public static string DataUri(string svg) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));

    private static bool CanEncode(string text) => text.Length is > 0 and <= 80 && text.All(character => character is >= ' ' and <= '~');
    // Bắt đầu + dữ liệu + kiểm tra (11 đơn vị mỗi ký hiệu) + kết thúc (13) + lề trắng hai bên.
    private static int Modules(string text) => 11 * (text.Length + 2) + 13 + 2 * QuietZone;
}
