using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Models.Entities;
using static QuanLyKhoKCN.Data.Configurations.ConfigurationHelpers;

namespace QuanLyKhoKCN.Data.Configurations;

internal static class DocumentConfiguration
{
    internal static void Configure(ModelBuilder model)
    {
        var receipt = Entity<PhieuNhap>(model, "PhieuNhap");
        Code(receipt, nameof(PhieuNhap.MaPhieuNhap));
        Document(receipt);
        receipt.HasAlternateKey(e => new { e.Id, e.KhoId });
        receipt.HasOne(e => e.Kho).WithMany().HasForeignKey(e => e.KhoId).OnDelete(DeleteBehavior.NoAction);
        receipt.HasOne(e => e.NhaCungCap).WithMany().HasForeignKey(e => e.NhaCungCapId).OnDelete(DeleteBehavior.NoAction);

        var receiptLine = Entity<ChiTietPhieuNhap>(model, "ChiTietPhieuNhap");
        receiptLine.Property(e => e.SoLuong).HasPrecision(18, 3);
        receiptLine.Property(e => e.DonGia).HasPrecision(18, 4);
        receiptLine.Property(e => e.ThanhTien).HasPrecision(28, 4)
            .HasComputedColumnSql("CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true);
        receiptLine.HasIndex(e => new { e.PhieuNhapId, e.SanPhamId, e.ViTriKhoId }).IsUnique();
        receiptLine.HasAlternateKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId });
        receiptLine.HasAlternateKey(e => new { e.Id, e.SanPhamId }); // Cho dòng trả hàng: cùng sản phẩm, vị trí có thể khác.
        receiptLine.HasOne(e => e.PhieuNhap).WithMany(e => e.ChiTiets)
            .HasForeignKey(e => new { e.PhieuNhapId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        receiptLine.HasOne(e => e.ViTriKho).WithMany()
            .HasForeignKey(e => new { e.ViTriKhoId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        receiptLine.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        Check(receiptLine, "SoLuong", "[SoLuong] > 0");
        Check(receiptLine, "DonGia", "[DonGia] >= 0");

        var issue = Entity<PhieuXuat>(model, "PhieuXuat");
        Code(issue, nameof(PhieuXuat.MaPhieuXuat));
        Document(issue);
        issue.HasAlternateKey(e => new { e.Id, e.KhoId });
        issue.HasOne(e => e.Kho).WithMany().HasForeignKey(e => e.KhoId).OnDelete(DeleteBehavior.NoAction);
        issue.HasOne(e => e.BoPhan).WithMany().HasForeignKey(e => e.BoPhanId).OnDelete(DeleteBehavior.NoAction);
        issue.HasOne(e => e.YeuCauCapPhat).WithMany()
            .HasForeignKey(e => new { e.YeuCauCapPhatId, e.KhoId, e.BoPhanId })
            .HasPrincipalKey(e => new { e.Id, e.KhoId, e.BoPhanId }).OnDelete(DeleteBehavior.NoAction);

        var issueLine = Entity<ChiTietPhieuXuat>(model, "ChiTietPhieuXuat");
        issueLine.Property(e => e.SoLuong).HasPrecision(18, 3);
        issueLine.Property(e => e.DonGia).HasPrecision(18, 4);
        issueLine.Property(e => e.ThanhTien).HasPrecision(28, 4)
            .HasComputedColumnSql("CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true);
        issueLine.HasIndex(e => new { e.PhieuXuatId, e.SanPhamId, e.ViTriKhoId }).IsUnique();
        issueLine.HasAlternateKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId });
        issueLine.HasAlternateKey(e => new { e.Id, e.SanPhamId }); // Cho dòng trả hàng: cùng sản phẩm, vị trí có thể khác.
        issueLine.HasOne(e => e.PhieuXuat).WithMany(e => e.ChiTiets)
            .HasForeignKey(e => new { e.PhieuXuatId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        issueLine.HasOne(e => e.ViTriKho).WithMany()
            .HasForeignKey(e => new { e.ViTriKhoId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        issueLine.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        issueLine.HasOne(e => e.ChiTietYeuCau).WithMany()
            .HasForeignKey(e => new { e.ChiTietYeuCauId, e.SanPhamId }).HasPrincipalKey(e => new { e.Id, e.SanPhamId }).OnDelete(DeleteBehavior.NoAction);
        Check(issueLine, "SoLuong", "[SoLuong] > 0");
        Check(issueLine, "DonGia", "[DonGia] >= 0");

        // Phiếu chuyển kho: không có trạng thái hủy sau xác nhận. Kho đi và kho đến có thể trùng (chuyển vị trí trong một kho).
        var transfer = Entity<PhieuChuyenKho>(model, "PhieuChuyenKho");
        Code(transfer, nameof(PhieuChuyenKho.MaPhieuChuyen));
        Confirmation(transfer, "[TrangThai] IN (0, 1, 2)", "1", "0, 2");
        transfer.HasIndex(e => new { e.KhoDiId, e.NgayTao });
        transfer.HasIndex(e => new { e.KhoDenId, e.NgayTao });
        transfer.HasAlternateKey(e => new { e.Id, e.KhoDiId, e.KhoDenId });
        transfer.HasOne(e => e.KhoDi).WithMany().HasForeignKey(e => e.KhoDiId).OnDelete(DeleteBehavior.NoAction);
        transfer.HasOne(e => e.KhoDen).WithMany().HasForeignKey(e => e.KhoDenId).OnDelete(DeleteBehavior.NoAction);

        var transferLine = Entity<ChiTietPhieuChuyen>(model, "ChiTietPhieuChuyen");
        transferLine.Property(e => e.SoLuong).HasPrecision(18, 3);
        transferLine.Property(e => e.DonGia).HasPrecision(18, 4);
        transferLine.Property(e => e.ThanhTien).HasPrecision(28, 4)
            .HasComputedColumnSql("CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true);
        transferLine.HasIndex(e => new { e.PhieuChuyenKhoId, e.SanPhamId, e.ViTriDiId, e.ViTriDenId }).IsUnique();
        transferLine.HasAlternateKey(e => new { e.Id, e.SanPhamId });
        transferLine.HasOne(e => e.PhieuChuyenKho).WithMany(e => e.ChiTiets)
            .HasForeignKey(e => new { e.PhieuChuyenKhoId, e.KhoDiId, e.KhoDenId })
            .HasPrincipalKey(e => new { e.Id, e.KhoDiId, e.KhoDenId }).OnDelete(DeleteBehavior.NoAction);
        transferLine.HasOne(e => e.ViTriDi).WithMany()
            .HasForeignKey(e => new { e.ViTriDiId, e.KhoDiId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        transferLine.HasOne(e => e.ViTriDen).WithMany()
            .HasForeignKey(e => new { e.ViTriDenId, e.KhoDenId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        transferLine.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        Check(transferLine, "SoLuong", "[SoLuong] > 0");
        Check(transferLine, "DonGia", "[DonGia] >= 0");
        Check(transferLine, "ViTri", "[ViTriDiId] <> [ViTriDenId]");

        // Phiếu trả hàng: lập là xác nhận luôn (1), Quản trị viên hủy được (3). Cùng kho với phiếu gốc (khóa ngoại kèm KhoId).
        var returnDoc = Entity<PhieuTraHang>(model, "PhieuTraHang");
        Code(returnDoc, nameof(PhieuTraHang.MaPhieuTra));
        Document(returnDoc);
        returnDoc.HasAlternateKey(e => new { e.Id, e.KhoId });
        returnDoc.HasOne(e => e.Kho).WithMany().HasForeignKey(e => e.KhoId).OnDelete(DeleteBehavior.NoAction);
        returnDoc.HasOne(e => e.PhieuXuat).WithMany()
            .HasForeignKey(e => new { e.PhieuXuatId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        returnDoc.HasOne(e => e.PhieuNhap).WithMany()
            .HasForeignKey(e => new { e.PhieuNhapId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        Check(returnDoc, "TrangThaiTra", "[TrangThai] IN (1, 3)");
        Check(returnDoc, "Nguon", "([Loai] = 1 AND [PhieuXuatId] IS NOT NULL AND [PhieuNhapId] IS NULL) OR ([Loai] = 2 AND [PhieuNhapId] IS NOT NULL AND [PhieuXuatId] IS NULL)");
        Check(returnDoc, "LyDo", "LEN(LTRIM(RTRIM([GhiChu]))) > 0");

        var returnLine = Entity<ChiTietPhieuTra>(model, "ChiTietPhieuTra");
        returnLine.Property(e => e.SoLuong).HasPrecision(18, 3);
        returnLine.Property(e => e.DonGia).HasPrecision(18, 4);
        returnLine.Property(e => e.ThanhTien).HasPrecision(28, 4)
            .HasComputedColumnSql("CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true);
        returnLine.HasIndex(e => new { e.PhieuTraHangId, e.ChiTietPhieuXuatId }).IsUnique().HasFilter("[ChiTietPhieuXuatId] IS NOT NULL");
        returnLine.HasIndex(e => new { e.PhieuTraHangId, e.ChiTietPhieuNhapId }).IsUnique().HasFilter("[ChiTietPhieuNhapId] IS NOT NULL");
        returnLine.HasAlternateKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId });
        returnLine.HasOne(e => e.PhieuTraHang).WithMany(e => e.ChiTiets)
            .HasForeignKey(e => new { e.PhieuTraHangId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        returnLine.HasOne(e => e.ViTriKho).WithMany()
            .HasForeignKey(e => new { e.ViTriKhoId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        returnLine.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        returnLine.HasOne(e => e.ChiTietPhieuXuat).WithMany()
            .HasForeignKey(e => new { e.ChiTietPhieuXuatId, e.SanPhamId }).HasPrincipalKey(e => new { e.Id, e.SanPhamId }).OnDelete(DeleteBehavior.NoAction);
        returnLine.HasOne(e => e.ChiTietPhieuNhap).WithMany()
            .HasForeignKey(e => new { e.ChiTietPhieuNhapId, e.SanPhamId }).HasPrincipalKey(e => new { e.Id, e.SanPhamId }).OnDelete(DeleteBehavior.NoAction);
        Check(returnLine, "SoLuong", "[SoLuong] > 0");
        Check(returnLine, "DonGia", "[DonGia] >= 0");
        Check(returnLine, "Nguon", "([ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietPhieuNhapId] IS NULL) OR ([ChiTietPhieuXuatId] IS NULL AND [ChiTietPhieuNhapId] IS NOT NULL)");
    }
}
