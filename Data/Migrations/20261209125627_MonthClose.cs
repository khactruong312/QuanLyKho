using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKhoKCN.Data.Migrations
{
    /// <inheritdoc />
    public partial class MonthClose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ChotSoThang",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Thang = table.Column<DateOnly>(type: "date", nullable: false),
                    NguoiChotId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    SoLieu = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SoDong = table.Column<int>(type: "int", nullable: false),
                    GiaTriNhap = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false),
                    GiaTriXuat = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false),
                    GiaTriTonCuoi = table.Column<decimal>(type: "decimal(28,4)", precision: 28, scale: 4, nullable: false),
                    NgayTao = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChotSoThang", x => x.Id);
                    table.CheckConstraint("CK_ChotSoThang_SoDong", "[SoDong] >= 0");
                    table.CheckConstraint("CK_ChotSoThang_Thang", "DAY([Thang]) = 1");
                    table.ForeignKey(
                        name: "FK_ChotSoThang_AspNetUsers_NguoiChotId",
                        column: x => x.NguoiChotId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChotSoThang_NguoiChotId",
                table: "ChotSoThang",
                column: "NguoiChotId");

            migrationBuilder.CreateIndex(
                name: "IX_ChotSoThang_Thang",
                table: "ChotSoThang",
                column: "Thang",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChotSoThang");
        }
    }
}
