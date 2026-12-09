using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class StocksController(StockQueryService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? warehouseId, int? locationId, bool lowOnly = false, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        return View(await service.ListAsync(search, warehouseId, locationId, lowOnly, page, ct));
    }
    /// <summary>Tồn kho theo đúng bộ lọc đang xem, mỗi sản phẩm một dòng.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(string? search, int? warehouseId, int? locationId, bool lowOnly = false, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        var export = await service.ExportAsync(search, warehouseId, locationId, lowOnly, ct);
        if (export.Rows is null) return TooManyRows();
        string[] headers = ["Mã sản phẩm", "Barcode", "Tên sản phẩm", "Danh mục", "Đơn vị tính", "Tồn thực", "Tồn tối thiểu", "Giá trị tồn (đ)", "Trạng thái"];
        var rows = export.Rows.Select(row => (IReadOnlyList<object?>)[row.Code, row.Barcode, row.Name, row.Category, row.Unit, row.Quantity, row.Minimum, row.Value,
            row.Active ? (row.Quantity < row.Minimum ? "Dưới mức tối thiểu" : "Đang dùng") : "Ngừng sử dụng"]).ToList();
        // Ghi rõ phạm vi: số tồn chỉ tính trong kho/vị trí đã lọc.
        rows.Add([.. new object?[headers.Length]]);
        rows.Add(["Phạm vi tồn", export.Location ?? export.Warehouse ?? "Tất cả kho", .. new object?[headers.Length - 2]]);
        rows.Add(["Tổng giá trị tồn (đ)", null, null, null, null, null, null, export.Rows.Sum(row => row.Value), null]);
        return Excel("Ton kho", "ton-kho", headers, rows);
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }
}
