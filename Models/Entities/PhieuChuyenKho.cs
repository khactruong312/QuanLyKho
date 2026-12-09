namespace QuanLyKhoKCN.Models.Entities;

/// <summary>
/// Phiếu chuyển hàng từ vị trí này sang vị trí khác, cùng kho hoặc khác kho. Xác nhận một lần:
/// mỗi dòng ghi hai dòng lịch sử (ChuyenDi, ChuyenDen) theo giá vốn bình quân tại vị trí đi.
/// </summary>
public class PhieuChuyenKho : Entity
{
    public string MaPhieuChuyen { get; set; } = string.Empty;
    public int KhoDiId { get; set; }
    public int KhoDenId { get; set; }
    public TrangThaiChungTu TrangThai { get; set; }
    public string NguoiTaoId { get; set; } = string.Empty;
    public string? NguoiXacNhanId { get; set; }
    public DateTimeOffset? NgayXacNhan { get; set; }
    public string? GhiChu { get; set; }
    public Kho KhoDi { get; set; } = null!;
    public Kho KhoDen { get; set; } = null!;
    public ICollection<ChiTietPhieuChuyen> ChiTiets { get; set; } = [];
}
