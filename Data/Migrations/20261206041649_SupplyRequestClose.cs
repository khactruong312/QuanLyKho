using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyKhoKCN.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupplyRequestClose : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_YeuCauCapPhat_Duyet",
                table: "YeuCauCapPhat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_YeuCauCapPhat_TrangThai",
                table: "YeuCauCapPhat");

            migrationBuilder.AddColumn<string>(
                name: "LyDoDong",
                table: "YeuCauCapPhat",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NgayDong",
                table: "YeuCauCapPhat",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NguoiDongId",
                table: "YeuCauCapPhat",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauCapPhat_NguoiDongId",
                table: "YeuCauCapPhat",
                column: "NguoiDongId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_YeuCauCapPhat_Dong",
                table: "YeuCauCapPhat",
                sql: "([TrangThai] = 6 AND [NguoiDongId] IS NOT NULL AND [NgayDong] IS NOT NULL AND [NgayDong] >= [NgayDuyet] AND [LyDoDong] IS NOT NULL AND LEN(LTRIM(RTRIM([LyDoDong]))) > 0) OR ([TrangThai] <> 6 AND [NguoiDongId] IS NULL AND [NgayDong] IS NULL AND [LyDoDong] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_YeuCauCapPhat_Duyet",
                table: "YeuCauCapPhat",
                sql: "([TrangThai] IN (0, 5) AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL) OR ([TrangThai] IN (1, 2, 3, 4, 6) AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayTao])");

            migrationBuilder.AddCheckConstraint(
                name: "CK_YeuCauCapPhat_TrangThai",
                table: "YeuCauCapPhat",
                sql: "[TrangThai] IN (0, 1, 2, 3, 4, 5, 6)");

            migrationBuilder.AddForeignKey(
                name: "FK_YeuCauCapPhat_AspNetUsers_NguoiDongId",
                table: "YeuCauCapPhat",
                column: "NguoiDongId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_YeuCauCapPhat_AspNetUsers_NguoiDongId",
                table: "YeuCauCapPhat");

            migrationBuilder.DropIndex(
                name: "IX_YeuCauCapPhat_NguoiDongId",
                table: "YeuCauCapPhat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_YeuCauCapPhat_Dong",
                table: "YeuCauCapPhat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_YeuCauCapPhat_Duyet",
                table: "YeuCauCapPhat");

            migrationBuilder.DropCheckConstraint(
                name: "CK_YeuCauCapPhat_TrangThai",
                table: "YeuCauCapPhat");

            migrationBuilder.DropColumn(
                name: "LyDoDong",
                table: "YeuCauCapPhat");

            migrationBuilder.DropColumn(
                name: "NgayDong",
                table: "YeuCauCapPhat");

            migrationBuilder.DropColumn(
                name: "NguoiDongId",
                table: "YeuCauCapPhat");

            migrationBuilder.AddCheckConstraint(
                name: "CK_YeuCauCapPhat_Duyet",
                table: "YeuCauCapPhat",
                sql: "([TrangThai] IN (0, 5) AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL) OR ([TrangThai] IN (1, 2, 3, 4) AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayTao])");

            migrationBuilder.AddCheckConstraint(
                name: "CK_YeuCauCapPhat_TrangThai",
                table: "YeuCauCapPhat",
                sql: "[TrangThai] IN (0, 1, 2, 3, 4, 5)");
        }
    }
}
