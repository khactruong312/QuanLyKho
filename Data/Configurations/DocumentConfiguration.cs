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
        issueLine.HasOne(e => e.PhieuXuat).WithMany(e => e.ChiTiets)
            .HasForeignKey(e => new { e.PhieuXuatId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        issueLine.HasOne(e => e.ViTriKho).WithMany()
            .HasForeignKey(e => new { e.ViTriKhoId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        issueLine.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        issueLine.HasOne(e => e.ChiTietYeuCau).WithMany()
            .HasForeignKey(e => new { e.ChiTietYeuCauId, e.SanPhamId }).HasPrincipalKey(e => new { e.Id, e.SanPhamId }).OnDelete(DeleteBehavior.NoAction);
        Check(issueLine, "SoLuong", "[SoLuong] > 0");
        Check(issueLine, "DonGia", "[DonGia] >= 0");
    }
}
