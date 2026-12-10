using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Data.Configurations;

internal static class ConfigurationHelpers
{
    internal static EntityTypeBuilder<T> Entity<T>(ModelBuilder model, string table) where T : Entity
    {
        var builder = model.Entity<T>();
        builder.ToTable(table);
        builder.HasKey(e => e.Id);
        builder.Property(e => e.RowVersion).IsRowVersion();
        builder.Property(e => e.NgayTao).HasPrecision(3).HasDefaultValueSql("SYSUTCDATETIME()");
        return builder;
    }

    internal static void Code<T>(EntityTypeBuilder<T> builder, string property) where T : class
    {
        builder.Property<string>(property).HasMaxLength(50).UseCollation("Vietnamese_100_CI_AS").IsRequired();
        builder.HasIndex(property).IsUnique();
        Check(builder, $"{property}_NotBlank", $"LEN(LTRIM(RTRIM([{property}]))) > 0");
    }

    internal static void Name<T>(EntityTypeBuilder<T> builder, string property) where T : class
    {
        builder.Property<string>(property).HasMaxLength(200).IsRequired();
        Check(builder, $"{property}_NotBlank", $"LEN(LTRIM(RTRIM([{property}]))) > 0");
    }

    internal static void User<T>(EntityTypeBuilder<T> builder, string property) where T : class
    {
        builder.Property<string>(property).HasMaxLength(128);
        builder.HasOne<ApplicationUser>().WithMany().HasForeignKey(property).OnDelete(DeleteBehavior.NoAction);
    }

    internal static void Check<T>(EntityTypeBuilder<T> builder, string suffix, string sql) where T : class
        => builder.ToTable(table => table.HasCheckConstraint($"CK_{builder.Metadata.GetTableName()}_{suffix}", sql));

    /// <summary>Phiếu nhập và phiếu xuất: nháp → đã xác nhận → (Quản trị viên) hủy sau xác nhận; hoặc nháp → đã hủy.</summary>
    internal static void Document<T>(EntityTypeBuilder<T> builder) where T : class
    {
        Confirmation(builder, "[TrangThai] IN (0, 1, 2, 3)", "1, 3", "0, 2");
        builder.HasIndex("KhoId", "NgayTao");
        User(builder, "NguoiHuyId");
        builder.Property<DateTimeOffset?>("NgayHuy").HasPrecision(3);
        builder.Property<string>("LyDoHuy").HasMaxLength(500);
        Check(builder, "HuySauXacNhan", "([TrangThai] = 3 AND [NguoiHuyId] IS NOT NULL AND [NgayHuy] IS NOT NULL AND [NgayHuy] >= [NgayXacNhan] AND LEN(LTRIM(RTRIM([LyDoHuy]))) > 0) OR ([TrangThai] <> 3 AND [NguoiHuyId] IS NULL AND [NgayHuy] IS NULL AND [LyDoHuy] IS NULL)");
    }

    /// <summary>Người tạo, người/thời điểm xác nhận, ghi chú và trạng thái của một chứng từ kho.</summary>
    internal static void Confirmation<T>(EntityTypeBuilder<T> builder, string statuses, string confirmed, string unconfirmed) where T : class
    {
        User(builder, "NguoiTaoId");
        User(builder, "NguoiXacNhanId");
        builder.Property<DateTimeOffset?>("NgayXacNhan").HasPrecision(3);
        builder.Property<string>("GhiChu").HasMaxLength(2000);
        builder.HasIndex("TrangThai", "NgayTao");
        Check(builder, "TrangThai", statuses);
        Check(builder, "XacNhan", $"([TrangThai] IN ({confirmed}) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN ({unconfirmed}) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");
    }
}
