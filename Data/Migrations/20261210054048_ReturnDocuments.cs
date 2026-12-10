using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKhoKCN.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReturnDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho");

            migrationBuilder.AddColumn<int>(
                name: "ChiTietPhieuTraId",
                table: "LichSuKho",
                type: "int",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ChiTietPhieuXuat_Id_SanPhamId",
                table: "ChiTietPhieuXuat",
                columns: new[] { "Id", "SanPhamId" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ChiTietPhieuNhap_Id_SanPhamId",
                table: "ChiTietPhieuNhap",
                columns: new[] { "Id", "SanPhamId" });

            migrationBuilder.CreateTable(
                name: "PhieuTraHang",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MaPhieuTra = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Vietnamese_100_CI_AS"),
                    Loai = table.Column<int>(type: "int", nullable: false),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    PhieuXuatId = table.Column<int>(type: "int", nullable: true),
                    PhieuNhapId = table.Column<int>(type: "int", nullable: true),
                    TrangThai = table.Column<int>(type: "int", nullable: false),
                    NguoiTaoId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NguoiXacNhanId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    NgayXacNhan = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    GhiChu = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NguoiHuyId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    NgayHuy = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    LyDoHuy = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhieuTraHang", x => x.Id);
                    table.UniqueConstraint("AK_PhieuTraHang_Id_KhoId", x => new { x.Id, x.KhoId });
                    table.CheckConstraint("CK_PhieuTraHang_HuySauXacNhan", "([TrangThai] = 3 AND [NguoiHuyId] IS NOT NULL AND [NgayHuy] IS NOT NULL AND [NgayHuy] >= [NgayXacNhan] AND LEN(LTRIM(RTRIM([LyDoHuy]))) > 0) OR ([TrangThai] <> 3 AND [NguoiHuyId] IS NULL AND [NgayHuy] IS NULL AND [LyDoHuy] IS NULL)");
                    table.CheckConstraint("CK_PhieuTraHang_LyDo", "LEN(LTRIM(RTRIM([GhiChu]))) > 0");
                    table.CheckConstraint("CK_PhieuTraHang_MaPhieuTra_NotBlank", "LEN(LTRIM(RTRIM([MaPhieuTra]))) > 0");
                    table.CheckConstraint("CK_PhieuTraHang_Nguon", "([Loai] = 1 AND [PhieuXuatId] IS NOT NULL AND [PhieuNhapId] IS NULL) OR ([Loai] = 2 AND [PhieuNhapId] IS NOT NULL AND [PhieuXuatId] IS NULL)");
                    table.CheckConstraint("CK_PhieuTraHang_TrangThai", "[TrangThai] IN (0, 1, 2, 3)");
                    table.CheckConstraint("CK_PhieuTraHang_TrangThaiTra", "[TrangThai] IN (1, 3)");
                    table.CheckConstraint("CK_PhieuTraHang_XacNhan", "([TrangThai] IN (1, 3) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)");
                    table.ForeignKey(
                        name: "FK_PhieuTraHang_AspNetUsers_NguoiHuyId",
                        column: x => x.NguoiHuyId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuTraHang_AspNetUsers_NguoiTaoId",
                        column: x => x.NguoiTaoId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuTraHang_AspNetUsers_NguoiXacNhanId",
                        column: x => x.NguoiXacNhanId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuTraHang_Kho_KhoId",
                        column: x => x.KhoId,
                        principalTable: "Kho",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_PhieuTraHang_PhieuNhap_PhieuNhapId_KhoId",
                        columns: x => new { x.PhieuNhapId, x.KhoId },
                        principalTable: "PhieuNhap",
                        principalColumns: new[] { "Id", "KhoId" });
                    table.ForeignKey(
                        name: "FK_PhieuTraHang_PhieuXuat_PhieuXuatId_KhoId",
                        columns: x => new { x.PhieuXuatId, x.KhoId },
                        principalTable: "PhieuXuat",
                        principalColumns: new[] { "Id", "KhoId" });
                });

            migrationBuilder.CreateTable(
                name: "ChiTietPhieuTra",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PhieuTraHangId = table.Column<int>(type: "int", nullable: false),
                    KhoId = table.Column<int>(type: "int", nullable: false),
                    SanPhamId = table.Column<int>(type: "int", nullable: false),
                    ViTriKhoId = table.Column<int>(type: "int", nullable: false),
                    ChiTietPhieuXuatId = table.Column<int>(type: "int", nullable: true),
                    ChiTietPhieuNhapId = table.Column<int>(type: "int", nullable: true),
                    SoLuong = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DonGia = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    ThanhTien = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false, computedColumnSql: "CONVERT(decimal(28,4), [SoLuong] * [DonGia])", stored: true),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiTietPhieuTra", x => x.Id);
                    table.UniqueConstraint("AK_ChiTietPhieuTra_Id_SanPhamId_ViTriKhoId", x => new { x.Id, x.SanPhamId, x.ViTriKhoId });
                    table.CheckConstraint("CK_ChiTietPhieuTra_DonGia", "[DonGia] >= 0");
                    table.CheckConstraint("CK_ChiTietPhieuTra_Nguon", "([ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietPhieuNhapId] IS NULL) OR ([ChiTietPhieuXuatId] IS NULL AND [ChiTietPhieuNhapId] IS NOT NULL)");
                    table.CheckConstraint("CK_ChiTietPhieuTra_SoLuong", "[SoLuong] > 0");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuTra_ChiTietPhieuNhap_ChiTietPhieuNhapId_SanPhamId",
                        columns: x => new { x.ChiTietPhieuNhapId, x.SanPhamId },
                        principalTable: "ChiTietPhieuNhap",
                        principalColumns: new[] { "Id", "SanPhamId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuTra_ChiTietPhieuXuat_ChiTietPhieuXuatId_SanPhamId",
                        columns: x => new { x.ChiTietPhieuXuatId, x.SanPhamId },
                        principalTable: "ChiTietPhieuXuat",
                        principalColumns: new[] { "Id", "SanPhamId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuTra_PhieuTraHang_PhieuTraHangId_KhoId",
                        columns: x => new { x.PhieuTraHangId, x.KhoId },
                        principalTable: "PhieuTraHang",
                        principalColumns: new[] { "Id", "KhoId" });
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuTra_SanPham_SanPhamId",
                        column: x => x.SanPhamId,
                        principalTable: "SanPham",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ChiTietPhieuTra_ViTriKho_ViTriKhoId_KhoId",
                        columns: x => new { x.ViTriKhoId, x.KhoId },
                        principalTable: "ViTriKho",
                        principalColumns: new[] { "Id", "KhoId" });
                });

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuTraId_LoaiBienDong",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuTraId", "LoaiBienDong" },
                unique: true,
                filter: "[ChiTietPhieuTraId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuKho_ChiTietPhieuTraId_SanPhamId_ViTriKhoId",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuTraId", "SanPhamId", "ViTriKhoId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho",
                sql: "([LoaiBienDong] IN (1, 4) AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NULL AND (([LoaiBienDong] = 1 AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 4 AND [SoLuongBienDong] < 0))) OR ([LoaiBienDong] IN (2, 5) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NULL AND (([LoaiBienDong] = 2 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 5 AND [SoLuongBienDong] > 0))) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NULL AND [SoLuongBienDong] <> 0) OR ([LoaiBienDong] IN (6, 7) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NOT NULL AND [ChiTietPhieuTraId] IS NULL AND (([LoaiBienDong] = 6 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 7 AND [SoLuongBienDong] > 0))) OR ([LoaiBienDong] IN (8, 9, 10, 11) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND [ChiTietPhieuTraId] IS NOT NULL AND (([LoaiBienDong] IN (8, 11) AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] IN (9, 10) AND [SoLuongBienDong] < 0)))");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuTra_ChiTietPhieuNhapId_SanPhamId",
                table: "ChiTietPhieuTra",
                columns: new[] { "ChiTietPhieuNhapId", "SanPhamId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuTra_ChiTietPhieuXuatId_SanPhamId",
                table: "ChiTietPhieuTra",
                columns: new[] { "ChiTietPhieuXuatId", "SanPhamId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuTra_PhieuTraHangId_ChiTietPhieuNhapId",
                table: "ChiTietPhieuTra",
                columns: new[] { "PhieuTraHangId", "ChiTietPhieuNhapId" },
                unique: true,
                filter: "[ChiTietPhieuNhapId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuTra_PhieuTraHangId_ChiTietPhieuXuatId",
                table: "ChiTietPhieuTra",
                columns: new[] { "PhieuTraHangId", "ChiTietPhieuXuatId" },
                unique: true,
                filter: "[ChiTietPhieuXuatId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuTra_PhieuTraHangId_KhoId",
                table: "ChiTietPhieuTra",
                columns: new[] { "PhieuTraHangId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuTra_SanPhamId",
                table: "ChiTietPhieuTra",
                column: "SanPhamId");

            migrationBuilder.CreateIndex(
                name: "IX_ChiTietPhieuTra_ViTriKhoId_KhoId",
                table: "ChiTietPhieuTra",
                columns: new[] { "ViTriKhoId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_KhoId_NgayTao",
                table: "PhieuTraHang",
                columns: new[] { "KhoId", "NgayTao" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_MaPhieuTra",
                table: "PhieuTraHang",
                column: "MaPhieuTra",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_NguoiHuyId",
                table: "PhieuTraHang",
                column: "NguoiHuyId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_NguoiTaoId",
                table: "PhieuTraHang",
                column: "NguoiTaoId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_NguoiXacNhanId",
                table: "PhieuTraHang",
                column: "NguoiXacNhanId");

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_PhieuNhapId_KhoId",
                table: "PhieuTraHang",
                columns: new[] { "PhieuNhapId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_PhieuXuatId_KhoId",
                table: "PhieuTraHang",
                columns: new[] { "PhieuXuatId", "KhoId" });

            migrationBuilder.CreateIndex(
                name: "IX_PhieuTraHang_TrangThai_NgayTao",
                table: "PhieuTraHang",
                columns: new[] { "TrangThai", "NgayTao" });

            migrationBuilder.AddForeignKey(
                name: "FK_LichSuKho_ChiTietPhieuTra_ChiTietPhieuTraId_SanPhamId_ViTriKhoId",
                table: "LichSuKho",
                columns: new[] { "ChiTietPhieuTraId", "SanPhamId", "ViTriKhoId" },
                principalTable: "ChiTietPhieuTra",
                principalColumns: new[] { "Id", "SanPhamId", "ViTriKhoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LichSuKho_ChiTietPhieuTra_ChiTietPhieuTraId_SanPhamId_ViTriKhoId",
                table: "LichSuKho");

            migrationBuilder.DropTable(
                name: "ChiTietPhieuTra");

            migrationBuilder.DropTable(
                name: "PhieuTraHang");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuTraId_LoaiBienDong",
                table: "LichSuKho");

            migrationBuilder.DropIndex(
                name: "IX_LichSuKho_ChiTietPhieuTraId_SanPhamId_ViTriKhoId",
                table: "LichSuKho");

            migrationBuilder.DropCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ChiTietPhieuXuat_Id_SanPhamId",
                table: "ChiTietPhieuXuat");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ChiTietPhieuNhap_Id_SanPhamId",
                table: "ChiTietPhieuNhap");

            migrationBuilder.DropColumn(
                name: "ChiTietPhieuTraId",
                table: "LichSuKho");

            migrationBuilder.AddCheckConstraint(
                name: "CK_LichSuKho_NguonChungTu",
                table: "LichSuKho",
                sql: "([LoaiBienDong] IN (1, 4) AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND (([LoaiBienDong] = 1 AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 4 AND [SoLuongBienDong] < 0))) OR ([LoaiBienDong] IN (2, 5) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND (([LoaiBienDong] = 2 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 5 AND [SoLuongBienDong] > 0))) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [ChiTietPhieuChuyenId] IS NULL AND [SoLuongBienDong] <> 0) OR ([LoaiBienDong] IN (6, 7) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NOT NULL AND (([LoaiBienDong] = 6 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 7 AND [SoLuongBienDong] > 0)))");
        }
    }
}
