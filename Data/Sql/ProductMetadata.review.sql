BEGIN TRANSACTION;
ALTER TABLE [SanPham] ADD [Barcode] nvarchar(100) COLLATE Vietnamese_100_CI_AS NULL;

ALTER TABLE [SanPham] ADD [DiemDatHangLai] decimal(18,3) NULL;

ALTER TABLE [SanPham] ADD [HangSanXuat] nvarchar(200) NULL;

ALTER TABLE [SanPham] ADD [KhoMacDinhId] int NULL;

ALTER TABLE [SanPham] ADD [MoTa] nvarchar(4000) NULL;

ALTER TABLE [SanPham] ADD [ModelNhaSanXuat] nvarchar(100) NULL;

ALTER TABLE [SanPham] ADD [QuyCach] nvarchar(2000) NULL;

ALTER TABLE [SanPham] ADD [TenTepAnh] nvarchar(80) NULL;

ALTER TABLE [SanPham] ADD [TheoDoiHanSuDung] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [SanPham] ADD [TheoDoiLo] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [SanPham] ADD [TheoDoiSerial] bit NOT NULL DEFAULT CAST(0 AS bit);

ALTER TABLE [SanPham] ADD [TonKhoToiDa] decimal(18,3) NULL;

ALTER TABLE [SanPham] ADD [ViTriMacDinhId] int NULL;

CREATE UNIQUE INDEX [IX_SanPham_Barcode] ON [SanPham] ([Barcode]) WHERE [Barcode] IS NOT NULL;

CREATE INDEX [IX_SanPham_KhoMacDinhId] ON [SanPham] ([KhoMacDinhId]);

CREATE INDEX [IX_SanPham_ViTriMacDinhId] ON [SanPham] ([ViTriMacDinhId]);

ALTER TABLE [SanPham] ADD CONSTRAINT [CK_SanPham_DiemDatHangLai] CHECK ([DiemDatHangLai] IS NULL OR [DiemDatHangLai] >= 0);

ALTER TABLE [SanPham] ADD CONSTRAINT [CK_SanPham_DiemDatHangLai_ToiDa] CHECK ([TonKhoToiDa] IS NULL OR [DiemDatHangLai] IS NULL OR [DiemDatHangLai] <= [TonKhoToiDa]);

ALTER TABLE [SanPham] ADD CONSTRAINT [CK_SanPham_TonKhoToiDa] CHECK ([TonKhoToiDa] IS NULL OR [TonKhoToiDa] >= [TonKhoToiThieu]);

ALTER TABLE [SanPham] ADD CONSTRAINT [FK_SanPham_Kho_KhoMacDinhId] FOREIGN KEY ([KhoMacDinhId]) REFERENCES [Kho] ([Id]);

ALTER TABLE [SanPham] ADD CONSTRAINT [FK_SanPham_ViTriKho_ViTriMacDinhId] FOREIGN KEY ([ViTriMacDinhId]) REFERENCES [ViTriKho] ([Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261111173241_ProductMetadata', N'10.0.15');

COMMIT;
GO

