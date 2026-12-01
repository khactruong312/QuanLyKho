-- REVIEW ONLY: execute after the owner's approval, before updating the schema.
-- Run on truongnk\SQLEXPRESS. SQL Server service needs write access to its backup directory.
USE [master];
GO
SET NOCOUNT ON;
IF CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')) <> N'truongnk\SQLEXPRESS'
    THROW 51000, 'Unexpected SQL Server instance. Stop and verify the destination.', 1;
IF DB_ID(N'QuanLyKhoKCN') IS NULL
    THROW 51001, 'Target database does not exist.', 1;

DECLARE @folder nvarchar(4000) = CONVERT(nvarchar(4000), SERVERPROPERTY('InstanceDefaultBackupPath'));
IF @folder IS NULL OR LEN(@folder) = 0
    THROW 51002, 'Confirm an accessible backup directory before continuing.', 1;
IF RIGHT(@folder, 1) NOT IN (N'\', N'/') SET @folder = @folder + N'\';
DECLARE @path nvarchar(4000) = @folder + N'QuanLyKhoKCN_before_ProductMetadata_'
    + CONVERT(nvarchar(36), NEWID()) + N'.bak';

BACKUP DATABASE [QuanLyKhoKCN] TO DISK = @path
    WITH COPY_ONLY, CHECKSUM, NAME = N'Before ProductMetadata', STATS = 10;
RESTORE VERIFYONLY FROM DISK = @path WITH CHECKSUM;
SELECT @path AS VerifiedBackupPath;
GO
