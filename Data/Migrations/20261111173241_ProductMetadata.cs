using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKhoKCN.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProductMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                table: "SanPham",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                collation: "Vietnamese_100_CI_AS");

            migrationBuilder.AddColumn<decimal>(
                name: "DiemDatHangLai",
                table: "SanPham",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HangSanXuat",
                table: "SanPham",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KhoMacDinhId",
                table: "SanPham",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MoTa",
                table: "SanPham",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModelNhaSanXuat",
                table: "SanPham",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuyCach",
                table: "SanPham",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenTepAnh",
                table: "SanPham",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TheoDoiHanSuDung",
                table: "SanPham",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TheoDoiLo",
                table: "SanPham",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TheoDoiSerial",
                table: "SanPham",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TonKhoToiDa",
                table: "SanPham",
                type: "decimal(18,3)",
                precision: 18,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ViTriMacDinhId",
                table: "SanPham",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_Barcode",
                table: "SanPham",
                column: "Barcode",
                unique: true,
                filter: "[Barcode] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_KhoMacDinhId",
                table: "SanPham",
                column: "KhoMacDinhId");

            migrationBuilder.CreateIndex(
                name: "IX_SanPham_ViTriMacDinhId",
                table: "SanPham",
                column: "ViTriMacDinhId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SanPham_DiemDatHangLai",
                table: "SanPham",
                sql: "[DiemDatHangLai] IS NULL OR [DiemDatHangLai] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SanPham_DiemDatHangLai_ToiDa",
                table: "SanPham",
                sql: "[TonKhoToiDa] IS NULL OR [DiemDatHangLai] IS NULL OR [DiemDatHangLai] <= [TonKhoToiDa]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SanPham_TonKhoToiDa",
                table: "SanPham",
                sql: "[TonKhoToiDa] IS NULL OR [TonKhoToiDa] >= [TonKhoToiThieu]");

            migrationBuilder.AddForeignKey(
                name: "FK_SanPham_Kho_KhoMacDinhId",
                table: "SanPham",
                column: "KhoMacDinhId",
                principalTable: "Kho",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_SanPham_ViTriKho_ViTriMacDinhId",
                table: "SanPham",
                column: "ViTriMacDinhId",
                principalTable: "ViTriKho",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SanPham_Kho_KhoMacDinhId",
                table: "SanPham");

            migrationBuilder.DropForeignKey(
                name: "FK_SanPham_ViTriKho_ViTriMacDinhId",
                table: "SanPham");

            migrationBuilder.DropIndex(
                name: "IX_SanPham_Barcode",
                table: "SanPham");

            migrationBuilder.DropIndex(
                name: "IX_SanPham_KhoMacDinhId",
                table: "SanPham");

            migrationBuilder.DropIndex(
                name: "IX_SanPham_ViTriMacDinhId",
                table: "SanPham");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SanPham_DiemDatHangLai",
                table: "SanPham");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SanPham_DiemDatHangLai_ToiDa",
                table: "SanPham");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SanPham_TonKhoToiDa",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "Barcode",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "DiemDatHangLai",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "HangSanXuat",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "KhoMacDinhId",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "MoTa",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "ModelNhaSanXuat",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "QuyCach",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "TenTepAnh",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "TheoDoiHanSuDung",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "TheoDoiLo",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "TheoDoiSerial",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "TonKhoToiDa",
                table: "SanPham");

            migrationBuilder.DropColumn(
                name: "ViTriMacDinhId",
                table: "SanPham");
        }
    }
}
