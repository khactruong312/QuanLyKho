using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Báo cáo tiêu hao theo bộ phận (chỉ đọc). Có giá trị nên chỉ Quản trị viên và Thủ kho xem.</summary>
[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class ConsumptionController(ConsumptionService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(ConsumptionFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc/tháng không hợp lệ.");
        return View(await service.GetAsync(filter, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Export(ConsumptionFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc/tháng không hợp lệ.");
        var report = await service.GetAsync(filter, ct);
        string Label(DateOnly month) => month.ToString("MM/yyyy", CultureInfo.InvariantCulture);
        var (month, previous) = (Label(report.Month), Label(report.PreviousMonth));
        string[] headers = ["Bộ phận", "Mã sản phẩm", "Tên sản phẩm", "Danh mục", "Đơn vị tính", $"SL tháng {month}", $"Giá trị tháng {month} (đ)",
            $"SL tháng {previous}", $"Giá trị tháng {previous} (đ)", "Chênh lệch giá trị (đ)"];
        var blank = new object?[headers.Length];
        var rows = report.Lines.Select(line => (IReadOnlyList<object?>)[line.Department, line.Code, line.Name, line.Category, line.Unit,
            line.Quantity, line.Value, line.PreviousQuantity, line.PreviousValue, line.Value - line.PreviousValue]).ToList();
        void Row(params object?[] cells) => rows.Add([.. cells, .. blank[cells.Length..]]);

        // Tổng theo bộ phận: cột giá trị đặt đúng dưới cột giá trị của phần chi tiết.
        Row();
        Row("TỔNG THEO BỘ PHẬN", "Mã bộ phận", "Số phiếu xuất");
        foreach (var department in report.Departments)
            Row(department.Name, department.Code, (decimal)department.Documents, null, null, null, department.Value, null, department.Previous, department.Change);
        Row("Tổng cộng", null, (decimal)report.Departments.Sum(row => row.Documents), null, null, null, report.Total, null, report.PreviousTotal, report.Total - report.PreviousTotal);

        Row();
        Row([$"{report.Months.Count} THÁNG GẦN NHẤT (đ)", .. report.Months.Select(Label)]);
        foreach (var department in report.Departments) Row([department.Name, .. department.Trend.Cast<object?>()]);
        Row(["Tổng cộng", .. report.Months.Select((_, index) => (object?)report.Departments.Sum(row => row.Trend[index]))]);

        Row();
        Row("Tháng", month);
        Row("Kho", report.Warehouse ?? "Tất cả");
        Row("Bộ phận", report.Department ?? "Tất cả");
        Row("Danh mục", report.Category ?? "Tất cả");
        Row("Cách tính", "Phiếu xuất đã xác nhận, theo giá vốn lúc xuất. Phiếu xuất bị hủy sau xác nhận được trừ lại ở tháng hủy. Không tính chuyển kho và kiểm kê.");
        return File(SimpleXlsx.Create("Tieu hao", headers, rows), SimpleXlsx.ContentType, $"tieu-hao-bo-phan-{report.Month:yyyyMM}.xlsx");
    }
}
