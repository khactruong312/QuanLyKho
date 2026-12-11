using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Chốt sổ tháng (chỉ Quản trị viên). Địa chỉ một tháng dùng dạng yyyy-MM, ví dụ /MonthCloses/Details/2026-11.</summary>
[Authorize(Policy = AppPermissions.CloseMonths)]
public sealed class MonthClosesController(MonthCloseService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await service.ListAsync(ct));

    [HttpGet]
    public async Task<IActionResult> Details(string? id, CancellationToken ct)
    {
        if (!MonthCloseService.TryMonth(id, out var month)) return NotFound();
        var model = await service.DetailsAsync(month, ct);
        return model is null ? NotFound() : View(model);
    }

    /// <summary>Bản đã chốt ra Excel: đúng số liệu lưu lúc chốt, kèm kết quả đối chiếu hiện tại.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(string? id, CancellationToken ct)
    {
        if (!MonthCloseService.TryMonth(id, out var month)) return NotFound();
        var model = await service.DetailsAsync(month, ct);
        if (model is null) return NotFound();
        string[] headers = ["Mã sản phẩm", "Tên sản phẩm", "Đơn vị", "Kho", "Tồn đầu - SL", "Tồn đầu - Giá trị (đ)", "Nhập - SL", "Nhập - Giá trị (đ)",
            "Xuất - SL", "Xuất - Giá trị (đ)", "Bộ phận trả - SL", "Bộ phận trả - Giá trị (đ)", "Trả NCC - SL", "Trả NCC - Giá trị (đ)", "Điều chỉnh - SL", "Điều chỉnh - Giá trị (đ)", "Chuyển kho - SL", "Chuyển kho - Giá trị (đ)", "Tồn cuối - SL", "Tồn cuối - Giá trị (đ)"];
        var rows = model.Rows.Select(row => (IReadOnlyList<object?>)[row.Code, row.Name, row.Unit, row.Warehouse, row.OpeningQuantity, row.OpeningValue,
            row.ReceivedQuantity, row.ReceivedValue, row.IssuedQuantity, row.IssuedValue,
            row.DepartmentReturnedQuantity, row.DepartmentReturnedValue, row.SupplierReturnedQuantity, row.SupplierReturnedValue, row.AdjustedQuantity, row.AdjustedValue,
            row.TransferredQuantity, row.TransferredValue, row.ClosingQuantity, row.ClosingValue]).ToList();
        var blank = new object?[headers.Length];
        rows.Add(["Tổng giá trị", null, null, null, null, model.Rows.Sum(row => row.OpeningValue), null, model.Rows.Sum(row => row.ReceivedValue), null, model.Rows.Sum(row => row.IssuedValue),
            null, model.Rows.Sum(row => row.DepartmentReturnedValue), null, model.Rows.Sum(row => row.SupplierReturnedValue),
            null, model.Rows.Sum(row => row.AdjustedValue), null, model.Rows.Sum(row => row.TransferredValue), null, model.Rows.Sum(row => row.ClosingValue)]);
        void Note(string label, string value) => rows.Add([label, value, .. blank[2..]]);
        rows.Add(blank);
        Note("Tháng", MonthCloseService.Label(month));
        Note("Chốt sổ lúc", model.ClosedAt.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture) + " bởi " + model.ClosedBy);
        Note("Đối chiếu hiện tại", model.Check.Matches ? "Khớp bản đã chốt" : $"LỆCH {model.Check.Mismatches} dòng so với bản đã chốt: {string.Join(", ", model.Check.Examples)}");
        return File(SimpleXlsx.Create("Chot so", headers, rows), SimpleXlsx.ContentType, $"chot-so-{month:yyyyMM}.xlsx");
    }

    [HttpPost]
    public async Task<IActionResult> Close(string? month, CancellationToken ct)
    {
        var result = await service.CloseAsync(month, ct);
        if (result.Succeeded) TempData["Success"] = $"Đã chốt sổ tháng {MonthLabel(month)}. Bản chốt đã được lưu để đối chiếu sau này.";
        else TempData["Error"] = string.Join(" ", result.Errors);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Reopen([FromRoute] string? id, string? reason, CancellationToken ct)
    {
        var result = await service.ReopenAsync(id, reason, ct);
        if (result.NotFound) return NotFound();
        if (result.Succeeded)
        {
            TempData["Success"] = $"Đã mở lại sổ tháng {MonthLabel(id)}. Có thể chốt lại khi cần.";
            return RedirectToAction(nameof(Index));
        }
        // Hiện lỗi ngay dưới ô lý do và giữ nguyên chữ đã gõ.
        MonthCloseService.TryMonth(id, out var month);
        var model = await service.DetailsAsync(month, ct);
        if (model is null) return NotFound();
        ViewData["ReopenReason"] = reason;
        ViewData["ReopenError"] = string.Join(" ", result.Errors);
        return View(nameof(Details), model);
    }

    private static string MonthLabel(string? text) => MonthCloseService.TryMonth(text, out var month) ? MonthCloseService.Label(month) : text ?? "";
}
