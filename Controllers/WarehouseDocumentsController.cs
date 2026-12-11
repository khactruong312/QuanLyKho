using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Phiếu nhập và phiếu xuất. Quyền đặt ở lớp con: Nhập kho cho phiếu nhập, Xuất kho cho phiếu xuất.</summary>
public abstract class WarehouseDocumentsController(InventoryDocumentService service) : CatalogControllerBase
{
    protected abstract WarehouseDocumentKind Kind { get; }
    protected InventoryDocumentService Service { get; } = service;
    protected const string Folder = "~/Views/WarehouseDocuments/";
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || (status.HasValue && !Enum.IsDefined(status.Value)) || (from.HasValue && to.HasValue && from > to)) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        return View(Folder + "Index.cshtml", await Service.ListAsync(Kind, search, warehouseId, status, from, to, page, ct));
    }
    /// <summary>Mọi dòng hàng của các phiếu khớp bộ lọc đang xem, mỗi dòng hàng một dòng Excel.</summary>
    [HttpGet]
    public async Task<IActionResult> Export(string? search, int? warehouseId, TrangThaiChungTu? status, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || (status.HasValue && !Enum.IsDefined(status.Value)) || (from.HasValue && to.HasValue && from > to)) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        var lines = await Service.ExportAsync(Kind, search, warehouseId, status, from, to, ct);
        if (lines is null) return TooManyRows();
        var receipt = Kind == WarehouseDocumentKind.Receipt;
        List<string> headers = ["Mã phiếu", "Ngày tạo", "Ngày xác nhận", "Trạng thái", "Kho", receipt ? "Nhà cung cấp" : "Bộ phận nhận"];
        if (!receipt) headers.Add("Yêu cầu cấp phát");
        headers.AddRange(["Mã sản phẩm", "Tên sản phẩm", "Đơn vị tính", "Vị trí", "Số lượng", receipt ? "Đơn giá (đ)" : "Giá xuất (đ)", "Thành tiền (đ)"]);
        var rows = lines.Select(line =>
        {
            // Giá xuất chỉ được chốt khi xác nhận; phiếu nháp/đã hủy nháp để trống thay vì ghi 0.
            var priced = receipt || WarehouseLabels.Posted(line.Status);
            List<object?> cells = [line.Code, Time(line.CreatedAt), Time(line.ConfirmedAt), WarehouseLabels.Status(line.Status), line.Warehouse, line.Partner];
            if (!receipt) cells.Add(line.Request);
            cells.AddRange([line.ProductCode, line.ProductName, line.Unit, line.Location, line.Quantity, priced ? line.Price : null, priced ? line.Total : null]);
            return (IReadOnlyList<object?>)cells;
        });
        return Excel(receipt ? "Phieu nhap" : "Phieu xuat", receipt ? "phieu-nhap" : "phieu-xuat", headers, rows);
    }
    [HttpGet]
    public async Task<IActionResult> Scan(string? code, CancellationToken ct) => Json(await Service.ScanAsync(Kind, code, ct));
    /// <param name="productId">Sản phẩm điền sẵn vào dòng đầu (từ trang In &amp; Quét). Không dùng được thì bỏ qua.</param>
    /// <param name="locationId">Vị trí điền sẵn cho dòng đó; kho của phiếu lấy theo vị trí.</param>
    /// <param name="copyFrom">Phiếu cũ cần lập lại (thường là phiếu vừa hủy): chép kho, đối tác, ghi chú và dòng hàng.</param>
    [HttpGet]
    public async Task<IActionResult> Create(int? productId, int? locationId, int? copyFrom, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Sản phẩm, vị trí hoặc phiếu nguồn không hợp lệ.");
        ModelState.Clear(); // Giá trị trên đường dẫn không được hiện thành giá trị của form.
        if (copyFrom is { } source)
        {
            var copy = await Service.CopyAsync(Kind, source, ct);
            return copy is null ? NotFound() : View(Folder + "Edit.cshtml", copy);
        }
        return View(Folder + "Edit.cshtml", await Service.StarterAsync(Kind, productId, locationId, ct));
    }
    [HttpPost]
    public async Task<IActionResult> Create(WarehouseDocumentEdit model, CancellationToken ct)
    {
        if (model.Id != 0) return BadRequest();
        return await Save(model, ct);
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var model = id <= 0 ? null : await Service.EditorAsync(Kind, id, ct);
        return model is null ? NotFound() : View(Folder + "Edit.cshtml", model);
    }
    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, WarehouseDocumentEdit model, CancellationToken ct)
    {
        if (id <= 0 || id != model.Id) return BadRequest();
        return await Save(model, ct);
    }
    protected async Task<IActionResult> Save(WarehouseDocumentEdit model, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var result = await Service.SaveAsync(Kind, model, ct);
            if (result.NotFound) return NotFound();
            if (result.Succeeded) { TempData["Success"] = "Đã lưu phiếu nháp. Tồn kho chỉ thay đổi khi xác nhận."; return RedirectToAction(nameof(Details), new { id = result.Id }); }
            ShowErrors(result);
        }
        await Service.PopulateAsync(Kind, model, ct);
        return View(Folder + "Edit.cshtml", model);
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await Service.DetailsAsync(Kind, id, ct);
        return model is null ? NotFound() : View(Folder + "Details.cshtml", model);
    }
    [HttpGet]
    public async Task<IActionResult> Print(int id, CancellationToken ct)
    {
        var model = await Service.DetailsAsync(Kind, id, ct);
        return model is null ? NotFound() : View(Folder + "Print.cshtml", model);
    }
    [HttpPost]
    public async Task<IActionResult> Confirm([FromRoute] int id, string? rowVersion, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await Service.ConfirmAsync(Kind, id, rowVersion, ct), "Phiếu đã xác nhận. Tồn kho đã được cập nhật một lần.", ct);
    }
    [HttpPost]
    public async Task<IActionResult> Cancel([FromRoute] int id, string? rowVersion, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await Service.CancelAsync(Kind, id, rowVersion, ct), "Đã hủy phiếu nháp.", ct);
    }
    /// <summary>Hủy phiếu đã xác nhận vì lập sai: tồn trở về như trước khi xác nhận.</summary>
    [HttpPost, Authorize(Policy = AppPermissions.CancelConfirmed)]
    public async Task<IActionResult> CancelConfirmed([FromRoute] int id, string? rowVersion, string? reason, CancellationToken ct)
    {
        if (id <= 0 || !ModelState.IsValid) return BadRequest();
        return await Complete(id, await Service.CancelConfirmedAsync(Kind, id, rowVersion, reason, ct),
            "Đã hủy phiếu. Tồn kho đã trở về như trước khi xác nhận; bấm “Tạo lại phiếu” nếu cần lập phiếu đúng.", ct);
    }
    private async Task<IActionResult> Complete(int id, CatalogResult result, string message, CancellationToken ct)
    {
        if (result.NotFound) return NotFound();
        if (result.Succeeded) { TempData["Success"] = message; return RedirectToAction(nameof(Details), new { id }); }
        ShowErrors(result);
        return View(Folder + "Details.cshtml", await Service.DetailsAsync(Kind, id, ct));
    }
}
[Authorize(Policy = AppPermissions.Receipts)]
public sealed class ReceiptsController(InventoryDocumentService service) : WarehouseDocumentsController(service)
{ protected override WarehouseDocumentKind Kind => WarehouseDocumentKind.Receipt; }
[Authorize(Policy = AppPermissions.Issues)]
public sealed class IssuesController(InventoryDocumentService service) : WarehouseDocumentsController(service)
{
    protected override WarehouseDocumentKind Kind => WarehouseDocumentKind.Issue;

    /// <param name="id">Id của yêu cầu cấp phát.</param>
    [HttpGet, Authorize(Policy = AppPermissions.IssueSupplies)]
    public async Task<IActionResult> FromRequest(int id, CancellationToken ct)
    {
        var model = id <= 0 ? null : await Service.RequestEditorAsync(id, ct);
        ModelState.Clear(); // Không để id yêu cầu trên đường dẫn hiện thành Id phiếu trong form.
        return model is null ? NotFound() : View(Folder + "Edit.cshtml", model);
    }

    [HttpPost, Authorize(Policy = AppPermissions.IssueSupplies)]
    public async Task<IActionResult> FromRequest([FromRoute] int id, WarehouseDocumentEdit model, CancellationToken ct)
    {
        // "Id" của form trùng tên với id yêu cầu trên đường dẫn nên phải đặt lại: đây luôn là phiếu mới.
        if (id <= 0) return BadRequest();
        ModelState.Remove(nameof(model.Id));
        (model.Id, model.RequestId) = (0, id);
        return await Save(model, ct);
    }
}
