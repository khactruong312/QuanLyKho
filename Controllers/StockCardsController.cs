using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class StockCardsController(StockCardService service) : CatalogControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Index(StockCardFilter filter, CancellationToken ct)
    {
        if (!Valid(filter)) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        var model = await service.PageAsync(filter, ct);
        if (model is null) return NotFound();
        ModelState.Clear(); // Bộ lọc có thể đã được chỉnh lại (bỏ vị trí không thuộc kho).
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Export(StockCardFilter filter, CancellationToken ct)
    {
        if (!Valid(filter)) return BadRequest("Bộ lọc/ngày không hợp lệ.");
        var card = await service.ExportAsync(filter, ct);
        if (card is null) return NotFound();
        if (card.TooMany)
        {
            TempData["Error"] = $"Thẻ kho có hơn {StockCardService.MaxExportRows:N0} dòng. Hãy chọn khoảng ngày ngắn hơn rồi xuất lại.";
            return RedirectToAction(nameof(Index), new { filter.ProductId, filter.WarehouseId, filter.LocationId, Type = (int?)filter.Type,
                From = filter.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), To = filter.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) });
        }
        string[] headers = ["Mã sản phẩm", "Tên sản phẩm", "Đơn vị", "Thời gian", "Loại", "Mã phiếu", "Kho", "Vị trí", "Tăng", "Giảm", "Tồn sau",
            "Giá trị thay đổi (đ)", "Giá trị tồn sau (đ)", "Người thực hiện", "Nội dung"];
        var product = card.Product;
        IReadOnlyList<object?> Total(string label, decimal? up, decimal? down, decimal? balance, decimal? change, decimal? value)
            => [product.Code, product.Name, product.Unit, null, label, null, null, null, up, down, balance, change, value, null, null];
        var summary = card.Summary;
        var rows = new List<IReadOnlyList<object?>> { Total("Tồn đầu kỳ", null, null, summary.Opening.Quantity, null, summary.Opening.Value) };
        rows.AddRange(card.Rows.Select(row => (IReadOnlyList<object?>)
        [
            product.Code, product.Name, product.Unit, row.At.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            row.Label, row.Code, row.Warehouse, row.Location, row.Change > 0 ? row.Change : null, row.Change < 0 ? -row.Change : null, row.Balance,
            row.ValueChange, row.ValueBalance, row.Actor, row.Reason
        ]));
        // Khi lọc loại, các dòng hiển thị không cộng đủ tồn cuối kỳ nên phải ghi rõ.
        rows.Add(Total(filter.Type is null ? "Tổng trong kỳ" : "Tổng trong kỳ (mọi loại)", summary.Increase.Quantity, -summary.Decrease.Quantity, null,
            summary.Increase.Value + summary.Decrease.Value, null));
        rows.Add(Total("Tồn cuối kỳ", null, null, summary.Closing.Quantity, null, summary.Closing.Value));
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        return File(SimpleXlsx.Create("The kho", headers, rows), SimpleXlsx.ContentType, $"the-kho-{product.Id}-{today:yyyyMMdd-HHmm}.xlsx");
    }

    private bool Valid(StockCardFilter filter)
        => ModelState.IsValid && (filter.Type is null || Enum.IsDefined(filter.Type.Value)) && !(filter.From > filter.To);
}
