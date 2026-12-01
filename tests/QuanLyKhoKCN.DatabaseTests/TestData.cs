using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;

internal sealed record TestData(string UserId, SanPham Product, SanPham OtherProduct, ViTriKho Location,
    ViTriKho OtherLocation, TonKho Stock, PhieuNhap Receipt, ChiTietPhieuNhap ReceiptLine,
    PhieuXuat Issue, ChiTietYeuCau RequestLine, ChiTietKiemKe CountLine, LichSuKho History)
{
    internal static async Task<TestData> CreateAsync(ApplicationDbContext db)
    {
        var suffix = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var category = new DanhMuc { MaDanhMuc = $"DM-{suffix}", TenDanhMuc = "Danh mục thử" };
        var unit = new DonViTinh { MaDonViTinh = $"DVT-{suffix}", TenDonViTinh = "Đơn vị thử" };
        var department = new BoPhan { MaBoPhan = $"BP-{suffix}", TenBoPhan = "Bộ phận thử" };
        var warehouse = new Kho { MaKho = $"K-{suffix}", TenKho = "Kho thử" };
        var otherWarehouse = new Kho { MaKho = $"K2-{suffix}", TenKho = "Kho thử khác" };
        var supplier = new NhaCungCap { MaNhaCungCap = $"NCC-{suffix}", TenNhaCungCap = "Nhà cung cấp thử" };
        // Không có mật khẩu và luôn rollback; không tạo tài khoản sử dụng thực tế.
        var user = new ApplicationUser { HoTen = "Tài khoản kiểm thử", UserName = $"TEST-{suffix}", DangHoatDong = false, BoPhan = department };
        var product = new SanPham { MaSanPham = $"SP-{suffix}", TenSanPham = "Vật tư thử", DanhMuc = category, DonViTinh = unit, NhaCungCap = supplier };
        var otherProduct = new SanPham { MaSanPham = $"SP2-{suffix}", TenSanPham = "Vật tư thử khác", DanhMuc = category, DonViTinh = unit };
        var location = new ViTriKho { Kho = warehouse, MaViTri = "A1", TenViTri = "Vị trí thử" };
        var otherLocation = new ViTriKho { Kho = otherWarehouse, MaViTri = "A1", TenViTri = "Vị trí kho khác" };
        db.AddRange(user, product, otherProduct, location, otherLocation);
        await db.SaveChangesAsync();

        var stock = new TonKho { SanPhamId = product.Id, ViTriKhoId = location.Id, SoLuong = 10m, DonGiaBinhQuan = 100m };
        var receipt = new PhieuNhap { MaPhieuNhap = $"PN-{suffix}", KhoId = warehouse.Id, NhaCungCapId = supplier.Id, NguoiTaoId = user.Id, TrangThai = TrangThaiChungTu.DaXacNhan, NguoiXacNhanId = user.Id, NgayXacNhan = DateTimeOffset.UtcNow };
        var request = new YeuCauCapPhat { MaYeuCau = $"YC-{suffix}", KhoId = warehouse.Id, BoPhanId = department.Id, NguoiYeuCauId = user.Id, LyDoSuDung = "Kiểm thử" };
        var issue = new PhieuXuat { MaPhieuXuat = $"PX-{suffix}", KhoId = warehouse.Id, BoPhanId = department.Id, NguoiTaoId = user.Id };
        var count = new KiemKe { MaKiemKe = $"KK-{suffix}", KhoId = warehouse.Id, NguoiTaoId = user.Id, LyDo = "Kiểm thử" };
        db.AddRange(stock, receipt, request, issue, count);
        await db.SaveChangesAsync();

        var receiptLine = new ChiTietPhieuNhap { PhieuNhapId = receipt.Id, KhoId = warehouse.Id, SanPhamId = product.Id, ViTriKhoId = location.Id, SoLuong = 10m, DonGia = 100m };
        var requestLine = new ChiTietYeuCau { YeuCauCapPhatId = request.Id, SanPhamId = product.Id, SoLuongDeNghi = 5m };
        var countLine = new ChiTietKiemKe { KiemKeId = count.Id, KhoId = warehouse.Id, SanPhamId = product.Id, ViTriKhoId = location.Id, SoLuongSoSach = 10m, SoLuongThucTe = 8m, DonGiaSoSach = 100m, PhienBanTonKho = stock.RowVersion };
        db.AddRange(receiptLine, requestLine, countLine);
        await db.SaveChangesAsync();
        var history = new LichSuKho { SanPhamId = product.Id, ViTriKhoId = location.Id, LoaiBienDong = LoaiBienDongKho.NhapKho, ChiTietPhieuNhapId = receiptLine.Id, SoLuongTruoc = 0m, SoLuongBienDong = 10m, SoLuongSau = 10m, GiaTriTonTruoc = 0m, GiaTriTonSau = 1000m, LyDo = "Kiểm thử", NguoiThucHienId = user.Id };
        db.LichSuKhos.Add(history);
        await db.SaveChangesAsync();
        return new(user.Id, product, otherProduct, location, otherLocation, stock, receipt, receiptLine, issue, requestLine, countLine, history);
    }
}
