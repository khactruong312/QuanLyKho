namespace QuanLyKhoKCN.Models.Entities;

public enum TrangThaiChungTu { Nhap = 0, DaXacNhan = 1, DaHuy = 2 }
/// <summary>DaDong: Admin đóng yêu cầu đã duyệt nhưng chưa xuất đủ; phần còn lại không được cấp nữa.</summary>
public enum TrangThaiYeuCau { ChoDuyet = 0, DaDuyet = 1, TuChoi = 2, DangCapPhat = 3, HoanThanh = 4, DaHuy = 5, DaDong = 6 }
public enum TrangThaiKiemKe { Nhap = 0, DangKiemKe = 1, ChoDuyet = 2, DaDuyet = 3, DaHuy = 4 }
public enum LoaiBienDongKho { NhapKho = 1, XuatKho = 2, KiemKe = 3 }
