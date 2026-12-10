using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data.Configurations;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Services;
using System.Globalization;

namespace QuanLyKhoKCN.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<DanhMuc> DanhMucs => Set<DanhMuc>();
    public DbSet<DonViTinh> DonViTinhs => Set<DonViTinh>();
    public DbSet<BoPhan> BoPhans => Set<BoPhan>();
    public DbSet<Kho> Khos => Set<Kho>();
    public DbSet<ViTriKho> ViTriKhos => Set<ViTriKho>();
    public DbSet<NhaCungCap> NhaCungCaps => Set<NhaCungCap>();
    public DbSet<SanPham> SanPhams => Set<SanPham>();
    public DbSet<TonKho> TonKhos => Set<TonKho>();
    public DbSet<PhieuNhap> PhieuNhaps => Set<PhieuNhap>();
    public DbSet<ChiTietPhieuNhap> ChiTietPhieuNhaps => Set<ChiTietPhieuNhap>();
    public DbSet<PhieuXuat> PhieuXuats => Set<PhieuXuat>();
    public DbSet<ChiTietPhieuXuat> ChiTietPhieuXuats => Set<ChiTietPhieuXuat>();
    public DbSet<PhieuChuyenKho> PhieuChuyenKhos => Set<PhieuChuyenKho>();
    public DbSet<ChiTietPhieuChuyen> ChiTietPhieuChuyens => Set<ChiTietPhieuChuyen>();
    public DbSet<PhieuTraHang> PhieuTraHangs => Set<PhieuTraHang>();
    public DbSet<ChiTietPhieuTra> ChiTietPhieuTras => Set<ChiTietPhieuTra>();
    public DbSet<KiemKe> KiemKes => Set<KiemKe>();
    public DbSet<ChiTietKiemKe> ChiTietKiemKes => Set<ChiTietKiemKe>();
    public DbSet<YeuCauCapPhat> YeuCauCapPhats => Set<YeuCauCapPhat>();
    public DbSet<ChiTietYeuCau> ChiTietYeuCaus => Set<ChiTietYeuCau>();
    public DbSet<LichSuKho> LichSuKhos => Set<LichSuKho>();
    public DbSet<NhatKyHoatDong> NhatKyHoatDongs => Set<NhatKyHoatDong>();
    public DbSet<ChotSoThang> ChotSoThangs => Set<ChotSoThang>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        MasterDataConfiguration.Configure(builder);
        RequestAndCountConfiguration.Configure(builder);
        DocumentConfiguration.Configure(builder);
        InventoryConfiguration.Configure(builder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ProtectHistory();
        var added = AddedHistory();
        if (added.Count > 0) ProtectClosedMonths(added, ChotSoThangs.AsNoTracking().Max(row => (DateOnly?)row.Thang));
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ProtectHistory();
        var added = AddedHistory();
        if (added.Count > 0) ProtectClosedMonths(added, await ChotSoThangs.AsNoTracking().MaxAsync(row => (DateOnly?)row.Thang, cancellationToken));
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private List<DateTimeOffset> AddedHistory()
        => ChangeTracker.Entries<LichSuKho>().Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity.NgayTao).ToList();

    /// <summary>
    /// Không ghi thay đổi tồn vào tháng đã chốt sổ hoặc trước đó. Mọi thay đổi tồn lấy giờ máy chủ, nên lỗi này chỉ xảy ra khi
    /// đồng hồ máy chủ bị chỉnh lùi (hoặc chốt nhầm tháng đang diễn ra): chặn lại để số liệu đã chốt không bị đổi.
    /// </summary>
    private static void ProtectClosedMonths(List<DateTimeOffset> added, DateOnly? closed)
    {
        if (closed is not { } month || added.Min() >= CatalogOperations.VietnamStart(month.AddMonths(1))) return;
        throw new CatalogInputException($"Sổ kho đã chốt đến hết tháng {month.ToString("MM/yyyy", CultureInfo.InvariantCulture)}, nhưng giờ máy chủ đang nằm trong tháng đã chốt. "
            + "Không ghi thay đổi tồn để số liệu đã chốt không bị đổi. Hãy báo quản trị viên kiểm tra đồng hồ máy chủ.");
    }

    private void ProtectHistory()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries().Any(entry =>
                entry.Entity is LichSuKho or NhatKyHoatDong
                && entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Lịch sử kho và nhật ký hoạt động chỉ được thêm mới, không được sửa hoặc xóa qua DbContext.");
        }
    }
}
