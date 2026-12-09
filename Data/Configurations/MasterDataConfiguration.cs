using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Models.Entities;
using static QuanLyKhoKCN.Data.Configurations.ConfigurationHelpers;

namespace QuanLyKhoKCN.Data.Configurations;

internal static class MasterDataConfiguration
{
    internal static void Configure(ModelBuilder model)
    {
        var category = Entity<DanhMuc>(model, "DanhMuc");
        Code(category, nameof(DanhMuc.MaDanhMuc));
        Name(category, nameof(DanhMuc.TenDanhMuc));
        category.Property(e => e.MoTa).HasMaxLength(1000);

        var unit = Entity<DonViTinh>(model, "DonViTinh");
        Code(unit, nameof(DonViTinh.MaDonViTinh));
        Name(unit, nameof(DonViTinh.TenDonViTinh));

        var department = Entity<BoPhan>(model, "BoPhan");
        Code(department, nameof(BoPhan.MaBoPhan));
        Name(department, nameof(BoPhan.TenBoPhan));

        var warehouse = Entity<Kho>(model, "Kho");
        Code(warehouse, nameof(Kho.MaKho));
        Name(warehouse, nameof(Kho.TenKho));
        warehouse.Property(e => e.DiaChi).HasMaxLength(500);

        var location = Entity<ViTriKho>(model, "ViTriKho");
        location.Property(e => e.MaViTri).HasMaxLength(50).UseCollation("Vietnamese_100_CI_AS").IsRequired();
        Name(location, nameof(ViTriKho.TenViTri));
        Check(location, "MaViTri_NotBlank", "LEN(LTRIM(RTRIM([MaViTri]))) > 0");
        location.HasIndex(e => new { e.KhoId, e.MaViTri }).IsUnique();
        location.HasAlternateKey(e => new { e.Id, e.KhoId });
        location.HasOne(e => e.Kho).WithMany(e => e.ViTris).HasForeignKey(e => e.KhoId).OnDelete(DeleteBehavior.NoAction);

        var supplier = Entity<NhaCungCap>(model, "NhaCungCap");
        Code(supplier, nameof(NhaCungCap.MaNhaCungCap));
        Name(supplier, nameof(NhaCungCap.TenNhaCungCap));
        supplier.Property(e => e.DiaChi).HasMaxLength(500);
        supplier.Property(e => e.SoDienThoai).HasMaxLength(30);
        supplier.Property(e => e.Email).HasMaxLength(254);
        supplier.Property(e => e.NguoiLienHe).HasMaxLength(200);

        var product = Entity<SanPham>(model, "SanPham");
        Code(product, nameof(SanPham.MaSanPham));
        Name(product, nameof(SanPham.TenSanPham));
        product.Property(e => e.MaQuet).HasDefaultValueSql("NEWSEQUENTIALID()");
        product.HasIndex(e => e.MaQuet).IsUnique();
        product.Property(e => e.GiaNhap).HasPrecision(18, 4);
        product.Property(e => e.TonKhoToiThieu).HasPrecision(18, 3);
        product.Property(e => e.HangSanXuat).HasMaxLength(200);
        product.Property(e => e.ModelNhaSanXuat).HasMaxLength(100);
        product.Property(e => e.QuyCach).HasMaxLength(2000);
        product.Property(e => e.MoTa).HasMaxLength(4000);
        product.Property(e => e.Barcode).HasMaxLength(100).UseCollation("Vietnamese_100_CI_AS");
        product.Property(e => e.TenTepAnh).HasMaxLength(80);
        product.Property(e => e.TonKhoToiDa).HasPrecision(18, 3);
        product.Property(e => e.DiemDatHangLai).HasPrecision(18, 3);
        product.HasIndex(e => e.Barcode).IsUnique().HasFilter("[Barcode] IS NOT NULL");
        product.HasOne(e => e.KhoMacDinh).WithMany().HasForeignKey(e => e.KhoMacDinhId).OnDelete(DeleteBehavior.NoAction);
        product.HasOne(e => e.ViTriMacDinh).WithMany().HasForeignKey(e => e.ViTriMacDinhId).OnDelete(DeleteBehavior.NoAction);
        product.HasIndex(e => new { e.DanhMucId, e.DangHoatDong, e.TenSanPham });
        product.HasOne(e => e.DanhMuc).WithMany(e => e.SanPhams).HasForeignKey(e => e.DanhMucId).OnDelete(DeleteBehavior.NoAction);
        product.HasOne(e => e.DonViTinh).WithMany(e => e.SanPhams).HasForeignKey(e => e.DonViTinhId).OnDelete(DeleteBehavior.NoAction);
        product.HasOne(e => e.NhaCungCap).WithMany().HasForeignKey(e => e.NhaCungCapId).OnDelete(DeleteBehavior.NoAction);
        Check(product, "GiaNhap", "[GiaNhap] >= 0");
        Check(product, "TonKhoToiThieu", "[TonKhoToiThieu] >= 0");
        Check(product, "TonKhoToiDa", "[TonKhoToiDa] IS NULL OR [TonKhoToiDa] >= [TonKhoToiThieu]");
        Check(product, "DiemDatHangLai", "[DiemDatHangLai] IS NULL OR [DiemDatHangLai] >= 0");
        Check(product, "DiemDatHangLai_ToiDa", "[TonKhoToiDa] IS NULL OR [DiemDatHangLai] IS NULL OR [DiemDatHangLai] <= [TonKhoToiDa]");

        var user = model.Entity<ApplicationUser>();
        user.Property(e => e.Id).HasMaxLength(128);
        user.Property(e => e.HoTen).HasMaxLength(200).IsRequired();
        user.Property(e => e.NgayTao).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
        user.Property(e => e.ThongBaoDaXemLuc).HasPrecision(3);
        user.HasOne(e => e.BoPhan).WithMany().HasForeignKey(e => e.BoPhanId).OnDelete(DeleteBehavior.NoAction);
        model.Entity<IdentityRole>().Property(e => e.Id).HasMaxLength(128);
        model.Entity<IdentityUserLogin<string>>().Property(e => e.LoginProvider).HasMaxLength(128);
        model.Entity<IdentityUserLogin<string>>().Property(e => e.ProviderKey).HasMaxLength(128);
        model.Entity<IdentityUserToken<string>>().Property(e => e.LoginProvider).HasMaxLength(128);
        model.Entity<IdentityUserToken<string>>().Property(e => e.Name).HasMaxLength(128);
    }
}
