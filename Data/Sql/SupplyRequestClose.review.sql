BEGIN TRANSACTION;
ALTER TABLE [YeuCauCapPhat] DROP CONSTRAINT [CK_YeuCauCapPhat_Duyet];

ALTER TABLE [YeuCauCapPhat] DROP CONSTRAINT [CK_YeuCauCapPhat_TrangThai];

ALTER TABLE [YeuCauCapPhat] ADD [LyDoDong] nvarchar(1000) NULL;

ALTER TABLE [YeuCauCapPhat] ADD [NgayDong] datetimeoffset(3) NULL;

ALTER TABLE [YeuCauCapPhat] ADD [NguoiDongId] nvarchar(128) NULL;

CREATE INDEX [IX_YeuCauCapPhat_NguoiDongId] ON [YeuCauCapPhat] ([NguoiDongId]);

ALTER TABLE [YeuCauCapPhat] ADD CONSTRAINT [CK_YeuCauCapPhat_Dong] CHECK (([TrangThai] = 6 AND [NguoiDongId] IS NOT NULL AND [NgayDong] IS NOT NULL AND [NgayDong] >= [NgayDuyet] AND [LyDoDong] IS NOT NULL AND LEN(LTRIM(RTRIM([LyDoDong]))) > 0) OR ([TrangThai] <> 6 AND [NguoiDongId] IS NULL AND [NgayDong] IS NULL AND [LyDoDong] IS NULL));

ALTER TABLE [YeuCauCapPhat] ADD CONSTRAINT [CK_YeuCauCapPhat_Duyet] CHECK (([TrangThai] IN (0, 5) AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL) OR ([TrangThai] IN (1, 2, 3, 4, 6) AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayTao]));

ALTER TABLE [YeuCauCapPhat] ADD CONSTRAINT [CK_YeuCauCapPhat_TrangThai] CHECK ([TrangThai] IN (0, 1, 2, 3, 4, 5, 6));

ALTER TABLE [YeuCauCapPhat] ADD CONSTRAINT [FK_YeuCauCapPhat_AspNetUsers_NguoiDongId] FOREIGN KEY ([NguoiDongId]) REFERENCES [AspNetUsers] ([Id]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261206041649_SupplyRequestClose', N'10.0.15');

COMMIT;
GO

