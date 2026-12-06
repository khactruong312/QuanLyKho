using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Controllers;

/// <summary>Menu 8. In &amp; Quét Barcode/QR. Chỉ đọc; lập phiếu và in tem dùng các trang sẵn có.</summary>
[Authorize(Policy = AppPolicies.ManageWarehouse)]
public sealed class BarcodesController(BarcodeService service) : CatalogControllerBase
{
    /// <param name="code">Barcode, nội dung QR trên tem hoặc mã sản phẩm. Đầu đọc mã gõ vào ô quét rồi tự gửi.</param>
    [HttpGet]
    public async Task<IActionResult> Index(string? code, CancellationToken ct) => View(await service.LookupAsync(code, ct));

    [HttpGet]
    public async Task<IActionResult> Labels(BarcodeLabelFilter filter, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        return View(await service.LabelsAsync(filter, ct));
    }
}
