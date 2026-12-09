using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data.Configurations;
using QuanLyKhoKCN.Models.Entities;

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
    public DbSet<KiemKe> KiemKes => Set<KiemKe>();
    public DbSet<ChiTietKiemKe> ChiTietKiemKes => Set<ChiTietKiemKe>();
    public DbSet<YeuCauCapPhat> YeuCauCapPhats => Set<YeuCauCapPhat>();
    public DbSet<ChiTietYeuCau> ChiTietYeuCaus => Set<ChiTietYeuCau>();
    public DbSet<LichSuKho> LichSuKhos => Set<LichSuKho>();
    public DbSet<NhatKyHoatDong> NhatKyHoatDongs => Set<NhatKyHoatDong>();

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
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ProtectHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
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
