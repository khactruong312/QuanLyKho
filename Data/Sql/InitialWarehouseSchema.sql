IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(128) NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [BoPhan] (
        [Id] int NOT NULL IDENTITY,
        [MaBoPhan] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [TenBoPhan] nvarchar(200) NOT NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_BoPhan] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BoPhan_MaBoPhan_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaBoPhan]))) > 0),
        CONSTRAINT [CK_BoPhan_TenBoPhan_NotBlank] CHECK (LEN(LTRIM(RTRIM([TenBoPhan]))) > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [DanhMuc] (
        [Id] int NOT NULL IDENTITY,
        [MaDanhMuc] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [TenDanhMuc] nvarchar(200) NOT NULL,
        [MoTa] nvarchar(1000) NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_DanhMuc] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DanhMuc_MaDanhMuc_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaDanhMuc]))) > 0),
        CONSTRAINT [CK_DanhMuc_TenDanhMuc_NotBlank] CHECK (LEN(LTRIM(RTRIM([TenDanhMuc]))) > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [DonViTinh] (
        [Id] int NOT NULL IDENTITY,
        [MaDonViTinh] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [TenDonViTinh] nvarchar(200) NOT NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_DonViTinh] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_DonViTinh_MaDonViTinh_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaDonViTinh]))) > 0),
        CONSTRAINT [CK_DonViTinh_TenDonViTinh_NotBlank] CHECK (LEN(LTRIM(RTRIM([TenDonViTinh]))) > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [Kho] (
        [Id] int NOT NULL IDENTITY,
        [MaKho] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [TenKho] nvarchar(200) NOT NULL,
        [DiaChi] nvarchar(500) NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Kho] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Kho_MaKho_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaKho]))) > 0),
        CONSTRAINT [CK_Kho_TenKho_NotBlank] CHECK (LEN(LTRIM(RTRIM([TenKho]))) > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [NhaCungCap] (
        [Id] int NOT NULL IDENTITY,
        [MaNhaCungCap] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [TenNhaCungCap] nvarchar(200) NOT NULL,
        [DiaChi] nvarchar(500) NULL,
        [SoDienThoai] nvarchar(30) NULL,
        [Email] nvarchar(254) NULL,
        [NguoiLienHe] nvarchar(200) NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_NhaCungCap] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_NhaCungCap_MaNhaCungCap_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaNhaCungCap]))) > 0),
        CONSTRAINT [CK_NhaCungCap_TenNhaCungCap_NotBlank] CHECK (LEN(LTRIM(RTRIM([TenNhaCungCap]))) > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(128) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(128) NOT NULL,
        [HoTen] nvarchar(200) NOT NULL,
        [BoPhanId] int NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUsers_BoPhan_BoPhanId] FOREIGN KEY ([BoPhanId]) REFERENCES [BoPhan] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [ViTriKho] (
        [Id] int NOT NULL IDENTITY,
        [KhoId] int NOT NULL,
        [MaViTri] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [TenViTri] nvarchar(200) NOT NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ViTriKho] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_ViTriKho_Id_KhoId] UNIQUE ([Id], [KhoId]),
        CONSTRAINT [CK_ViTriKho_MaViTri_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaViTri]))) > 0),
        CONSTRAINT [CK_ViTriKho_TenViTri_NotBlank] CHECK (LEN(LTRIM(RTRIM([TenViTri]))) > 0),
        CONSTRAINT [FK_ViTriKho_Kho_KhoId] FOREIGN KEY ([KhoId]) REFERENCES [Kho] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [SanPham] (
        [Id] int NOT NULL IDENTITY,
        [MaSanPham] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [TenSanPham] nvarchar(200) NOT NULL,
        [MaQuet] uniqueidentifier NOT NULL DEFAULT (NEWSEQUENTIALID()),
        [DanhMucId] int NOT NULL,
        [DonViTinhId] int NOT NULL,
        [NhaCungCapId] int NULL,
        [GiaNhap] decimal(18,4) NOT NULL,
        [TonKhoToiThieu] decimal(18,3) NOT NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SanPham] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SanPham_GiaNhap] CHECK ([GiaNhap] >= 0),
        CONSTRAINT [CK_SanPham_MaSanPham_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaSanPham]))) > 0),
        CONSTRAINT [CK_SanPham_TenSanPham_NotBlank] CHECK (LEN(LTRIM(RTRIM([TenSanPham]))) > 0),
        CONSTRAINT [CK_SanPham_TonKhoToiThieu] CHECK ([TonKhoToiThieu] >= 0),
        CONSTRAINT [FK_SanPham_DanhMuc_DanhMucId] FOREIGN KEY ([DanhMucId]) REFERENCES [DanhMuc] ([Id]),
        CONSTRAINT [FK_SanPham_DonViTinh_DonViTinhId] FOREIGN KEY ([DonViTinhId]) REFERENCES [DonViTinh] ([Id]),
        CONSTRAINT [FK_SanPham_NhaCungCap_NhaCungCapId] FOREIGN KEY ([NhaCungCapId]) REFERENCES [NhaCungCap] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(128) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(128) NOT NULL,
        [ProviderKey] nvarchar(128) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(128) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(128) NOT NULL,
        [RoleId] nvarchar(128) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(128) NOT NULL,
        [LoginProvider] nvarchar(128) NOT NULL,
        [Name] nvarchar(128) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [KiemKe] (
        [Id] int NOT NULL IDENTITY,
        [MaKiemKe] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [KhoId] int NOT NULL,
        [NguoiTaoId] nvarchar(128) NOT NULL,
        [LyDo] nvarchar(2000) NOT NULL,
        [TrangThai] int NOT NULL,
        [NgayChotSoLieu] datetimeoffset(3) NULL,
        [NguoiDuyetId] nvarchar(128) NULL,
        [NgayDuyet] datetimeoffset(3) NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_KiemKe] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_KiemKe_Id_KhoId] UNIQUE ([Id], [KhoId]),
        CONSTRAINT [CK_KiemKe_ChotSoLieu] CHECK ([TrangThai] NOT IN (1, 2, 3) OR ([NgayChotSoLieu] IS NOT NULL AND [NgayChotSoLieu] >= [NgayTao])),
        CONSTRAINT [CK_KiemKe_Duyet] CHECK (([TrangThai] = 3 AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayChotSoLieu]) OR ([TrangThai] <> 3 AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL)),
        CONSTRAINT [CK_KiemKe_LyDo] CHECK (LEN(LTRIM(RTRIM([LyDo]))) > 0),
        CONSTRAINT [CK_KiemKe_MaKiemKe_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaKiemKe]))) > 0),
        CONSTRAINT [CK_KiemKe_TrangThai] CHECK ([TrangThai] IN (0, 1, 2, 3, 4)),
        CONSTRAINT [FK_KiemKe_AspNetUsers_NguoiDuyetId] FOREIGN KEY ([NguoiDuyetId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_KiemKe_AspNetUsers_NguoiTaoId] FOREIGN KEY ([NguoiTaoId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_KiemKe_Kho_KhoId] FOREIGN KEY ([KhoId]) REFERENCES [Kho] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [NhatKyHoatDong] (
        [Id] bigint NOT NULL IDENTITY,
        [NguoiThucHienId] nvarchar(128) NULL,
        [ThoiGian] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LoaiThaoTac] nvarchar(100) NOT NULL,
        [LoaiDoiTuong] nvarchar(100) NOT NULL,
        [KhoaDoiTuong] nvarchar(128) NULL,
        [DuLieuThayDoi] nvarchar(4000) NULL,
        [ThanhCong] bit NOT NULL,
        [ThongDiep] nvarchar(2000) NULL,
        [DiaChiIp] nvarchar(45) NULL,
        CONSTRAINT [PK_NhatKyHoatDong] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_NhatKyHoatDong_Json] CHECK ([DuLieuThayDoi] IS NULL OR ISJSON([DuLieuThayDoi]) = 1),
        CONSTRAINT [CK_NhatKyHoatDong_LoaiDoiTuong] CHECK (LEN(LTRIM(RTRIM([LoaiDoiTuong]))) > 0),
        CONSTRAINT [CK_NhatKyHoatDong_LoaiThaoTac] CHECK (LEN(LTRIM(RTRIM([LoaiThaoTac]))) > 0),
        CONSTRAINT [FK_NhatKyHoatDong_AspNetUsers_NguoiThucHienId] FOREIGN KEY ([NguoiThucHienId]) REFERENCES [AspNetUsers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [PhieuNhap] (
        [Id] int NOT NULL IDENTITY,
        [MaPhieuNhap] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [KhoId] int NOT NULL,
        [NhaCungCapId] int NOT NULL,
        [TrangThai] int NOT NULL,
        [NguoiTaoId] nvarchar(128) NOT NULL,
        [NguoiXacNhanId] nvarchar(128) NULL,
        [NgayXacNhan] datetimeoffset(3) NULL,
        [GhiChu] nvarchar(2000) NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PhieuNhap] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_PhieuNhap_Id_KhoId] UNIQUE ([Id], [KhoId]),
        CONSTRAINT [CK_PhieuNhap_MaPhieuNhap_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaPhieuNhap]))) > 0),
        CONSTRAINT [CK_PhieuNhap_TrangThai] CHECK ([TrangThai] IN (0, 1, 2)),
        CONSTRAINT [CK_PhieuNhap_XacNhan] CHECK (([TrangThai] = 1 AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)),
        CONSTRAINT [FK_PhieuNhap_AspNetUsers_NguoiTaoId] FOREIGN KEY ([NguoiTaoId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_PhieuNhap_AspNetUsers_NguoiXacNhanId] FOREIGN KEY ([NguoiXacNhanId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_PhieuNhap_Kho_KhoId] FOREIGN KEY ([KhoId]) REFERENCES [Kho] ([Id]),
        CONSTRAINT [FK_PhieuNhap_NhaCungCap_NhaCungCapId] FOREIGN KEY ([NhaCungCapId]) REFERENCES [NhaCungCap] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [YeuCauCapPhat] (
        [Id] int NOT NULL IDENTITY,
        [MaYeuCau] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [KhoId] int NOT NULL,
        [BoPhanId] int NOT NULL,
        [NguoiYeuCauId] nvarchar(128) NOT NULL,
        [LyDoSuDung] nvarchar(2000) NOT NULL,
        [TrangThai] int NOT NULL,
        [NguoiDuyetId] nvarchar(128) NULL,
        [NgayDuyet] datetimeoffset(3) NULL,
        [LyDoTuChoi] nvarchar(1000) NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_YeuCauCapPhat] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_YeuCauCapPhat_Id_KhoId_BoPhanId] UNIQUE ([Id], [KhoId], [BoPhanId]),
        CONSTRAINT [CK_YeuCauCapPhat_Duyet] CHECK (([TrangThai] IN (0, 5) AND [NguoiDuyetId] IS NULL AND [NgayDuyet] IS NULL) OR ([TrangThai] IN (1, 2, 3, 4) AND [NguoiDuyetId] IS NOT NULL AND [NgayDuyet] IS NOT NULL AND [NgayDuyet] >= [NgayTao])),
        CONSTRAINT [CK_YeuCauCapPhat_LyDo] CHECK (LEN(LTRIM(RTRIM([LyDoSuDung]))) > 0),
        CONSTRAINT [CK_YeuCauCapPhat_MaYeuCau_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaYeuCau]))) > 0),
        CONSTRAINT [CK_YeuCauCapPhat_TrangThai] CHECK ([TrangThai] IN (0, 1, 2, 3, 4, 5)),
        CONSTRAINT [CK_YeuCauCapPhat_TuChoi] CHECK ([TrangThai] <> 2 OR ([LyDoTuChoi] IS NOT NULL AND LEN(LTRIM(RTRIM([LyDoTuChoi]))) > 0)),
        CONSTRAINT [FK_YeuCauCapPhat_AspNetUsers_NguoiDuyetId] FOREIGN KEY ([NguoiDuyetId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_YeuCauCapPhat_AspNetUsers_NguoiYeuCauId] FOREIGN KEY ([NguoiYeuCauId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_YeuCauCapPhat_BoPhan_BoPhanId] FOREIGN KEY ([BoPhanId]) REFERENCES [BoPhan] ([Id]),
        CONSTRAINT [FK_YeuCauCapPhat_Kho_KhoId] FOREIGN KEY ([KhoId]) REFERENCES [Kho] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [TonKho] (
        [Id] int NOT NULL IDENTITY,
        [SanPhamId] int NOT NULL,
        [ViTriKhoId] int NOT NULL,
        [SoLuong] decimal(18,3) NOT NULL,
        [DonGiaBinhQuan] decimal(18,4) NOT NULL,
        [GiaTriTon] AS CONVERT(decimal(28,4), [SoLuong] * [DonGiaBinhQuan]) PERSISTED,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TonKho] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_TonKho_DonGiaBinhQuan] CHECK ([DonGiaBinhQuan] >= 0),
        CONSTRAINT [CK_TonKho_SoLuong] CHECK ([SoLuong] >= 0),
        CONSTRAINT [FK_TonKho_SanPham_SanPhamId] FOREIGN KEY ([SanPhamId]) REFERENCES [SanPham] ([Id]),
        CONSTRAINT [FK_TonKho_ViTriKho_ViTriKhoId] FOREIGN KEY ([ViTriKhoId]) REFERENCES [ViTriKho] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [ChiTietKiemKe] (
        [Id] int NOT NULL IDENTITY,
        [KiemKeId] int NOT NULL,
        [KhoId] int NOT NULL,
        [SanPhamId] int NOT NULL,
        [ViTriKhoId] int NOT NULL,
        [SoLuongSoSach] decimal(18,3) NOT NULL,
        [SoLuongThucTe] decimal(18,3) NULL,
        [DonGiaSoSach] decimal(18,4) NOT NULL,
        [ChenhLech] AS CONVERT(decimal(18,3), [SoLuongThucTe] - [SoLuongSoSach]) PERSISTED,
        [PhienBanTonKho] binary(8) NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ChiTietKiemKe] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_ChiTietKiemKe_Id_SanPhamId_ViTriKhoId] UNIQUE ([Id], [SanPhamId], [ViTriKhoId]),
        CONSTRAINT [CK_ChiTietKiemKe_DonGia] CHECK ([DonGiaSoSach] >= 0),
        CONSTRAINT [CK_ChiTietKiemKe_SoLuong] CHECK ([SoLuongSoSach] >= 0 AND ([SoLuongThucTe] IS NULL OR [SoLuongThucTe] >= 0)),
        CONSTRAINT [FK_ChiTietKiemKe_KiemKe_KiemKeId_KhoId] FOREIGN KEY ([KiemKeId], [KhoId]) REFERENCES [KiemKe] ([Id], [KhoId]),
        CONSTRAINT [FK_ChiTietKiemKe_SanPham_SanPhamId] FOREIGN KEY ([SanPhamId]) REFERENCES [SanPham] ([Id]),
        CONSTRAINT [FK_ChiTietKiemKe_ViTriKho_ViTriKhoId_KhoId] FOREIGN KEY ([ViTriKhoId], [KhoId]) REFERENCES [ViTriKho] ([Id], [KhoId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [ChiTietPhieuNhap] (
        [Id] int NOT NULL IDENTITY,
        [PhieuNhapId] int NOT NULL,
        [KhoId] int NOT NULL,
        [SanPhamId] int NOT NULL,
        [ViTriKhoId] int NOT NULL,
        [SoLuong] decimal(18,3) NOT NULL,
        [DonGia] decimal(18,4) NOT NULL,
        [ThanhTien] AS CONVERT(decimal(28,4), [SoLuong] * [DonGia]) PERSISTED,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ChiTietPhieuNhap] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_ChiTietPhieuNhap_Id_SanPhamId_ViTriKhoId] UNIQUE ([Id], [SanPhamId], [ViTriKhoId]),
        CONSTRAINT [CK_ChiTietPhieuNhap_DonGia] CHECK ([DonGia] >= 0),
        CONSTRAINT [CK_ChiTietPhieuNhap_SoLuong] CHECK ([SoLuong] > 0),
        CONSTRAINT [FK_ChiTietPhieuNhap_PhieuNhap_PhieuNhapId_KhoId] FOREIGN KEY ([PhieuNhapId], [KhoId]) REFERENCES [PhieuNhap] ([Id], [KhoId]),
        CONSTRAINT [FK_ChiTietPhieuNhap_SanPham_SanPhamId] FOREIGN KEY ([SanPhamId]) REFERENCES [SanPham] ([Id]),
        CONSTRAINT [FK_ChiTietPhieuNhap_ViTriKho_ViTriKhoId_KhoId] FOREIGN KEY ([ViTriKhoId], [KhoId]) REFERENCES [ViTriKho] ([Id], [KhoId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [ChiTietYeuCau] (
        [Id] int NOT NULL IDENTITY,
        [YeuCauCapPhatId] int NOT NULL,
        [SanPhamId] int NOT NULL,
        [SoLuongDeNghi] decimal(18,3) NOT NULL,
        [SoLuongDuyet] decimal(18,3) NOT NULL,
        [SoLuongDaCap] decimal(18,3) NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ChiTietYeuCau] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_ChiTietYeuCau_Id_SanPhamId] UNIQUE ([Id], [SanPhamId]),
        CONSTRAINT [CK_ChiTietYeuCau_SoLuong] CHECK ([SoLuongDeNghi] > 0 AND [SoLuongDuyet] >= 0 AND [SoLuongDuyet] <= [SoLuongDeNghi] AND [SoLuongDaCap] >= 0 AND [SoLuongDaCap] <= [SoLuongDuyet]),
        CONSTRAINT [FK_ChiTietYeuCau_SanPham_SanPhamId] FOREIGN KEY ([SanPhamId]) REFERENCES [SanPham] ([Id]),
        CONSTRAINT [FK_ChiTietYeuCau_YeuCauCapPhat_YeuCauCapPhatId] FOREIGN KEY ([YeuCauCapPhatId]) REFERENCES [YeuCauCapPhat] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [PhieuXuat] (
        [Id] int NOT NULL IDENTITY,
        [MaPhieuXuat] nvarchar(50) COLLATE Vietnamese_100_CI_AS NOT NULL,
        [KhoId] int NOT NULL,
        [BoPhanId] int NOT NULL,
        [YeuCauCapPhatId] int NULL,
        [TrangThai] int NOT NULL,
        [NguoiTaoId] nvarchar(128) NOT NULL,
        [NguoiXacNhanId] nvarchar(128) NULL,
        [NgayXacNhan] datetimeoffset(3) NULL,
        [GhiChu] nvarchar(2000) NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PhieuXuat] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_PhieuXuat_Id_KhoId] UNIQUE ([Id], [KhoId]),
        CONSTRAINT [CK_PhieuXuat_MaPhieuXuat_NotBlank] CHECK (LEN(LTRIM(RTRIM([MaPhieuXuat]))) > 0),
        CONSTRAINT [CK_PhieuXuat_TrangThai] CHECK ([TrangThai] IN (0, 1, 2)),
        CONSTRAINT [CK_PhieuXuat_XacNhan] CHECK (([TrangThai] = 1 AND [NguoiXacNhanId] IS NOT NULL AND [NgayXacNhan] IS NOT NULL AND [NgayXacNhan] >= [NgayTao]) OR ([TrangThai] IN (0, 2) AND [NguoiXacNhanId] IS NULL AND [NgayXacNhan] IS NULL)),
        CONSTRAINT [FK_PhieuXuat_AspNetUsers_NguoiTaoId] FOREIGN KEY ([NguoiTaoId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_PhieuXuat_AspNetUsers_NguoiXacNhanId] FOREIGN KEY ([NguoiXacNhanId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_PhieuXuat_BoPhan_BoPhanId] FOREIGN KEY ([BoPhanId]) REFERENCES [BoPhan] ([Id]),
        CONSTRAINT [FK_PhieuXuat_Kho_KhoId] FOREIGN KEY ([KhoId]) REFERENCES [Kho] ([Id]),
        CONSTRAINT [FK_PhieuXuat_YeuCauCapPhat_YeuCauCapPhatId_KhoId_BoPhanId] FOREIGN KEY ([YeuCauCapPhatId], [KhoId], [BoPhanId]) REFERENCES [YeuCauCapPhat] ([Id], [KhoId], [BoPhanId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [ChiTietPhieuXuat] (
        [Id] int NOT NULL IDENTITY,
        [PhieuXuatId] int NOT NULL,
        [KhoId] int NOT NULL,
        [SanPhamId] int NOT NULL,
        [ViTriKhoId] int NOT NULL,
        [ChiTietYeuCauId] int NULL,
        [SoLuong] decimal(18,3) NOT NULL,
        [DonGia] decimal(18,4) NOT NULL,
        [ThanhTien] AS CONVERT(decimal(28,4), [SoLuong] * [DonGia]) PERSISTED,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ChiTietPhieuXuat] PRIMARY KEY ([Id]),
        CONSTRAINT [AK_ChiTietPhieuXuat_Id_SanPhamId_ViTriKhoId] UNIQUE ([Id], [SanPhamId], [ViTriKhoId]),
        CONSTRAINT [CK_ChiTietPhieuXuat_DonGia] CHECK ([DonGia] >= 0),
        CONSTRAINT [CK_ChiTietPhieuXuat_SoLuong] CHECK ([SoLuong] > 0),
        CONSTRAINT [FK_ChiTietPhieuXuat_ChiTietYeuCau_ChiTietYeuCauId_SanPhamId] FOREIGN KEY ([ChiTietYeuCauId], [SanPhamId]) REFERENCES [ChiTietYeuCau] ([Id], [SanPhamId]),
        CONSTRAINT [FK_ChiTietPhieuXuat_PhieuXuat_PhieuXuatId_KhoId] FOREIGN KEY ([PhieuXuatId], [KhoId]) REFERENCES [PhieuXuat] ([Id], [KhoId]),
        CONSTRAINT [FK_ChiTietPhieuXuat_SanPham_SanPhamId] FOREIGN KEY ([SanPhamId]) REFERENCES [SanPham] ([Id]),
        CONSTRAINT [FK_ChiTietPhieuXuat_ViTriKho_ViTriKhoId_KhoId] FOREIGN KEY ([ViTriKhoId], [KhoId]) REFERENCES [ViTriKho] ([Id], [KhoId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE TABLE [LichSuKho] (
        [Id] bigint NOT NULL IDENTITY,
        [SanPhamId] int NOT NULL,
        [ViTriKhoId] int NOT NULL,
        [LoaiBienDong] int NOT NULL,
        [ChiTietPhieuNhapId] int NULL,
        [ChiTietPhieuXuatId] int NULL,
        [ChiTietKiemKeId] int NULL,
        [SoLuongTruoc] decimal(18,3) NOT NULL,
        [SoLuongBienDong] decimal(18,3) NOT NULL,
        [SoLuongSau] decimal(18,3) NOT NULL,
        [GiaTriTonTruoc] decimal(28,4) NOT NULL,
        [GiaTriTonSau] decimal(28,4) NOT NULL,
        [GiaTriBienDong] AS CONVERT(decimal(28,4), [GiaTriTonSau] - [GiaTriTonTruoc]) PERSISTED,
        [LyDo] nvarchar(2000) NOT NULL,
        [NguoiThucHienId] nvarchar(128) NOT NULL,
        [NgayTao] datetimeoffset(3) NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_LichSuKho] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LichSuKho_GiaTriTon] CHECK ([GiaTriTonTruoc] >= 0 AND [GiaTriTonSau] >= 0),
        CONSTRAINT [CK_LichSuKho_LyDo] CHECK (LEN(LTRIM(RTRIM([LyDo]))) > 0),
        CONSTRAINT [CK_LichSuKho_NguonChungTu] CHECK (([LoaiBienDong] = 1 AND [ChiTietPhieuNhapId] IS NOT NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NULL AND [SoLuongBienDong] > 0) OR ([LoaiBienDong] = 2 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NOT NULL AND [ChiTietKiemKeId] IS NULL AND [SoLuongBienDong] < 0) OR ([LoaiBienDong] = 3 AND [ChiTietPhieuNhapId] IS NULL AND [ChiTietPhieuXuatId] IS NULL AND [ChiTietKiemKeId] IS NOT NULL AND [SoLuongBienDong] <> 0)),
        CONSTRAINT [CK_LichSuKho_SoLuong] CHECK ([SoLuongTruoc] >= 0 AND [SoLuongSau] >= 0 AND [SoLuongSau] = [SoLuongTruoc] + [SoLuongBienDong]),
        CONSTRAINT [FK_LichSuKho_AspNetUsers_NguoiThucHienId] FOREIGN KEY ([NguoiThucHienId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_LichSuKho_ChiTietKiemKe_ChiTietKiemKeId_SanPhamId_ViTriKhoId] FOREIGN KEY ([ChiTietKiemKeId], [SanPhamId], [ViTriKhoId]) REFERENCES [ChiTietKiemKe] ([Id], [SanPhamId], [ViTriKhoId]),
        CONSTRAINT [FK_LichSuKho_ChiTietPhieuNhap_ChiTietPhieuNhapId_SanPhamId_ViTriKhoId] FOREIGN KEY ([ChiTietPhieuNhapId], [SanPhamId], [ViTriKhoId]) REFERENCES [ChiTietPhieuNhap] ([Id], [SanPhamId], [ViTriKhoId]),
        CONSTRAINT [FK_LichSuKho_ChiTietPhieuXuat_ChiTietPhieuXuatId_SanPhamId_ViTriKhoId] FOREIGN KEY ([ChiTietPhieuXuatId], [SanPhamId], [ViTriKhoId]) REFERENCES [ChiTietPhieuXuat] ([Id], [SanPhamId], [ViTriKhoId]),
        CONSTRAINT [FK_LichSuKho_SanPham_SanPhamId] FOREIGN KEY ([SanPhamId]) REFERENCES [SanPham] ([Id]),
        CONSTRAINT [FK_LichSuKho_ViTriKho_ViTriKhoId] FOREIGN KEY ([ViTriKhoId]) REFERENCES [ViTriKho] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_AspNetUsers_BoPhanId] ON [AspNetUsers] ([BoPhanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BoPhan_MaBoPhan] ON [BoPhan] ([MaBoPhan]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietKiemKe_KiemKeId_KhoId] ON [ChiTietKiemKe] ([KiemKeId], [KhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ChiTietKiemKe_KiemKeId_SanPhamId_ViTriKhoId] ON [ChiTietKiemKe] ([KiemKeId], [SanPhamId], [ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietKiemKe_SanPhamId] ON [ChiTietKiemKe] ([SanPhamId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietKiemKe_ViTriKhoId_KhoId] ON [ChiTietKiemKe] ([ViTriKhoId], [KhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietPhieuNhap_PhieuNhapId_KhoId] ON [ChiTietPhieuNhap] ([PhieuNhapId], [KhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ChiTietPhieuNhap_PhieuNhapId_SanPhamId_ViTriKhoId] ON [ChiTietPhieuNhap] ([PhieuNhapId], [SanPhamId], [ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietPhieuNhap_SanPhamId] ON [ChiTietPhieuNhap] ([SanPhamId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietPhieuNhap_ViTriKhoId_KhoId] ON [ChiTietPhieuNhap] ([ViTriKhoId], [KhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietPhieuXuat_ChiTietYeuCauId_SanPhamId] ON [ChiTietPhieuXuat] ([ChiTietYeuCauId], [SanPhamId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietPhieuXuat_PhieuXuatId_KhoId] ON [ChiTietPhieuXuat] ([PhieuXuatId], [KhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ChiTietPhieuXuat_PhieuXuatId_SanPhamId_ViTriKhoId] ON [ChiTietPhieuXuat] ([PhieuXuatId], [SanPhamId], [ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietPhieuXuat_SanPhamId] ON [ChiTietPhieuXuat] ([SanPhamId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietPhieuXuat_ViTriKhoId_KhoId] ON [ChiTietPhieuXuat] ([ViTriKhoId], [KhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_ChiTietYeuCau_SanPhamId] ON [ChiTietYeuCau] ([SanPhamId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ChiTietYeuCau_YeuCauCapPhatId_SanPhamId] ON [ChiTietYeuCau] ([YeuCauCapPhatId], [SanPhamId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DanhMuc_MaDanhMuc] ON [DanhMuc] ([MaDanhMuc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DonViTinh_MaDonViTinh] ON [DonViTinh] ([MaDonViTinh]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Kho_MaKho] ON [Kho] ([MaKho]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_KiemKe_KhoId_TrangThai_NgayTao] ON [KiemKe] ([KhoId], [TrangThai], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_KiemKe_MaKiemKe] ON [KiemKe] ([MaKiemKe]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_KiemKe_NguoiDuyetId] ON [KiemKe] ([NguoiDuyetId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_KiemKe_NguoiTaoId] ON [KiemKe] ([NguoiTaoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_LichSuKho_ChiTietKiemKeId] ON [LichSuKho] ([ChiTietKiemKeId]) WHERE [ChiTietKiemKeId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_LichSuKho_ChiTietKiemKeId_SanPhamId_ViTriKhoId] ON [LichSuKho] ([ChiTietKiemKeId], [SanPhamId], [ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_LichSuKho_ChiTietPhieuNhapId] ON [LichSuKho] ([ChiTietPhieuNhapId]) WHERE [ChiTietPhieuNhapId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_LichSuKho_ChiTietPhieuNhapId_SanPhamId_ViTriKhoId] ON [LichSuKho] ([ChiTietPhieuNhapId], [SanPhamId], [ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_LichSuKho_ChiTietPhieuXuatId] ON [LichSuKho] ([ChiTietPhieuXuatId]) WHERE [ChiTietPhieuXuatId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_LichSuKho_ChiTietPhieuXuatId_SanPhamId_ViTriKhoId] ON [LichSuKho] ([ChiTietPhieuXuatId], [SanPhamId], [ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_LichSuKho_LoaiBienDong_NgayTao] ON [LichSuKho] ([LoaiBienDong], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_LichSuKho_NguoiThucHienId] ON [LichSuKho] ([NguoiThucHienId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_LichSuKho_SanPhamId_ViTriKhoId_NgayTao] ON [LichSuKho] ([SanPhamId], [ViTriKhoId], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_LichSuKho_ViTriKhoId] ON [LichSuKho] ([ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NhaCungCap_MaNhaCungCap] ON [NhaCungCap] ([MaNhaCungCap]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_NhatKyHoatDong_LoaiDoiTuong_KhoaDoiTuong_ThoiGian] ON [NhatKyHoatDong] ([LoaiDoiTuong], [KhoaDoiTuong], [ThoiGian]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_NhatKyHoatDong_NguoiThucHienId_ThoiGian] ON [NhatKyHoatDong] ([NguoiThucHienId], [ThoiGian]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_NhatKyHoatDong_ThoiGian] ON [NhatKyHoatDong] ([ThoiGian]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuNhap_KhoId_NgayTao] ON [PhieuNhap] ([KhoId], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PhieuNhap_MaPhieuNhap] ON [PhieuNhap] ([MaPhieuNhap]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuNhap_NguoiTaoId] ON [PhieuNhap] ([NguoiTaoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuNhap_NguoiXacNhanId] ON [PhieuNhap] ([NguoiXacNhanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuNhap_NhaCungCapId] ON [PhieuNhap] ([NhaCungCapId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuNhap_TrangThai_NgayTao] ON [PhieuNhap] ([TrangThai], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuXuat_BoPhanId] ON [PhieuXuat] ([BoPhanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuXuat_KhoId_NgayTao] ON [PhieuXuat] ([KhoId], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PhieuXuat_MaPhieuXuat] ON [PhieuXuat] ([MaPhieuXuat]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuXuat_NguoiTaoId] ON [PhieuXuat] ([NguoiTaoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuXuat_NguoiXacNhanId] ON [PhieuXuat] ([NguoiXacNhanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuXuat_TrangThai_NgayTao] ON [PhieuXuat] ([TrangThai], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_PhieuXuat_YeuCauCapPhatId_KhoId_BoPhanId] ON [PhieuXuat] ([YeuCauCapPhatId], [KhoId], [BoPhanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_SanPham_DanhMucId_DangHoatDong_TenSanPham] ON [SanPham] ([DanhMucId], [DangHoatDong], [TenSanPham]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_SanPham_DonViTinhId] ON [SanPham] ([DonViTinhId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SanPham_MaQuet] ON [SanPham] ([MaQuet]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SanPham_MaSanPham] ON [SanPham] ([MaSanPham]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_SanPham_NhaCungCapId] ON [SanPham] ([NhaCungCapId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TonKho_SanPhamId_ViTriKhoId] ON [TonKho] ([SanPhamId], [ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_TonKho_ViTriKhoId] ON [TonKho] ([ViTriKhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ViTriKho_KhoId_MaViTri] ON [ViTriKho] ([KhoId], [MaViTri]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_YeuCauCapPhat_BoPhanId] ON [YeuCauCapPhat] ([BoPhanId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_YeuCauCapPhat_KhoId] ON [YeuCauCapPhat] ([KhoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE UNIQUE INDEX [IX_YeuCauCapPhat_MaYeuCau] ON [YeuCauCapPhat] ([MaYeuCau]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_YeuCauCapPhat_NguoiDuyetId] ON [YeuCauCapPhat] ([NguoiDuyetId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_YeuCauCapPhat_NguoiYeuCauId_NgayTao] ON [YeuCauCapPhat] ([NguoiYeuCauId], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    CREATE INDEX [IX_YeuCauCapPhat_TrangThai_NgayTao] ON [YeuCauCapPhat] ([TrangThai], [NgayTao]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261110181013_InitialWarehouseSchema'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261110181013_InitialWarehouseSchema', N'10.0.15');
END;

COMMIT;
GO

