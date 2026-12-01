using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKhoKCN.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialWarehouseSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BoPhan",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaBoPhan = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    TenBoPhan = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoPhan", x => x.Id);
                    table.CheckConstraint("CK_BoPhan_MaBoPhan_NotBlank", "LEN(LTRIM(RTRIM([MaBoPhan]))) > 0");
                    table.CheckConstraint("CK_BoPhan_TenBoPhan_NotBlank", "LEN(LTRIM(RTRIM([TenBoPhan]))) > 0");
                });

            migrationBuilder.CreateTable(
                name: "DanhMuc",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaDanhMuc = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    TenDanhMuc = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MoTa = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DanhMuc", x => x.Id);
                    table.CheckConstraint("CK_DanhMuc_MaDanhMuc_NotBlank", "LEN(LTRIM(RTRIM([MaDanhMuc]))) > 0");
                    table.CheckConstraint("CK_DanhMuc_TenDanhMuc_NotBlank", "LEN(LTRIM(RTRIM([TenDanhMuc]))) > 0");
                });

            migrationBuilder.CreateTable(
                name: "DonViTinh",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaDonViTinh = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    TenDonViTinh = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DonViTinh", x => x.Id);
                    table.CheckConstraint("CK_DonViTinh_MaDonViTinh_NotBlank", "LEN(LTRIM(RTRIM([MaDonViTinh]))) > 0");
                    table.CheckConstraint("CK_DonViTinh_TenDonViTinh_NotBlank", "LEN(LTRIM(RTRIM([TenDonViTinh]))) > 0");
                });

            migrationBuilder.CreateTable(
                name: "Kho",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaKho = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    TenKho = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DiaChi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kho", x => x.Id);
                    table.CheckConstraint("CK_Kho_MaKho_NotBlank", "LEN(LTRIM(RTRIM([MaKho]))) > 0");
                    table.CheckConstraint("CK_Kho_TenKho_NotBlank", "LEN(LTRIM(RTRIM([TenKho]))) > 0");
                });

            migrationBuilder.CreateTable(
                name: "NhaCungCap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaNhaCungCap = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    TenNhaCungCap = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DiaChi = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SoDienThoai = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    NguoiLienHe = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NhaCungCap", x => x.Id);
                    table.CheckConstraint("CK_NhaCungCap_MaNhaCungCap_NotBlank", "LEN(LTRIM(RTRIM([MaNhaCungCap]))) > 0");
                    table.CheckConstraint("CK_NhaCungCap_TenNhaCungCap_NotBlank", "LEN(LTRIM(RTRIM([TenNhaCungCap]))) > 0");
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RoleId = table.Column<string>(type: "nvarchar(128)", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    HoTen = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BoPhanId = table.Column<int>(type: "int", nullable: true),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUsers_BoPhan_BoPhanId",
                        column: x => x.BoPhanId,
                        principalTable: "BoPhan",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ViTriKho",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    MaViTri = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    TenViTri = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ViTriKho", x => x.Id);
                    table.UniqueConstraint("AK_ViTriKho_Id_KhoId", x => new { x.Id, x.KhoId });
                    table.CheckConstraint("CK_ViTriKho_MaViTri_NotBlank", "LEN(LTRIM(RTRIM([MaViTri]))) > 0");
                    table.CheckConstraint("CK_ViTriKho_TenViTri_NotBlank", "LEN(LTRIM(RTRIM([TenViTri]))) > 0");
                    table.ForeignKey(
                        name: "FK_ViTriKho_Kho_KhoId",
                        column: x => x.KhoId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SanPham",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaSanPham = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    TenSanPham = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    MaQuet = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWSEQUENTIALID()"),
                    DanhMucId = table.Column<int>(type: "int", nullable: false),
                    DonViTinhId = table.Column<int>(type: "int", nullable: false),
                    NhaCungCapId = table.Column<int>(type: "int", nullable: true),
                    GiaNhap = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    TonKhoToiThieu = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DangHoatDong = table.Column<bool>(type: "bit", nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SanPham", x => x.Id);
                    table.CheckConstraint("CK_SanPham_GiaNhap", "[GiaNhap] >= 0");
                    table.CheckConstraint("CK_SanPham_MaSanPham_NotBlank", "LEN(LTRIM(RTRIM([MaSanPham]))) > 0");
                    table.CheckConstraint("CK_SanPham_TenSanPham_NotBlank", "LEN(LTRIM(RTRIM([TenSanPham]))) > 0");
                    table.CheckConstraint("CK_SanPham_TonKhoToiThieu", "[TonKhoToiThieu] >= 0");
                    table.ForeignKey(
                        name: "FK_SanPham_DanhMuc_DanhMucId",
                        column: x => x.DanhMucId,
                        principalTable: "DanhMuc",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SanPham_DonViTinh_DonViTinhId",
                        column: x => x.DonViTinhId,
                        principalTable: "DonViTinh",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SanPham_NhaCungCap_NhaCungCapId",
                        column: x => x.NhaCungCapId,
                        principalTable: "NhaCungCap",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(128)", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(128)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(128)", nullable: false),
                    RoleId = table.Column<string>(type: "nvarchar(128)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(128)", nullable: false),
                    LoginProvider = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KiemKe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaKiemKe = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    NguoiTaoId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    LyDo = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NgayChotSoLieu = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    NguoiDuyetId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    NgayDuyet = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KiemKe", x => x.Id);
                    table.UniqueConstraint("AK_KiemKe_Id_KhoId", x => new { x.Id, x.KhoId });
                    table.CheckConstraint("CK_KiemKe_ChotSoLieu", "[TrangThai] NOT IN (1, 2, 3) OR ([NgayChotSoLieu] IS NOT NULL AND [NgayChotSoLieu] >= [NgayTao])");
                    table.CheckConstraint("CK_KiemKe_Duyet", "([TrangThai] = 3 AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayChotSoLieu]) OR ([TrangThai] <> 3 AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL)");
                    table.CheckConstraint("CK_KiemKe_LyDo", "LEN(LTRIM(RTRIM([LyDo]))) > 0");
                    table.CheckConstraint("CK_KiemKe_MaKiemKe_NotBlank", "LEN(LTRIM(RTRIM([MaKiemKe]))) > 0");
                    table.CheckConstraint("CK_KiemKe_TrangThai", "[TrangThai] IN (0, 1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_KiemKe_AspNetUsers_NguoiDuyetId",
                        column: x => x.NguoiDuyetId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_KiemKe_AspNetUsers_NguoiTaoId",
                        column: x => x.NguoiTaoId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_KiemKe_Kho_KhoId",
                        column: x => x.KhoId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "NhatKyHoatDong",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NguoiThucHienId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ThoiGian = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LoaiThaoTac = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LoaiDoiTuong = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    KhoaDoiTuong = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    DuLieuThayDoi = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ThanhCong = table.Column<bool>(type: "bit", nullable: false),
                    ThongDiep = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DiaChiIp = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NhatKyHoatDong", x => x.Id);
                    table.CheckConstraint("CK_NhatKyHoatDong_Json", "[DuLieuThayDoi] IS NULL OR ISJSON([DuLieuThayDoi]) = 1");
                    table.CheckConstraint("CK_NhatKyHoatDong_LoaiDoiTuong", "LEN(LTRIM(RTRIM([LoaiDoiTuong]))) > 0");
                    table.CheckConstraint("CK_NhatKyHoatDong_LoaiThaoTac", "LEN(LTRIM(RTRIM([LoaiThaoTac]))) > 0");
                    table.ForeignKey(
                        name: "FK_NhatKyHoatDong_AspNetUsers_NguoiThucHienId",
                        column: x => x.NguoiThucHienId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PhieuNhap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhieuNhap = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    NhaCungCapId = table.Column<int>(type: "int", nullable: false),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NguoiTaoId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NguoiXacNhanId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    NgayXacNhan = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    GhiChu = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhieuNhap", x => x.Id);
                    table.UniqueConstraint("AK_PhieuNhap_Id_KhoId", x => new { x.Id, x.KhoId });
                    table.CheckConstraint("CK_PhieuNhap_MaPhieuNhap_NotBlank", "LEN(LTRIM(RTRIM([MaPhieuNhap]))) > 0");
                    table.CheckConstraint("CK_PhieuNhap_TrangThai", "[TrangThai] IN (0, 1, 2)");
                    table.CheckConstraint("CK_PhieuNhap_XacNhan", "([TrangThai] = 1 AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");
                    table.ForeignKey(
                        name: "FK_PhieuNhap_AspNetUsers_NguoiTaoId",
                        column: x => x.NguoiTaoId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuNhap_AspNetUsers_NguoiXacNhanId",
                        column: x => x.NguoiXacNhanId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuNhap_Kho_KhoId",
                        column: x => x.KhoId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuNhap_NhaCungCap_NhaCungCapId",
                        column: x => x.NhaCungCapId,
                        principalTable: "NhaCungCap",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "YeuCauCapPhat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaYeuCau = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    BoPhanId = table.Column<int>(type: "int", nullable: false),
                    NguoiYeuCauId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    LyDoSuDung = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NguoiDuyetId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    NgayDuyet = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    LyDoTuChoi = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YeuCauCapPhat", x => x.Id);
                    table.UniqueConstraint("AK_YeuCauCapPhat_Id_KhoId_BoPhanId", x => new { x.Id, x.KhoId, x.BoPhanId });
                    table.CheckConstraint("CK_YeuCauCapPhat_Duyet", "([TrangThai] IN (0, 5) AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL) OR ([TrangThai] IN (1, 2, 3, 4) AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayTao])");
                    table.CheckConstraint("CK_YeuCauCapPhat_LyDo", "LEN(LTRIM(RTRIM([LyDoSuDung]))) > 0");
                    table.CheckConstraint("CK_YeuCauCapPhat_MaYeuCau_NotBlank", "LEN(LTRIM(RTRIM([MaYeuCau]))) > 0");
                    table.CheckConstraint("CK_YeuCauCapPhat_TrangThai", "[TrangThai] IN (0, 1, 2, 3, 4, 5)");
                    table.CheckConstraint("CK_YeuCauCapPhat_TuChoi", "[TrangThai] <> 2 OR ([LyDoTuChoi] IS NOT NULL AND LEN(LTRIM(RTRIM([LyDoTuChoi]))) > 0)");
                    table.ForeignKey(
                        name: "FK_YeuCauCapPhat_AspNetUsers_NguoiDuyetId",
                        column: x => x.NguoiDuyetId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_YeuCauCapPhat_AspNetUsers_NguoiYeuCauId",
                        column: x => x.NguoiYeuCauId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_YeuCauCapPhat_BoPhan_BoPhanId",
                        column: x => x.BoPhanId,
                        principalTable: "BoPhan",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_YeuCauCapPhat_Kho_KhoId",
                        column: x => x.KhoId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TonKho",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    ViTriKhoId = table.Column<int>(type: "int", nullable: false),
                    SoLuong = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DonGiaBinhQuan = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    GiaTriTon = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false, computedColumnSql: "CONVERT(decimal(28,4), [SoLuong] * [DonGiaBinhQuan])", stored: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TonKho", x => x.Id);
                    table.CheckConstraint("CK_TonKho_DonGiaBinhQuan", "[DonGiaBinhQuan] >= 0");
                    table.CheckConstraint("CK_TonKho_SoLuong", "[SoLuong] >= 0");
                    table.ForeignKey(
                        name: "FK_TonKho_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TonKho_ViTriKho_ViTriKhoId",
                        column: x => x.ViTriKhoId,
                        principalTable: "ViTriKho",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChiTietKiemKe",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KiemKeId = table.Column<int>(type: "int", nullable: false),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    ViTriKhoId = table.Column<int>(type: "int", nullable: false),
                    SoLuongSoSach = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SoLuongThucTe = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true),
                    DonGiaSoSach = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ChenhLech = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: true, computedColumnSql: "CONVERT(decimal(18,3), [SoLuongThucTe] - [SoLuongSoSach])", stored: true),
                    PhienBanTonKho = table.Column<byte[]>(type: "binary(8)", fixedLength: true, maxLength: 8, nullable: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietKiemKe", x => x.Id);
                    table.UniqueConstraint("AK_ChiTietKiemKe_Id_SanPhamId_ViTriKhoId", x => new { x.Id, x.SanPhamId, x.ViTriKhoId });
                    table.CheckConstraint("CK_ChiTietKiemKe_DonGia", "[DonGiaSoSach] >= 0");
                    table.CheckConstraint("CK_ChiTietKiemKe_SoLuong", "[SoLuongSoSach] >= 0 AND ([SoLuongThucTe] IS NULL OR [SoLuongThucTe] >= 0)");
                    table.ForeignKey(
                        name: "FK_ChiTietKiemKe_KiemKe_KiemKeId_KhoId",
                        columns: x => new { x.KiemKeId, x.KhoId },
                        principalTable: "KiemKe",
                        principalColumns: new[] { "Id", "KhoId" });
                    table.ForeignKey(
                        name: "FK_ChiTietKiemKe_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChiTietKiemKe_ViTriKho_ViTriKhoId_KhoId",
                        columns: x => new { x.ViTriKhoId, x.KhoId },
                        principalTable: "ViTriKho",
                        principalColumns: new[] { "Id", "KhoId" });
                });

            migrationBuilder.CreateTable(
                name: "ChiTietPhieuNhap",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PhieuNhapId = table.Column<int>(type: "int", nullable: false),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    ViTriKhoId = table.Column<int>(type: "int", nullable: false),
                    SoLuong = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DonGia = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ThanhTien = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false, computedColumnSql: "CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietPhieuNhap", x => x.Id);
                    table.UniqueConstraint("AK_ChiTietPhieuNhap_Id_SanPhamId_ViTriKhoId", x => new { x.Id, x.SanPhamId, x.ViTriKhoId });
                    table.CheckConstraint("CK_ChiTietPhieuNhap_DonGia", "[DonGia] >= 0");
                    table.CheckConstraint("CK_ChiTietPhieuNhap_SoLuong", "[SoLuong] > 0");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuNhap_PhieuNhap_PhieuNhapId_KhoId",
                        columns: x => new { x.PhieuNhapId, x.KhoId },
                        principalTable: "PhieuNhap",
                        principalColumns: new[] { "Id", "KhoId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuNhap_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuNhap_ViTriKho_ViTriKhoId_KhoId",
                        columns: x => new { x.ViTriKhoId, x.KhoId },
                        principalTable: "ViTriKho",
                        principalColumns: new[] { "Id", "KhoId" });
                });

            migrationBuilder.CreateTable(
                name: "ChiTietYeuCau",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    YeuCauCapPhatId = table.Column<int>(type: "int", nullable: false),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    SoLuongDeNghi = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SoLuongDuyet = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SoLuongDaCap = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietYeuCau", x => x.Id);
                    table.UniqueConstraint("AK_ChiTietYeuCau_Id_SanPhamId", x => new { x.Id, x.SanPhamId });
                    table.CheckConstraint("CK_ChiTietYeuCau_SoLuong", "[SoLuongDeNghi] > 0 AND [SoLuongDuyet] >= 0 AND [SoLuongDuyet] <= [SoLuongDeNghi] AND [SoLuongDaCap] >= 0 AND [SoLuongDaCap] <= [SoLuongDuyet]");
                    table.ForeignKey(
                        name: "FK_ChiTietYeuCau_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChiTietYeuCau_YeuCauCapPhat_YeuCauCapPhatId",
                        column: x => x.YeuCauCapPhatId,
                        principalTable: "YeuCauCapPhat",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "PhieuXuat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhieuXuat = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    BoPhanId = table.Column<int>(type: "int", nullable: false),
                    YeuCauCapPhatId = table.Column<int>(type: "int", nullable: true),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NguoiTaoId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NguoiXacNhanId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    NgayXacNhan = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    GhiChu = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhieuXuat", x => x.Id);
                    table.UniqueConstraint("AK_PhieuXuat_Id_KhoId", x => new { x.Id, x.KhoId });
                    table.CheckConstraint("CK_PhieuXuat_MaPhieuXuat_NotBlank", "LEN(LTRIM(RTRIM([MaPhieuXuat]))) > 0");
                    table.CheckConstraint("CK_PhieuXuat_TrangThai", "[TrangThai] IN (0, 1, 2)");
                    table.CheckConstraint("CK_PhieuXuat_XacNhan", "([TrangThai] = 1 AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");
                    table.ForeignKey(
                        name: "FK_PhieuXuat_AspNetUsers_NguoiTaoId",
                        column: x => x.NguoiTaoId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuXuat_AspNetUsers_NguoiXacNhanId",
                        column: x => x.NguoiXacNhanId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuXuat_BoPhan_BoPhanId",
                        column: x => x.BoPhanId,
                        principalTable: "BoPhan",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuXuat_Kho_KhoId",
                        column: x => x.KhoId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuXuat_YeuCauCapPhat_YeuCauCapPhatId_KhoId_BoPhanId",
                        columns: x => new { x.YeuCauCapPhatId, x.KhoId, x.BoPhanId },
                        principalTable: "YeuCauCapPhat",
                        principalColumns: new[] { "Id", "KhoId", "BoPhanId" });
                });

            migrationBuilder.CreateTable(
                name: "ChiTietPhieuXuat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PhieuXuatId = table.Column<int>(type: "int", nullable: false),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    ViTriKhoId = table.Column<int>(type: "int", nullable: false),
                    ChiTietYeuCauId = table.Column<int>(type: "int", nullable: true),
                    SoLuong = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DonGia = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ThanhTien = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false, computedColumnSql: "CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietPhieuXuat", x => x.Id);
                    table.UniqueConstraint("AK_ChiTietPhieuXuat_Id_SanPhamId_ViTriKhoId", x => new { x.Id, x.SanPhamId, x.ViTriKhoId });
                    table.CheckConstraint("CK_ChiTietPhieuXuat_DonGia", "[DonGia] >= 0");
                    table.CheckConstraint("CK_ChiTietPhieuXuat_SoLuong", "[SoLuong] > 0");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuXuat_ChiTietYeuCau_ChiTietYeuCauId_SanPhamId",
                        columns: x => new { x.ChiTietYeuCauId, x.SanPhamId },
                        principalTable: "ChiTietYeuCau",
                        principalColumns: new[] { "Id", "SanPhamId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuXuat_PhieuXuat_PhieuXuatId_KhoId",
                        columns: x => new { x.PhieuXuatId, x.KhoId },
                        principalTable: "PhieuXuat",
                        principalColumns: new[] { "Id", "KhoId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuXuat_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuXuat_ViTriKho_ViTriKhoId_KhoId",
                        columns: x => new { x.ViTriKhoId, x.KhoId },
                        principalTable: "ViTriKho",
                        principalColumns: new[] { "Id", "KhoId" });
                });

            migrationBuilder.CreateTable(
                name: "LichSuKho",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    ViTriKhoId = table.Column<int>(type: "int", nullable: false),
                    LoaiBienDong = table.Column<int>(type: "int", nullable: false),
                    ChiTietPhieuNhapId = table.Column<int>(type: "int", nullable: true),
                    ChiTietPhieuXuatId = table.Column<int>(type: "int", nullable: true),
                    ChiTietKiemKeId = table.Column<int>(type: "int", nullable: true),
                    SoLuongTruoc = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SoLuongBienDong = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SoLuongSau = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    GiaTriTonTruoc = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false),
                    GiaTriTonSau = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false),
                    GiaTriBienDong = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false, computedColumnSql: "CONVERT(decimal(28,4), [GiaTriTonSau] - [GiaTriTonTruoc])", stored: true),
                    LyDo = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    NguoiThucHienId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LichSuKho", x => x.Id);
                    table.CheckConstraint("CK_LichSuKho_GiaTriTon", "[GiaTriTonTruoc] >= 0 AND [GiaTriTonSau] >= 0");
                    table.CheckConstraint("CK_LichSuKho_LyDo", "LEN(LTRIM(RTRIM([LyDo]))) > 0");
                    table.CheckConstraint("CK_LichSuKho_NguonChungTu", "([LoaiBienDong] = 1 AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 2 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [SoLuongBienDong] <> 0)");
                    table.CheckConstraint("CK_LichSuKho_SoLuong", "[SoLuongTruoc] >= 0 AND [SoLuongSau] >= 0 AND [SoLuongSau] = [SoLuongTruoc] + [SoLuongBienDong]");
                    table.ForeignKey(
                        name: "FK_LichSuKho_AspNetUsers_NguoiThucHienId",
                        column: x => x.NguoiThucHienId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LichSuKho_ChiTietKiemKe_ChiTietKiemKeId_SanPhamId_ViTriKhoId",
                        columns: x => new { x.ChiTietKiemKeId, x.SanPhamId, x.ViTriKhoId },
                        principalTable: "ChiTietKiemKe",
                        principalColumns: new[] { "Id", "SanPhamId", "ViTriKhoId" });
                    table.ForeignKey(
                        name: "FK_LichSuKho_ChiTietPhieuNhap_ChiTietPhieuNhapId_SanPhamId_ViTriKhoId",
                        columns: x => new { x.ChiTietPhieuNhapId, x.SanPhamId, x.ViTriKhoId },
                        principalTable: "ChiTietPhieuNhap",
                        principalColumns: new[] { "Id", "SanPhamId", "ViTriKhoId" });
                    table.ForeignKey(
                        name: "FK_LichSuKho_ChiTietPhieuXuat_ChiTietPhieuXuatId_SanPhamId_ViTriKhoId",
                        columns: x => new { x.ChiTietPhieuXuatId, x.SanPhamId, x.ViTriKhoId },
                        principalTable: "ChiTietPhieuXuat",
                        principalColumns: new[] { "Id", "SanPhamId", "ViTriKhoId" });
                    table.ForeignKey(
                        name: "FK_LichSuKho_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_LichSuKho_ViTriKho_ViTriKhoId",
                        column: x => x.ViTriKhoId,
                        principalTable: "ViTriKho",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true,
                filter: "[NormalizedName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_BoPhanId",
                table: "AspNetUsers",
                column: "BoPhanId");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BoPhan_MaBoPhan",
                table: "BoPhan",
                column: "MaBoPhan",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietKiemKe_KiemKeId_KhoId",
                table: "ChiTietKiemKe",
                columns: new[] { "KiemKeId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietKiemKe_KiemKeId_SanPhamId_ViTriKhoId",
                table: "ChiTietKiemKe",
                columns: new[] { "KiemKeId", "SanPhamId", "ViTriKhoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietKiemKe_SanPhamId",
                table: "ChiTietKiemKe",
                column: "SanPhamId");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietKiemKe_ViTriKhoId_KhoId",
                table: "ChiTietKiemKe",
                columns: new[] { "ViTriKhoId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuNhap_PhieuNhapId_KhoId",
                table: "ChiTietPhieuNhap",
                columns: new[] { "PhieuNhapId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuNhap_PhieuNhapId_SanPhamId_ViTriKhoId",
                table: "ChiTietPhieuNhap",
                columns: new[] { "PhieuNhapId", "SanPhamId", "ViTriKhoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuNhap_SanPhamId",
                table: "ChiTietPhieuNhap",
                column: "SanPhamId");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuNhap_ViTriKhoId_KhoId",
                table: "ChiTietPhieuNhap",
                columns: new[] { "ViTriKhoId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuXuat_ChiTietYeuCauId_SanPhamId",
                table: "ChiTietPhieuXuat",
                columns: new[] { "ChiTietYeuCauId", "SanPhamId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuXuat_PhieuXuatId_KhoId",
                table: "ChiTietPhieuXuat",
                columns: new[] { "PhieuXuatId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuXuat_PhieuXuatId_SanPhamId_ViTriKhoId",
                table: "ChiTietPhieuXuat",
                columns: new[] { "PhieuXuatId", "SanPhamId", "ViTriKhoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuXuat_SanPhamId",
                table: "ChiTietPhieuXuat",
                column: "SanPhamId");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuXuat_ViTriKhoId_KhoId",
                table: "ChiTietPhieuXuat",
                columns: new[] { "ViTriKhoId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietYeuCau_SanPhamId",
                table: "ChiTietYeuCau",
                column: "SanPhamId");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietYeuCau_YeuCauCapPhatId_SanPhamId",
                table: "ChiTietYeuCau",
                columns: new[] { "YeuCauCapPhatId", "SanPhamId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DanhMuc_MaDanhMuc",
                table: "DanhMuc",
                column: "MaDanhMuc",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DonViTinh_MaDonViTinh",
                table: "DonViTinh",
                column: "MaDonViTinh",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kho_MaKho",
                table: "Kho",
                column: "MaKho",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KiemKe_KhoId_TrangThai_NgayTao",
                table: "KiemKe",
                columns: new[] { "KhoId", "TrangThai", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_KiemKe_MaKiemKe",
                table: "KiemKe",
                column: "MaKiemKe",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KiemKe_NguoiDuyetId",
                table: "KiemKe",
                column: "NguoiDuyetId");

            migrationBuilder.CreateIndex(
                name: "IX_KiemKe_NguoiTaoId",
                table: "KiemKe",
                column: "NguoiTaoId");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietKiemKeId",
                table: "LichSuKho",
                column: "ChiTietKiemKeId",
                unique: true,
                filter: "[ChiTietKiemKeId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietKiemKeId_SanPhamId_ViTriKhoId",
                table: "LichSuKho",
                columns: new[] { "ChiTietKiemKeId", "SanPhamId", "ViTriKhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuNhapId",
                table: "LichSuKho",
                column: "ChiTietPhieuNhapId",
                unique: true,
                filter: "[ChiTietPhieuNhapId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuNhapId_SanPhamId_ViTriKhoId",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuNhapId", "SanPhamId", "ViTriKhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuXuatId",
                table: "LichSuKho",
                column: "ChiTietPhieuXuatId",
                unique: true,
                filter: "[ChiTietPhieuXuatId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuXuatId_SanPhamId_ViTriKhoId",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuXuatId", "SanPhamId", "ViTriKhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_LoaiBienDong_NgayTao",
                table: "LichSuKho",
                columns: new[] { "LoaiBienDong", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_NguoiThucHienId",
                table: "LichSuKho",
                column: "NguoiThucHienId");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_SanPhamId_ViTriKhoId_NgayTao",
                table: "LichSuKho",
                columns: new[] { "SanPhamId", "ViTriKhoId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ViTriKhoId",
                table: "LichSuKho",
                column: "ViTriKhoId");

            migrationBuilder.CreateIndex(
                name: "IX_NhaCungCap_MaNhaCungCap",
                table: "NhaCungCap",
                column: "MaNhaCungCap",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyHoatDong_LoaiDoiTuong_KhoaDoiTuong_ThoiGian",
                table: "NhatKyHoatDong",
                columns: new[] { "LoaiDoiTuong", "KhoaDoiTuong", "ThoiGian" });

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyHoatDong_NguoiThucHienId_ThoiGian",
                table: "NhatKyHoatDong",
                columns: new[] { "NguoiThucHienId", "ThoiGian" });

            migrationBuilder.CreateIndex(
                name: "IX_NhatKyHoatDong_ThoiGian",
                table: "NhatKyHoatDong",
                column: "ThoiGian");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNhap_KhoId_NgayTao",
                table: "PhieuNhap",
                columns: new[] { "KhoId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNhap_MaPhieuNhap",
                table: "PhieuNhap",
                column: "MaPhieuNhap",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNhap_NguoiTaoId",
                table: "PhieuNhap",
                column: "NguoiTaoId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNhap_NguoiXacNhanId",
                table: "PhieuNhap",
                column: "NguoiXacNhanId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNhap_NhaCungCapId",
                table: "PhieuNhap",
                column: "NhaCungCapId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNhap_TrangThai_NgayTao",
                table: "PhieuNhap",
                columns: new[] { "TrangThai", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_BoPhanId",
                table: "PhieuXuat",
                column: "BoPhanId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_KhoId_NgayTao",
                table: "PhieuXuat",
                columns: new[] { "KhoId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_MaPhieuXuat",
                table: "PhieuXuat",
                column: "MaPhieuXuat",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_NguoiTaoId",
                table: "PhieuXuat",
                column: "NguoiTaoId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_NguoiXacNhanId",
                table: "PhieuXuat",
                column: "NguoiXacNhanId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_TrangThai_NgayTao",
                table: "PhieuXuat",
                columns: new[] { "TrangThai", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_YeuCauCapPhatId_KhoId_BoPhanId",
                table: "PhieuXuat",
                columns: new[] { "YeuCauCapPhatId", "KhoId", "BoPhanId" });

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_DanhMucId_DangHoatDong_TenSanPham",
                table: "SanPham",
                columns: new[] { "DanhMucId", "DangHoatDong", "TenSanPham" });

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_DonViTinhId",
                table: "SanPham",
                column: "DonViTinhId");

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_MaQuet",
                table: "SanPham",
                column: "MaQuet",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_MaSanPham",
                table: "SanPham",
                column: "MaSanPham",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_NhaCungCapId",
                table: "SanPham",
                column: "NhaCungCapId");

            migrationBuilder.CreateIndex(
                name: "IX_TonKho_SanPhamId_ViTriKhoId",
                table: "TonKho",
                columns: new[] { "SanPhamId", "ViTriKhoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TonKho_ViTriKhoId",
                table: "TonKho",
                column: "ViTriKhoId");

            migrationBuilder.CreateIndex(
                name: "IX_ViTriKho_KhoId_MaViTri",
                table: "ViTriKho",
                columns: new[] { "KhoId", "MaViTri" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauCapPhat_BoPhanId",
                table: "YeuCauCapPhat",
                column: "BoPhanId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauCapPhat_KhoId",
                table: "YeuCauCapPhat",
                column: "KhoId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauCapPhat_MaYeuCau",
                table: "YeuCauCapPhat",
                column: "MaYeuCau",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauCapPhat_NguoiDuyetId",
                table: "YeuCauCapPhat",
                column: "NguoiDuyetId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauCapPhat_NguoiYeuCauId_NgayTao",
                table: "YeuCauCapPhat",
                columns: new[] { "NguoiYeuCauId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauCapPhat_TrangThai_NgayTao",
                table: "YeuCauCapPhat",
                columns: new[] { "TrangThai", "NgayTao" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            migrationBuilder.DropTable(
                name: "LichSuKho");

            migrationBuilder.DropTable(
                name: "NhatKyHoatDong");

            migrationBuilder.DropTable(
                name: "TonKho");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.DropTable(
                name: "ChiTietKiemKe");

            migrationBuilder.DropTable(
                name: "ChiTietPhieuNhap");

            migrationBuilder.DropTable(
                name: "ChiTietPhieuXuat");

            migrationBuilder.DropTable(
                name: "KiemKe");

            migrationBuilder.DropTable(
                name: "PhieuNhap");

            migrationBuilder.DropTable(
                name: "ChiTietYeuCau");

            migrationBuilder.DropTable(
                name: "PhieuXuat");

            migrationBuilder.DropTable(
                name: "ViTriKho");

            migrationBuilder.DropTable(
                name: "SanPham");

            migrationBuilder.DropTable(
                name: "YeuCauCapPhat");

            migrationBuilder.DropTable(
                name: "DanhMuc");

            migrationBuilder.DropTable(
                name: "DonViTinh");

            migrationBuilder.DropTable(
                name: "NhaCungCap");

            migrationBuilder.DropTable(
                name: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "Kho");

            migrationBuilder.DropTable(
                name: "BoPhan");
        }
    }
}
