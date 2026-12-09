BEGIN TRANSACTION;
ALTER TABLE [PhieuXuat] DROP CONSTRAINT [CK_PhieuXuat_TrangThai];

ALTER TABLE [PhieuXuat] DROP CONSTRAINT [CK_PhieuXuat_XacNhan];

ALTER TABLE [PhieuNhap] DROP CONSTRAINT [CK_PhieuNhap_TrangThai];

ALTER TABLE [PhieuNhap] DROP CONSTRAINT [CK_PhieuNhap_XacNhan];

DROP INDEX [IX_LichSuKho_ChiTietPhieuNhapId] ON [LichSuKho];

DROP INDEX [IX_LichSuKho_ChiTietPhieuXuatId] ON [LichSuKho];

ALTER TABLE [LichSuKho] DROP CONSTRAINT [CK_LichSuKho_NguonChungTu];

ALTER TABLE [PhieuXuat] ADD [LyDoHuy] nvarchar(500) NULL;

ALTER TABLE [PhieuXuat] ADD [NgayHuy] datetimeoffset(3) NULL;

ALTER TABLE [PhieuXuat] ADD [NguoiHuyId] nvarchar(128) NULL;

ALTER TABLE [PhieuNhap] ADD [LyDoHuy] nvarchar(500) NULL;

ALTER TABLE [PhieuNhap] ADD [NgayHuy] datetimeoffset(3) NULL;

ALTER TABLE [PhieuNhap] ADD [NguoiHuyId] nvarchar(128) NULL;

ALTER TABLE [LichSuKho] ADD [ChiTietPhieuChuyenId] int NULL;

