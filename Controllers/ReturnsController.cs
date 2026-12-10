using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>
/// Phiếu trả hàng: bộ phận trả lại vật tư thừa (từ phiếu xuất) và trả nhà cung cấp hàng lỗi (từ phiếu nhập).
/// Quản trị viên và Thủ kho lập, phiếu xác nhận ngay khi lưu; chỉ Quản trị viên hủy được.
/// </summary>
[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class ReturnsController(ReturnService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(string? search, LoaiPhieuTra? kind, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default)
    {
        if (!FilterValid(kind, status, from, to)) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        return View(await service.ListAsync(search, kind, warehouseId, status, from, to, page, ct));
    }

    /// <summary>Mọi dòng hàng của các phiếu trả khớp bộ lọc đang xem.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(string? search, LoaiPhieuTra? kind, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        if (!FilterValid(kind, status, from, to)) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        var lines = await service.ExportAsync(search, kind, warehouseId, status, from, to, ct);
        if (lines is null) return TooManyRows();
        string[] headers = ["Mã phiếu", "Ngày lập", "Loại", "Trạng thái", "Kho", "Phiếu gốc", "Bộ phận/Nhà cung cấp", "Mã sản phẩm", "Tên sản phẩm", "Đơn vị tính",
            "Vị trí", "Số lượng", "Đơn giá (đ)", "Thành tiền (đ)"];
        var rows = lines.Select(line => (IReadOnlyList<object?>)[line.Code, Time(line.CreatedAt), ReturnLabels.Kind(line.Kind), ReturnLabels.Status(line.Status), line.Warehouse,
            line.SourceCode, line.Partner, line.ProductCode, line.ProductName, line.Unit, line.Location, line.Quantity, line.Price, line.Total]);
        return Excel("Tra hang", "tra-hang", headers, rows);
    }

    /// <summary>Bộ phận trả lại vật tư đã nhận theo phiếu xuất <paramref name="id"/>.</summary>
    [HttpGet]
    public Task<IActionResult> FromIssue(int id, CancellationToken ct) => Starter(LoaiPhieuTra.BoPhanTraLai, id, ct);

    [HttpPost]
    public Task<IActionResult> FromIssue([FromRoute] int id, ReturnEdit model, CancellationToken ct) => Save(LoaiPhieuTra.BoPhanTraLai, id, model, ct);

    /// <summary>Trả nhà cung cấp hàng đã nhận theo phiếu nhập <paramref name="id"/>.</summary>
    [HttpGet]
    public Task<IActionResult> FromReceipt(int id, CancellationToken ct) => Starter(LoaiPhieuTra.TraNhaCungCap, id, ct);

    [HttpPost]
    public Task<IActionResult> FromReceipt([FromRoute] int id, ReturnEdit model, CancellationToken ct) => Save(LoaiPhieuTra.TraNhaCungCap, id, model, ct);

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = id <= 0 ? null : await service.DetailsAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, Authorize(Policy = AppPolicies.CancelConfirmedDocuments)]
    public async Task<IActionResult> Cancel([FromRoute] int id, string? rowVersion, string? reason, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        var result = await service.CancelAsync(id, rowVersion, reason, ct);
        if (result.NotFound) return NotFound();
        if (result.Succeeded) { TempData["Success"] = "Đã hủy phiếu trả hàng. Tồn kho đã trở về như trước khi trả."; return RedirectToAction(nameof(Details), new { id }); }
        ShowErrors(result);
        return View(nameof(Details), await service.DetailsAsync(id, ct));
    }

    private async Task<IActionResult> Starter(LoaiPhieuTra kind, int id, CancellationToken ct)
    {
        if (id <= 0) return NotFound();
        var model = await service.StarterAsync(kind, id, ct);
        if (model is not null) return View("Create", model);
        // Phiếu có nhưng không trả được nữa (chưa xác nhận, đã hủy hoặc đã trả hết): quay lại phiếu gốc kèm lời giải thích.
        TempData["Error"] = "Phiếu này không còn trả hàng được: phiếu phải đã xác nhận, chưa hủy và còn dòng chưa trả hết.";
        return RedirectToAction("Details", ReturnLabels.SourceController(kind), new { id });
    }

    private async Task<IActionResult> Save(LoaiPhieuTra kind, int id, ReturnEdit model, CancellationToken ct)
    {
        if (id <= 0) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await service.CreateAsync(kind, id, model, ct);
            if (result.NotFound) return NotFound();
            if (result.Succeeded)
            {
                TempData["Success"] = kind == LoaiPhieuTra.BoPhanTraLai
                    ? "Đã nhận trả lại. Hàng đã cộng vào tồn theo giá đã xuất cho bộ phận."
                    : "Đã trả nhà cung cấp. Hàng đã trừ khỏi tồn theo giá mua của phiếu nhập.";
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            ShowErrors(result);
        }
        if (!await service.PopulateAsync(kind, id, model, ct))
        {
            TempData["Error"] = "Phiếu gốc không còn trả hàng được. Có thể phiếu vừa bị hủy.";
            return RedirectToAction("Details", ReturnLabels.SourceController(kind), new { id });
        }
        return View("Create", model);
    }

    private bool FilterValid(LoaiPhieuTra? kind, TrangThaiChungTu? status, DateOnly? from, DateOnly? to)
        => ModelState.IsValid && (!kind.HasValue || Enum.IsDefined(kind.Value)) && (!status.HasValue || ReturnList.Statuses.Contains(status.Value))
            && !(from.HasValue && to.HasValue && from > to);
}
