namespace QuanLyKhoKCN.Models.Entities;

/// <summary>BoPhanTraLai: bộ phận trả vật tư dùng thừa về kho (gắn phiếu xuất). TraNhaCungCap: trả hàng lỗi cho nhà cung cấp (gắn phiếu nhập).</summary>
public enum LoaiPhieuTra { BoPhanTraLai = 1, TraNhaCungCap = 2 }

/// <summary>
/// Phiếu trả hàng, lập và xác nhận một lần (TrangThai = DaXacNhan ngay khi tạo). Quản trị viên hủy được (DaHuySauXacNhan):
/// tồn trở về như trước bằng các dòng lịch sử HuyTraLaiTuBoPhan/HuyTraNhaCungCap.
/// </summary>
public class PhieuTraHang : Entity
{
    public string MaPhieuTra { get; set; } = string.Empty;
    public LoaiPhieuTra Loai { get; set; }
    public int KhoId { get; set; }
    public int? PhieuXuatId { get; set; }
    public int? PhieuNhapId { get; set; }
    public TrangThaiChungTu TrangThai { get; set; }
    public string NguoiTaoId { get; set; } = string.Empty;
    public string? NguoiXacNhanId { get; set; }
    public DateTimeOffset? NgayXacNhan { get; set; }
    /// <summary>Lý do trả hàng (bắt buộc), ví dụ "dùng thừa" hoặc "hàng lỗi, móp vỏ".</summary>
    public string? GhiChu { get; set; }
    public string? NguoiHuyId { get; set; }
    public DateTimeOffset? NgayHuy { get; set; }
    public string? LyDoHuy { get; set; }
    public Kho Kho { get; set; } = null!;
    public PhieuXuat? PhieuXuat { get; set; }
    public PhieuNhap? PhieuNhap { get; set; }
    public ICollection<ChiTietPhieuTra> ChiTiets { get; set; } = [];
}