CREATE TABLE [PhieuChuyenKho] (
    [Id] int NOT NULL IDENTITY,
    [MaPhieuChuyen] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
    [KhoDiId] int NOT NULL,
    [KhoDenId] int NOT NULL,
    [TrangThai] int NOT NULL,
    [NguoiTaoId] nvarchar(128) NOT NULL,
    [NguoiXacNhanId] nvarchar(128) NULL,
    [NgayXacNhan] datetimeoffset(3) NULL,
    [GhiChu] nvarchar(2000) NULL,
    [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_PhieuChuyenKho] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_PhieuChuyenKho_Id_KhoDiId_KhoDenId] UNIQUE ([Id], [KhoDiId], [KhoDenId]),
    CONSTRAINT [CK_PhieuChuyenKho_MaPhieuChuyen_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaPhieuChuyen]))) > 0),
    CONSTRAINT [CK_PhieuChuyenKho_TrangThai] CHECK ([TrangThai] IN (0, 1, 2)),
    CONSTRAINT [CK_PhieuChuyenKho_XacNhan] CHECK (([TrangThai] IN (1) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)),
    CONSTRAINT [FK_PhieuChuyenKho_AspNetUsers_NguoiTaoId] FOREIGN KEY ([NguoiTaoId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_PhieuChuyenKho_AspNetUsers_NguoiXacNhanId] FOREIGN KEY ([NguoiXacNhanId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_PhieuChuyenKho_Kho_KhoDenId] FOREIGN KEY ([KhoDenId]) REFERENCES [Kho] ([Id]),
    CONSTRAINT [FK_PhieuChuyenKho_Kho_KhoDiId] FOREIGN KEY ([KhoDiId]) REFERENCES [Kho] ([Id])
);

CREATE TABLE [ChiTietPhieuChuyen] (
    [Id] int NOT NULL IDENTITY,
    [PhieuChuyenKhoId] int NOT NULL,
    [KhoDiId] int NOT NULL,
    [KhoDenId] int NOT NULL,
    [SanPhamId] int NOT NULL,
    [ViTriDiId] int NOT NULL,
    [ViTriDenId] int NOT NULL,
    [SoLuong] decimal(18,3) NOT NULL,
    [DonGia] decimal(18,4) NOT NULL,
    [ThanhTien] AS CONVERT(decimal(28,4), [SoLuong] * [DonGia]) PERSISTED,
    [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
    [RowVersion] rowversion NOT NULL,
    CONSTRAINT [PK_ChiTietPhieuChuyen] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_ChiTietPhieuChuyen_Id_SanPhamId] UNIQUE ([Id], [SanPhamId]),
    CONSTRAINT [CK_ChiTietPhieuChuyen_DonGia] CHECK ([DonGia] >= 0),
    CONSTRAINT [CK_ChiTietPhieuChuyen_SoLuong] CHECK ([SoLuong] > 0),
    CONSTRAINT [CK_ChiTietPhieuChuyen_ViTri] CHECK ([ViTriDiId] <> [ViTriDenId]),
    CONSTRAINT [FK_ChiTietPhieuChuyen_PhieuChuyenKho_PhieuChuyenKhoId_KhoDiId_KhoDenId] FOREIGN KEY ([PhieuChuyenKhoId], [KhoDiId], [KhoDenId]) REFERENCES [PhieuChuyenKho] ([Id], [KhoDiId], [KhoDenId]),
    CONSTRAINT [FK_ChiTietPhieuChuyen_SanPham_SanPhamId] FOREIGN KEY ([SanPhamId]) REFERENCES [SanPham] ([Id]),
    CONSTRAINT [FK_ChiTietPhieuChuyen_ViTriKho_ViTriDenId_KhoDenId] FOREIGN KEY ([ViTriDenId], [KhoDenId]) REFERENCES [ViTriKho] ([Id], [KhoId]),
    CONSTRAINT [FK_ChiTietPhieuChuyen_ViTriKho_ViTriDiId_KhoDiId] FOREIGN KEY ([ViTriDiId], [KhoDiId]) REFERENCES [ViTriKho] ([Id], [KhoId])
);

CREATE INDEX [IX_PhieuXuat_NguoiHuyId] ON [PhieuXuat] ([NguoiHuyId]);

ALTER TABLE [PhieuXuat] ADD CONSTRAINT [CK_PhieuXuat_HuySauXacNhan] CHECK (([TrangThai] = 3 AND [NguoiHuyId] IS NOT NULL AND [NgayHuy] IS NOT NULL AND [NgayHuy] >= [NgayXacNhan] AND LEN(LTRIM(RTRIM([LyDoHuy]))) > 0) OR ([TrangThai] <> 3 AND [NguoiHuyId] IS NULL AND [NgayHuy] IS NULL AND [LyDoHuy] IS NULL));

ALTER TABLE [PhieuXuat] ADD CONSTRAINT [CK_PhieuXuat_TrangThai] CHECK ([TrangThai] IN (0, 1, 2, 3));

ALTER TABLE [PhieuXuat] ADD CONSTRAINT [CK_PhieuXuat_XacNhan] CHECK (([TrangThai] IN (1, 3) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL));

CREATE INDEX [IX_PhieuNhap_NguoiHuyId] ON [PhieuNhap] ([NguoiHuyId]);

ALTER TABLE [PhieuNhap] ADD CONSTRAINT [CK_PhieuNhap_HuySauXacNhan] CHECK (([TrangThai] = 3 AND [NguoiHuyId] IS NOT NULL AND [NgayHuy] IS NOT NULL AND [NgayHuy] >= [NgayXacNhan] AND LEN(LTRIM(RTRIM([LyDoHuy]))) > 0) OR ([TrangThai] <> 3 AND [NguoiHuyId] IS NULL AND [NgayHuy] IS NULL AND [LyDoHuy] IS NULL));

ALTER TABLE [PhieuNhap] ADD CONSTRAINT [CK_PhieuNhap_TrangThai] CHECK ([TrangThai] IN (0, 1, 2, 3));

ALTER TABLE [PhieuNhap] ADD CONSTRAINT [CK_PhieuNhap_XacNhan] CHECK (([TrangThai] IN (1, 3) AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL));

CREATE UNIQUE INDEX [IX_LichSuKho_ChiTietPhieuChuyenId_LoaiBienDong] ON [LichSuKho] ([ChiTietPhieuChuyenId], [LoaiBienDong]) WHERE [ChiTietPhieuChuyenId] IS NOT NULL;

CREATE INDEX [IX_LichSuKho_ChiTietPhieuChuyenId_SanPhamId] ON [LichSuKho] ([ChiTietPhieuChuyenId], [SanPhamId]);

CREATE UNIQUE INDEX [IX_LichSuKho_ChiTietPhieuNhapId_LoaiBienDong] ON [LichSuKho] ([ChiTietPhieuNhapId], [LoaiBienDong]) WHERE [ChiTietPhieuNhapId] IS NOT NULL;

CREATE UNIQUE INDEX [IX_LichSuKho_ChiTietPhieuXuatId_LoaiBienDong] ON [LichSuKho] ([ChiTietPhieuXuatId], [LoaiBienDong]) WHERE [ChiTietPhieuXuatId] IS NOT NULL;

ALTER TABLE [LichSuKho] ADD CONSTRAINT [CK_LichSuKho_NguonChungTu] CHECK (([LoaiBienDong] IN (1, 4) AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND (([LoaiBienDong] = 1 AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 4 AND [SoLuongBienDong] < 0))) OR ([LoaiBienDong] IN (2, 5) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NULL AND (([LoaiBienDong] = 2 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 5 AND [SoLuongBienDong] > 0))) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [ChiTietPhieuChuyenId] IS NULL AND [SoLuongBienDong] <> 0) OR ([LoaiBienDong] IN (6, 7) AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [ChiTietPhieuChuyenId] IS NOT NULL AND (([LoaiBienDong] = 6 AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 7 AND [SoLuongBienDong] > 0))));

