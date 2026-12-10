namespace QuanLyKhoKCN.Models.Entities;

/// <summary>
/// DaHuy: phiếu nháp bị hủy, chưa từng đổi tồn. DaHuySauXacNhan: phiếu nhập/xuất đã xác nhận bị Quản trị viên hủy,
/// tồn kho đã được trả về bằng các dòng lịch sử HuyNhapKho/HuyXuatKho. Phiếu chuyển kho không dùng trạng thái này.
/// </summary>
public enum TrangThaiChungTu { Nhap = 0, DaXacNhan = 1, DaHuy = 2, DaHuySauXacNhan = 3 }
/// <summary>DaDong: Admin đóng yêu cầu đã duyệt nhưng chưa xuất đủ; phần còn lại không được cấp nữa.</summary>
public enum TrangThaiYeuCau { ChoDuyet = 0, DaDuyet = 1, TuChoi = 2, DangCapPhat = 3, HoanThanh = 4, DaHuy = 5, DaDong = 6 }
public enum TrangThaiKiemKe { Nhap = 0, DangKiemKe = 1, ChoDuyet = 2, DaDuyet = 3, DaHuy = 4 }
/// <summary>
/// HuyNhapKho (giảm) và HuyXuatKho (tăng): trả tồn khi hủy phiếu đã xác nhận, gắn với đúng dòng phiếu cũ.
/// ChuyenDi (giảm ở vị trí đi) và ChuyenDen (tăng ở vị trí đến): hai dòng của một dòng phiếu chuyển kho.
/// TraLaiTuBoPhan (tăng), TraNhaCungCap (giảm) và hai loại hủy tương ứng (ngược dấu): dòng của phiếu trả hàng.
/// </summary>
public enum LoaiBienDongKho { NhapKho = 1, XuatKho = 2, KiemKe = 3, HuyNhapKho = 4, HuyXuatKho = 5, ChuyenDi = 6, ChuyenDen = 7,
    TraLaiTuBoPhan = 8, TraNhaCungCap = 9, HuyTraLaiTuBoPhan = 10, HuyTraNhaCungCap = 11 }
