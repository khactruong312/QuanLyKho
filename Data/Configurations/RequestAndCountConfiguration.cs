using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Models.Entities;
using static QuanLyKhoKCN.Data.Configurations.ConfigurationHelpers;

namespace QuanLyKhoKCN.Data.Configurations;

internal static class RequestAndCountConfiguration
{
    internal static void Configure(ModelBuilder model)
    {
        var request = Entity<YeuCauCapPhat>(model, "YeuCauCapPhat");
        Code(request, nameof(YeuCauCapPhat.MaYeuCau));
        request.HasAlternateKey(e => new { e.Id, e.KhoId, e.BoPhanId });
        User(request, nameof(YeuCauCapPhat.NguoiYeuCauId));
        User(request, nameof(YeuCauCapPhat.NguoiDuyetId));
        User(request, nameof(YeuCauCapPhat.NguoiDongId));
        request.Property(e => e.LyDoSuDung).HasMaxLength(2000).IsRequired();
        request.Property(e => e.LyDoTuChoi).HasMaxLength(1000);
        request.Property(e => e.LyDoDong).HasMaxLength(1000);
        request.Property(e => e.NgayDuyet).HasPrecision(3);
        request.Property(e => e.NgayDong).HasPrecision(3);
        request.HasIndex(e => new { e.TrangThai, e.NgayTao });
        request.HasIndex(e => new { e.NguoiYeuCauId, e.NgayTao });
        request.HasOne(e => e.Kho).WithMany().HasForeignKey(e => e.KhoId).OnDelete(DeleteBehavior.NoAction);
        request.HasOne(e => e.BoPhan).WithMany().HasForeignKey(e => e.BoPhanId).OnDelete(DeleteBehavior.NoAction);
        Check(request, "TrangThai", "[TrangThai] IN (0, 1, 2, 3, 4, 5, 6)");
        Check(request, "LyDo", "LEN(LTRIM(RTRIM([LyDoSuDung]))) > 0");
        Check(request, "Duyet", "([TrangThai] IN (0, 5) AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL) OR ([TrangThai] IN (1, 2, 3, 4, 6) AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayTao])");
        Check(request, "TuChoi", "[TrangThai] <> 2 OR ([LyDoTuChoi] IS NOT NULL AND LEN(LTRIM(RTRIM([LyDoTuChoi]))) > 0)");
        // Chỉ yêu cầu đã đóng mới có người, thời điểm và lý do đóng; đóng sau khi duyệt.
        Check(request, "Dong", "([TrangThai] = 6 AND [NguoiDongId] IS NOT NULL AND [NgayDong] IS NOT NULL AND [NgayDong] >= [NgayDuyet] AND [LyDoDong] IS NOT NULL AND LEN(LTRIM(RTRIM([LyDoDong]))) > 0) OR ([TrangThai] <> 6 AND [NguoiDongId] IS NULL AND [NgayDong] IS NULL AND [LyDoDong] IS NULL)");

        var requestLine = Entity<ChiTietYeuCau>(model, "ChiTietYeuCau");
        requestLine.Property(e => e.SoLuongDeNghi).HasPrecision(18, 3);
        requestLine.Property(e => e.SoLuongDuyet).HasPrecision(18, 3);
        requestLine.Property(e => e.SoLuongDaCap).HasPrecision(18, 3);
        requestLine.HasIndex(e => new { e.YeuCauCapPhatId, e.SanPhamId }).IsUnique();
        requestLine.HasAlternateKey(e => new { e.Id, e.SanPhamId });
        requestLine.HasOne(e => e.YeuCauCapPhat).WithMany(e => e.ChiTiets).HasForeignKey(e => e.YeuCauCapPhatId).OnDelete(DeleteBehavior.NoAction);
        requestLine.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        Check(requestLine, "SoLuong", "[SoLuongDeNghi] > 0 AND [SoLuongDuyet] >= 0 AND [SoLuongDuyet] <= [SoLuongDeNghi] AND [SoLuongDaCap] >= 0 AND [SoLuongDaCap] <= [SoLuongDuyet]");

        var count = Entity<KiemKe>(model, "KiemKe");
        Code(count, nameof(KiemKe.MaKiemKe));
        count.HasAlternateKey(e => new { e.Id, e.KhoId });
        User(count, nameof(KiemKe.NguoiTaoId));
        User(count, nameof(KiemKe.NguoiDuyetId));
        count.Property(e => e.LyDo).HasMaxLength(2000).IsRequired();
        count.Property(e => e.NgayChotSoLieu).HasPrecision(3);
        count.Property(e => e.NgayDuyet).HasPrecision(3);
        count.HasIndex(e => new { e.KhoId, e.TrangThai, e.NgayTao });
        count.HasOne(e => e.Kho).WithMany().HasForeignKey(e => e.KhoId).OnDelete(DeleteBehavior.NoAction);
        Check(count, "TrangThai", "[TrangThai] IN (0, 1, 2, 3, 4)");
        Check(count, "LyDo", "LEN(LTRIM(RTRIM([LyDo]))) > 0");
        Check(count, "ChotSoLieu", "[TrangThai] NOT IN (1, 2, 3) OR ([NgayChotSoLieu] IS NOT NULL AND [NgayChotSoLieu] >= [NgayTao])");
        Check(count, "Duyet", "([TrangThai] = 3 AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayChotSoLieu]) OR ([TrangThai] <> 3 AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL)");

        var countLine = Entity<ChiTietKiemKe>(model, "ChiTietKiemKe");
        countLine.Property(e => e.SoLuongSoSach).HasPrecision(18, 3);
        countLine.Property(e => e.SoLuongThucTe).HasPrecision(18, 3);
        countLine.Property(e => e.DonGiaSoSach).HasPrecision(18, 4);
        countLine.Property(e => e.PhienBanTonKho).HasMaxLength(8).IsFixedLength();
        countLine.Property(e => e.ChenhLech).HasPrecision(18, 3)
            .HasComputedColumnSql("CONVERT(decimal(18,3), [SoLuongThucTe] - [SoLuongSoSach])", stored: true);
        countLine.HasIndex(e => new { e.KiemKeId, e.SanPhamId, e.ViTriKhoId }).IsUnique();
        countLine.HasAlternateKey(e => new { e.Id, e.SanPhamId, e.ViTriKhoId });
        countLine.HasOne(e => e.KiemKe).WithMany(e => e.ChiTiets)
            .HasForeignKey(e => new { e.KiemKeId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        countLine.HasOne(e => e.ViTriKho).WithMany()
            .HasForeignKey(e => new { e.ViTriKhoId, e.KhoId }).HasPrincipalKey(e => new { e.Id, e.KhoId }).OnDelete(DeleteBehavior.NoAction);
        countLine.HasOne(e => e.SanPham).WithMany().HasForeignKey(e => e.SanPhamId).OnDelete(DeleteBehavior.NoAction);
        Check(countLine, "SoLuong", "[SoLuongSoSach] >= 0 AND ([SoLuongThucTe] IS NULL OR [SoLuongThucTe] >= 0)");
        Check(countLine, "DonGia", "[DonGiaSoSach] >= 0");
    }
}
