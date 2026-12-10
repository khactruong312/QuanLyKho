using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Models.Entities;
using static QuanLyKhoKCN.Data.Configurations.ConfigurationHelpers;

namespace QuanLyKhoKCN.Data.Configurations;

internal static class InventoryConfiguration
{
    internal static void Configure(ModelBuilder model)
    {
        var stock = Entity<TonKho>(model, "TonKho");
        stock.Property(e => e.SoLuong).HasPrecision(18, 3);
        stock.Property(e => e.DonGiaBinhQuan).HasPrecision(18, 4);
        stock.Property(e => e.GiaTriTon).HasPrecision(28, 4)
            .HasComputedColumnSql("CONVERT(decimal(28,4), [SoLuong] * [DonGiaBinhQuan])", stored: true);
        stock.HasIndex(e => new { e.SanPhamId, e.ViTriKhoId }).IsUnique();
        stock.HasOne(e => e.SanPham).WithMany(e => e.TonKhos).HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        stock.HasOne(e => e.ViTriKho).WithMany(e => e.TonKhos).HasForeignKey(e => e.ViTriKhoId).OnDelete(DeleteBehavior.NoAction);
        Check(stock, "SoLuong", "[SoLuong] >= 0");
        Check(stock, "DonGiaBinhQuan", "[DonGiaBinhQuan] >= 0");

        var close = Entity<ChotSoThang>(model, "ChotSoThang");
        close.HasIndex(e => e.Thang).IsUnique();
        User(close, nameof(ChotSoThang.NguoiChotId));
        close.Property(e => e.NguoiChotId).IsRequired();
        close.Property(e => e.SoLieu).IsRequired();
        close.Property(e => e.GiaTriNhap).HasPrecision(28, 4);
        close.Property(e => e.GiaTriXuat).HasPrecision(28, 4);
        close.Property(e => e.GiaTriTonCuoi).HasPrecision(28, 4);
        Check(close, "Thang", "DAY([Thang]) = 1");
        Check(close, "SoDong", "[SoDong] >= 0");

        var history = model.Entity<LichSuKho>();
        history.ToTable("LichSuKho");
        history.HasKey(e => e.Id);
        history.Property(e => e.NgayTao).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
        history.Property(e => e.SoLuongTruoc).HasPrecision(18, 3);
        history.Property(e => e.SoLuongBienDong).HasPrecision(18, 3);
        history.Property(e => e.SoLuongSau).HasPrecision(18, 3);
        history.Property(e => e.GiaTriTonTruoc).HasPrecision(28, 4);
        history.Property(e => e.GiaTriTonSau).HasPrecision(28, 4);
        history.Property(e => e.GiaTriBienDong).HasPrecision(28, 4)
            .HasComputedColumnSql("CONVERT(decimal(28,4), [GiaTriTonSau] - [GiaTriTonTruoc])", stored: true);
        history.Property(e => e.LyDo).HasMaxLength(2000).IsRequired();
        User(history, nameof(LichSuKho.NguoiThucHienId));
        history.HasIndex(e => new { e.SanPhamId, e.ViTriKhoId, e.NgayTao });
        history.HasIndex(e => new { e.LoaiBienDong, e.NgayTao });
        // Mỗi dòng phiếu có tối đa một dòng lịch sử cho mỗi loại: xác nhận và (nếu có) hủy sau xác nhận; chuyển đi và chuyển đến.
        history.HasIndex(e => new { e.ChiTietPhieuNhapId, e.LoaiBienDong }).IsUnique().HasFilter("[ChiTietPhieuNhapId] IS NOT NULL");
        history.HasIndex(e => new { e.ChiTietPhieuXuatId, e.LoaiBienDong }).IsUnique().HasFilter("[ChiTietPhieuXuatId] IS NOT NULL");
        history.HasIndex(e => new { e.ChiTietPhieuChuyenId, e.LoaiBienDong }).IsUnique().HasFilter("[ChiTietPhieuChuyenId] IS NOT NULL");
        history.HasIndex(e => e.ChiTietKiemKeId).IsUnique().HasFilter("[ChiTietKiemKeId] IS NOT NULL");
        history.HasIndex(e => new { e.ChiTietPhieuTraId, e.LoaiBienDong }).IsUnique().HasFilter("[ChiTietPhieuTraId] IS NOT NULL");
        history.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        history.HasOne(e => e.ViTriKho).WithMany().HasForeignKey(e => e.ViTriKhoId).OnDelete(DeleteBehavior.NoAction);
        history.HasOne(e => e.ChiTietPhieuNhap).WithMany()
            .HasForeignKey(e => new { e.ChiTietPhieuNhapId, e.SanPhamId, e.ViTriKhoId })
            .HasPrincipalKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId }).OnDelete(DeleteBehavior.NoAction);
        history.HasOne(e => e.ChiTietPhieuXuat).WithMany()
            .HasForeignKey(e => new { e.ChiTietPhieuXuatId, e.SanPhamId, e.ViTriKhoId })
            .HasPrincipalKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId }).OnDelete(DeleteBehavior.NoAction);
        history.HasOne(e => e.ChiTietKiemKe).WithMany()
            .HasForeignKey(e => new { e.ChiTietKiemKeId, e.SanPhamId, e.ViTriKhoId })
            .HasPrincipalKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId }).OnDelete(DeleteBehavior.NoAction);
        // Vị trí của dòng chuyển (đi hoặc đến) do dịch vụ kiểm tra; khóa ngoại bảo đảm đúng dòng phiếu và sản phẩm.
        history.HasOne(e => e.ChiTietPhieuChuyen).WithMany()
            .HasForeignKey(e => new { e.ChiTietPhieuChuyenId, e.SanPhamId })
            .HasPrincipalKey(e => new { e.Id, e.SanPhamId }).OnDelete(DeleteBehavior.NoAction);
        history.HasOne(e => e.ChiTietPhieuTra).WithMany()
            .HasForeignKey(e => new { e.ChiTietPhieuTraId, e.SanPhamId, e.ViTriKhoId })
            .HasPrincipalKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId }).OnDelete(DeleteBehavior.NoAction);
        Check(history, "NguonChungTu", "([LoaiBienDong] IN (1, 4) AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NULL AND (([LoaiBienDong] = 1 AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 4 AND [SoLuongBienDong] < 0))) OR ([LoaiBienDong] IN (2, 5) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NULL AND (([LoaiBienDong] = 2 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 5 AND [SoLuongBienDong] > 0))) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NULL AND [SoLuongBienDong] <> 0) OR ([LoaiBienDong] IN (6, 7) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NOT NULL AND [ChiTietPhieuTraId] IS NULL AND (([LoaiBienDong] = 6 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 7 AND [SoLuongBienDong] > 0))) OR ([LoaiBienDong] IN (8, 9, 10, 11) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NOT NULL AND (([LoaiBienDong] IN (8, 11) AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] IN (9, 10) AND [SoLuongBienDong] < 0)))");
        Check(history, "SoLuong", "[SoLuongTruoc] >= 0 AND [SoLuongSau] >= 0 AND [SoLuongSau] = [SoLuongTruoc] + [SoLuongBienDong]");
        Check(history, "GiaTriTon", "[GiaTriTonTruoc] >= 0 AND [GiaTriTonSau] >= 0");
        Check(history, "LyDo", "LEN(LTRIM(RTRIM([LyDo]))) > 0");

        var audit = model.Entity<NhatKyHoatDong>();
        audit.ToTable("NhatKyHoatDong");
        audit.HasKey(e => e.Id);
        User(audit, nameof(NhatKyHoatDong.NguoiThucHienId));
        audit.Property(e => e.ThoiGian).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
        audit.Property(e => e.LoaiThaoTac).HasMaxLength(100).IsRequired();
        audit.Property(e => e.LoaiDoiTuong).HasMaxLength(100).IsRequired();
        audit.Property(e => e.KhoaDoiTuong).HasMaxLength(128);
        audit.Property(e => e.DuLieuThayDoi).HasMaxLength(4000);
        audit.Property(e => e.ThongDiep).HasMaxLength(2000);
        audit.Property(e => e.DiaChiIp).HasMaxLength(45);
        audit.HasIndex(e => e.ThoiGian);
        audit.HasIndex(e => new { e.NguoiThucHienId, e.ThoiGian });
        audit.HasIndex(e => new { e.LoaiDoiTuong, e.KhoaDoiTuong, e.ThoiGian });
        Check(audit, "LoaiThaoTac", "LEN(LTRIM(RTRIM([LoaiThaoTac]))) > 0");
        Check(audit, "LoaiDoiTuong", "LEN(LTRIM(RTRIM([LoaiDoiTuong]))) > 0");
        Check(audit, "Json", "[DuLieuThayDoi] IS NULL OR ISJSON([DuLieuThayDoi]) = 1");
    }
}
