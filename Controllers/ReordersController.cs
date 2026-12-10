using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Hàng cần đặt thêm (chỉ đọc). Có giá nên chỉ Quản trị viên và Thủ kho xem.</summary>
[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class ReordersController(ReorderService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(ReorderFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        return View(await service.ListAsync(filter, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Export(ReorderFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        var rows = await service.ExportAsync(filter, ct);
        string[] headers = ["Mã sản phẩm", "Tên sản phẩm", "Danh mục", "Đơn vị tính", "Tồn hiện tại", "Đã duyệt chờ xuất", "Đang nhập (phiếu nháp)", "Dự kiến còn",
            "Tồn kho tối thiểu", "Điểm đặt hàng lại", "Tồn kho tối đa", "Gợi ý đặt thêm", "Nhà cung cấp", "Nguồn nhà cung cấp", "Đơn giá (đ)", "Nguồn giá", "Thành tiền ước tính (đ)"];
        var table = rows.Select(row => (IReadOnlyList<object?>)[row.Code, row.Name, row.Category, row.Unit, row.Stock, row.Reserved, row.Incoming, row.Projected,
            row.Minimum, row.ReorderPoint, row.Maximum, row.Suggested, row.Supplier ?? "Chưa có", row.SupplierSource, row.Price, row.PriceSource, row.EstimatedCost]).ToList();
        table.Add([.. new object?[headers.Length]]);
        table.Add(["Tổng tiền ước tính (đ)", .. new object?[headers.Length - 2], rows.Sum(row => row.EstimatedCost ?? 0)]);
        table.Add(["Cách tính", "Dự kiến còn = Tồn hiện tại − Đã duyệt chờ xuất + Đang nhập. Gợi ý đặt thêm đưa Dự kiến còn lên Tồn kho tối đa (chưa có Tồn kho tối đa thì lên mức đặt hàng).",
            .. new object?[headers.Length - 2]]);
        return Excel("Can dat hang", "can-dat-hang", headers, table);
    }
}