CREATE INDEX [IX_ChiTietPhieuChuyen_PhieuChuyenKhoId_KhoDiId_KhoDenId] ON [ChiTietPhieuChuyen] ([PhieuChuyenKhoId], [KhoDiId], [KhoDenId]);

CREATE UNIQUE INDEX [IX_ChiTietPhieuChuyen_PhieuChuyenKhoId_SanPhamId_ViTriDiId_ViTriDenId] ON [ChiTietPhieuChuyen] ([PhieuChuyenKhoId], [SanPhamId], [ViTriDiId], [ViTriDenId]);

CREATE INDEX [IX_ChiTietPhieuChuyen_SanPhamId] ON [ChiTietPhieuChuyen] ([SanPhamId]);

CREATE INDEX [IX_ChiTietPhieuChuyen_ViTriDenId_KhoDenId] ON [ChiTietPhieuChuyen] ([ViTriDenId], [KhoDenId]);

CREATE INDEX [IX_ChiTietPhieuChuyen_ViTriDiId_KhoDiId] ON [ChiTietPhieuChuyen] ([ViTriDiId], [KhoDiId]);

CREATE INDEX [IX_PhieuChuyenKho_KhoDenId_NgayTao] ON [PhieuChuyenKho] ([KhoDenId], [NgayTao]);

CREATE INDEX [IX_PhieuChuyenKho_KhoDiId_NgayTao] ON [PhieuChuyenKho] ([KhoDiId], [NgayTao]);

CREATE UNIQUE INDEX [IX_PhieuChuyenKho_MaPhieuChuyen] ON [PhieuChuyenKho] ([MaPhieuChuyen]);

CREATE INDEX [IX_PhieuChuyenKho_NguoiTaoId] ON [PhieuChuyenKho] ([NguoiTaoId]);

CREATE INDEX [IX_PhieuChuyenKho_NguoiXacNhanId] ON [PhieuChuyenKho] ([NguoiXacNhanId]);

CREATE INDEX [IX_PhieuChuyenKho_TrangThai_NgayTao] ON [PhieuChuyenKho] ([TrangThai], [NgayTao]);

ALTER TABLE [LichSuKho] ADD CONSTRAINT [FK_LichSuKho_ChiTietPhieuChuyen_ChiTietPhieuChuyenId_SanPhamId] FOREIGN KEY ([ChiTietPhieuChuyenId], [SanPhamId]) REFERENCES [ChiTietPhieuChuyen] ([Id], [SanPhamId]);

ALTER TABLE [PhieuNhap] ADD CONSTRAINT [FK_PhieuNhap_AspNetUsers_NguoiHuyId] FOREIGN KEY ([NguoiHuyId]) REFERENCES [AspNetUsers] ([Id]);

ALTER TABLE [PhieuXuat] ADD CONSTRAINT [FK_PhieuXuat_AspNetUsers_NguoiHuyId] FOREIGN KEY ([NguoiHuyId]) REFERENCES [AspNetUsers] ([Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261209083204_DocumentCancelAndTransfer', N'10.0.15');

COMMIT;
GO

