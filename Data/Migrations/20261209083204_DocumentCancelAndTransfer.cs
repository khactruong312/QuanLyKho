using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKhoKCN.Data.Migrations
{
    /// <inheritdoc />
    public partial class DocumentCancelAndTransfer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuXuat_TrangThai",
                table: "PhieuXuat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuXuat_XacNhan",
                table: "PhieuXuat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNhap_TrangThai",
                table: "PhieuNhap");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNhap_XacNhan",
                table: "PhieuNhap");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuNhapId",
                table: "LichSuKho");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuXuatId",
                table: "LichSuKho");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho");

            migrationBuilder.AddColumn<string>(
                name: "LyDoHuy",
                table: "PhieuXuat",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NgayHuy",
                table: "PhieuXuat",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NguoiHuyId",
                table: "PhieuXuat",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LyDoHuy",
                table: "PhieuNhap",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NgayHuy",
                table: "PhieuNhap",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NguoiHuyId",
                table: "PhieuNhap",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ChiTietPhieuChuyenId",
                table: "LichSuKho",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PhieuChuyenKho",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhieuChuyen = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    KhoDiId = table.Column<int>(type: "int", nullable: false),
                    KhoDenId = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_PhieuChuyenKho", x => x.Id);
                    table.UniqueConstraint("AK_PhieuChuyenKho_Id_KhoDiId_KhoDenId", x => new { x.Id, x.KhoDiId, x.KhoDenId });
                    table.CheckConstraint("CK_PhieuChuyenKho_MaPhieuChuyen_NotBlank", "LEN(LTRIM(RTRIM([MaPhieuChuyen]))) > 0");
                    table.CheckConstraint("CK_PhieuChuyenKho_TrangThai", "[TrangThai] IN (0, 1, 2)");
                    table.CheckConstraint("CK_PhieuChuyenKho_XacNhan", "([TrangThai] IN (1) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");
                    table.ForeignKey(
                        name: "FK_PhieuChuyenKho_AspNetUsers_NguoiTaoId",
                        column: x => x.NguoiTaoId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuChuyenKho_AspNetUsers_NguoiXacNhanId",
                        column: x => x.NguoiXacNhanId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuChuyenKho_Kho_KhoDenId",
                        column: x => x.KhoDenId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuChuyenKho_Kho_KhoDiId",
                        column: x => x.KhoDiId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ChiTietPhieuChuyen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PhieuChuyenKhoId = table.Column<int>(type: "int", nullable: false),
                    KhoDiId = table.Column<int>(type: "int", nullable: false),
                    KhoDenId = table.Column<int>(type: "int", nullable: false),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    ViTriDiId = table.Column<int>(type: "int", nullable: false),
                    ViTriDenId = table.Column<int>(type: "int", nullable: false),
                    SoLuong = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DonGia = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ThanhTien = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false, computedColumnSql: "CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietPhieuChuyen", x => x.Id);
                    table.UniqueConstraint("AK_ChiTietPhieuChuyen_Id_SanPhamId", x => new { x.Id, x.SanPhamId });
                    table.CheckConstraint("CK_ChiTietPhieuChuyen_DonGia", "[DonGia] >= 0");
                    table.CheckConstraint("CK_ChiTietPhieuChuyen_SoLuong", "[SoLuong] > 0");
                    table.CheckConstraint("CK_ChiTietPhieuChuyen_ViTri", "[ViTriDiId] <> [ViTriDenId]");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuChuyen_PhieuChuyenKho_PhieuChuyenKhoId_KhoDiId_KhoDenId",
                        columns: x => new { x.PhieuChuyenKhoId, x.KhoDiId, x.KhoDenId },
                        principalTable: "PhieuChuyenKho",
                        principalColumns: new[] { "Id", "KhoDiId", "KhoDenId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuChuyen_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuChuyen_ViTriKho_ViTriDenId_KhoDenId",
                        columns: x => new { x.ViTriDenId, x.KhoDenId },
                        principalTable: "ViTriKho",
                        principalColumns: new[] { "Id", "KhoId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuChuyen_ViTriKho_ViTriDiId_KhoDiId",
                        columns: x => new { x.ViTriDiId, x.KhoDiId },
                        principalTable: "ViTriKho",
                        principalColumns: new[] { "Id", "KhoId" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuXuat_NguoiHuyId",
                table: "PhieuXuat",
                column: "NguoiHuyId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuXuat_HuySauXacNhan",
                table: "PhieuXuat",
                sql: "([TrangThai] = 3 AND [NguoiHuyId] IS NOT NULL AND [NgayHuy] IS NOT NULL AND [NgayHuy] >= [NgayXacNhan] AND LEN(LTRIM(RTRIM([LyDoHuy]))) > 0) OR ([TrangThai] <> 3 AND [NguoiHuyId] IS NULL AND [NgayHuy] IS NULL AND [LyDoHuy] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuXuat_TrangThai",
                table: "PhieuXuat",
                sql: "[TrangThai] IN (0, 1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuXuat_XacNhan",
                table: "PhieuXuat",
                sql: "([TrangThai] IN (1, 3) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuNhap_NguoiHuyId",
                table: "PhieuNhap",
                column: "NguoiHuyId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNhap_HuySauXacNhan",
                table: "PhieuNhap",
                sql: "([TrangThai] = 3 AND [NguoiHuyId] IS NOT NULL AND [NgayHuy] IS NOT NULL AND [NgayHuy] >= [NgayXacNhan] AND LEN(LTRIM(RTRIM([LyDoHuy]))) > 0) OR ([TrangThai] <> 3 AND [NguoiHuyId] IS NULL AND [NgayHuy] IS NULL AND [LyDoHuy] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNhap_TrangThai",
                table: "PhieuNhap",
                sql: "[TrangThai] IN (0, 1, 2, 3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNhap_XacNhan",
                table: "PhieuNhap",
                sql: "([TrangThai] IN (1, 3) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuChuyenId_LoaiBienDong",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuChuyenId", "LoaiBienDong" },
                unique: true,
                filter: "[ChiTietPhieuChuyenId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuChuyenId_SanPhamId",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuChuyenId", "SanPhamId" });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuNhapId_LoaiBienDong",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuNhapId", "LoaiBienDong" },
                unique: true,
                filter: "[ChiTietPhieuNhapId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuXuatId_LoaiBienDong",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuXuatId", "LoaiBienDong" },
                unique: true,
                filter: "[ChiTietPhieuXuatId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho",
                sql: "([LoaiBienDong] IN (1, 4) AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND (([LoaiBienDong] = 1 AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 4 AND [SoLuongBienDong] < 0))) OR ([LoaiBienDong] IN (2, 5) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND (([LoaiBienDong] = 2 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 5 AND [SoLuongBienDong] > 0))) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [ChiTietPhieuChuyenId] IS NULL AND [SoLuongBienDong] <> 0) OR ([LoaiBienDong] IN (6, 7) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NOT NULL AND (([LoaiBienDong] = 6 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 7 AND [SoLuongBienDong] > 0)))");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuChuyen_PhieuChuyenKhoId_KhoDiId_KhoDenId",
                table: "ChiTietPhieuChuyen",
                columns: new[] { "PhieuChuyenKhoId", "KhoDiId", "KhoDenId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuChuyen_PhieuChuyenKhoId_SanPhamId_ViTriDiId_ViTriDenId",
                table: "ChiTietPhieuChuyen",
                columns: new[] { "PhieuChuyenKhoId", "SanPhamId", "ViTriDiId", "ViTriDenId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuChuyen_SanPhamId",
                table: "ChiTietPhieuChuyen",
                column: "SanPhamId");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuChuyen_ViTriDenId_KhoDenId",
                table: "ChiTietPhieuChuyen",
                columns: new[] { "ViTriDenId", "KhoDenId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuChuyen_ViTriDiId_KhoDiId",
                table: "ChiTietPhieuChuyen",
                columns: new[] { "ViTriDiId", "KhoDiId" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuChuyenKho_KhoDenId_NgayTao",
                table: "PhieuChuyenKho",
                columns: new[] { "KhoDenId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuChuyenKho_KhoDiId_NgayTao",
                table: "PhieuChuyenKho",
                columns: new[] { "KhoDiId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuChuyenKho_MaPhieuChuyen",
                table: "PhieuChuyenKho",
                column: "MaPhieuChuyen",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhieuChuyenKho_NguoiTaoId",
                table: "PhieuChuyenKho",
                column: "NguoiTaoId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuChuyenKho_NguoiXacNhanId",
                table: "PhieuChuyenKho",
                column: "NguoiXacNhanId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuChuyenKho_TrangThai_NgayTao",
                table: "PhieuChuyenKho",
                columns: new[] { "TrangThai", "NgayTao" });

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuKho_ChiTietPhieuChuyen_ChiTietPhieuChuyenId_SanPhamId",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuChuyenId", "SanPhamId" },
                principalTable: "ChiTietPhieuChuyen",
                principalColumns: new[] { "Id", "SanPhamId" });

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuNhap_AspNetUsers_NguoiHuyId",
                table: "PhieuNhap",
                column: "NguoiHuyId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_PhieuXuat_AspNetUsers_NguoiHuyId",
                table: "PhieuXuat",
                column: "NguoiHuyId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LichSuKho_ChiTietPhieuChuyen_ChiTietPhieuChuyenId_SanPhamId",
                table: "LichSuKho");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuNhap_AspNetUsers_NguoiHuyId",
                table: "PhieuNhap");

            migrationBuilder.DropForeignKey(
                name: "FK_PhieuXuat_AspNetUsers_NguoiHuyId",
                table: "PhieuXuat");

            migrationBuilder.DropTable(
                name: "ChiTietPhieuChuyen");

            migrationBuilder.DropTable(
                name: "PhieuChuyenKho");

            migrationBuilder.DropIndex(
                name: "IX_PhieuXuat_NguoiHuyId",
                table: "PhieuXuat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuXuat_HuySauXacNhan",
                table: "PhieuXuat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuXuat_TrangThai",
                table: "PhieuXuat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuXuat_XacNhan",
                table: "PhieuXuat");

            migrationBuilder.DropIndex(
                name: "IX_PhieuNhap_NguoiHuyId",
                table: "PhieuNhap");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNhap_HuySauXacNhan",
                table: "PhieuNhap");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNhap_TrangThai",
                table: "PhieuNhap");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PhieuNhap_XacNhan",
                table: "PhieuNhap");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuChuyenId_LoaiBienDong",
                table: "LichSuKho");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuChuyenId_SanPhamId",
                table: "LichSuKho");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuNhapId_LoaiBienDong",
                table: "LichSuKho");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuXuatId_LoaiBienDong",
                table: "LichSuKho");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho");

            migrationBuilder.DropColumn(
                name: "LyDoHuy",
                table: "PhieuXuat");

            migrationBuilder.DropColumn(
                name: "NgayHuy",
                table: "PhieuXuat");

            migrationBuilder.DropColumn(
                name: "NguoiHuyId",
                table: "PhieuXuat");

            migrationBuilder.DropColumn(
                name: "LyDoHuy",
                table: "PhieuNhap");

            migrationBuilder.DropColumn(
                name: "NgayHuy",
                table: "PhieuNhap");

            migrationBuilder.DropColumn(
                name: "NguoiHuyId",
                table: "PhieuNhap");

            migrationBuilder.DropColumn(
                name: "ChiTietPhieuChuyenId",
                table: "LichSuKho");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuXuat_TrangThai",
                table: "PhieuXuat",
                sql: "[TrangThai] IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuXuat_XacNhan",
                table: "PhieuXuat",
                sql: "([TrangThai] = 1 AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNhap_TrangThai",
                table: "PhieuNhap",
                sql: "[TrangThai] IN (0, 1, 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PhieuNhap_XacNhan",
                table: "PhieuNhap",
                sql: "([TrangThai] = 1 AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuNhapId",
                table: "LichSuKho",
                column: "ChiTietPhieuNhapId",
                unique: true,
                filter: "[ChiTietPhieuNhapId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuXuatId",
                table: "LichSuKho",
                column: "ChiTietPhieuXuatId",
                unique: true,
                filter: "[ChiTietPhieuXuatId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho",
                sql: "([LoaiBienDong] = 1 AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 2 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [SoLuongBienDong] <> 0)");
        }
    }
}
