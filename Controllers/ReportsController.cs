using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class ReportsController(StockReportService service) : CatalogControllerBase
{
    [HttpGet]
    public Task<IActionResult> Index(StockReportFilter filter, CancellationToken ct) => ReportAsync(filter, report => View(report), ct);

    [HttpGet]
    public Task<IActionResult> Print(StockReportFilter filter, CancellationToken ct) => ReportAsync(filter, report => View(report), ct);

    [HttpGet]
    public Task<IActionResult> Export(StockReportFilter filter, CancellationToken ct) => ReportAsync(filter, Excel, ct);

    private async Task<IActionResult> ReportAsync(StockReportFilter filter, Func<StockReport, IActionResult> result, CancellationToken ct)
    {
        if (!ModelState.IsValid || filter.From > filter.To) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        return result(await service.GetAsync(filter, ct));
    }

    private FileContentResult Excel(StockReport report)
    {
        string[] headers = ["Mã sản phẩm", "Tên sản phẩm", "Danh mục", "Đơn vị", "Tồn đầu kỳ - SL", "Tồn đầu kỳ - Giá trị (đ)", "Nhập - SL", "Nhập - Giá trị (đ)",
            "Xuất - SL", "Xuất - Giá trị (đ)", "Điều chỉnh - SL", "Điều chỉnh - Giá trị (đ)", "Chuyển kho - SL", "Chuyển kho - Giá trị (đ)",
            "Tồn cuối kỳ - SL", "Tồn cuối kỳ - Giá trị (đ)"];
        var rows = report.Rows.Select(row => (IReadOnlyList<object?>)
        [
            row.Code, row.Name, row.Category, row.Unit, row.Opening.Quantity, row.Opening.Value, row.Received.Quantity, row.Received.Value,
            row.Issued.Quantity, row.Issued.Value, row.Adjusted.Quantity, row.Adjusted.Value, row.Transferred.Quantity, row.Transferred.Value,
            row.Closing.Quantity, row.Closing.Value
        ]).ToList();
        var totals = report.Totals;
        rows.Add(["Tổng giá trị", null, null, null, null, totals.Opening, null, totals.Received, null, totals.Issued, null, totals.Adjusted, null, totals.Transferred, null, totals.Closing]);
        // Ghi lại bộ lọc trong tệp để người nhận biết số liệu thuộc phạm vi nào.
        void Note(string label, string value) => rows.Add([label, value, .. new object?[headers.Length - 2]]);
        Note("Kỳ báo cáo", $"{report.From.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)} - {report.To.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}");
        Note("Kho", report.Warehouse ?? "Tất cả");
        Note("Danh mục", report.Category ?? "Tất cả");
        if (report.Filter.Search is { } search) Note("Tìm kiếm", search);
        if (report.Mismatches.Count > 0) Note("CẢNH BÁO", $"{report.Mismatches.Count} sản phẩm có lịch sử không khớp tồn hiện tại. Kiểm tra trước khi sử dụng số liệu.");
        return File(SimpleXlsx.Create("Nhap xuat ton", headers, rows), SimpleXlsx.ContentType, $"nhap-xuat-ton-{report.From:yyyyMMdd}-{report.To:yyyyMMdd}.xlsx");
    }
}
