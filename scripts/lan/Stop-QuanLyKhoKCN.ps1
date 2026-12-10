<#
.SYNOPSIS
Dừng web QuanLyKhoKCN đang chạy từ thư mục cài đặt chứa script này (ví dụ trước khi khôi phục dữ liệu). Không cần quyền quản trị.
Bật lại: Start-ScheduledTask -TaskName 'QuanLyKhoKCN - Web', hoặc đăng xuất rồi đăng nhập lại Windows.
#>
[CmdletBinding()]
param([string]$InstallRoot, [string]$TaskName = 'QuanLyKhoKCN - Web')
$ErrorActionPreference = 'Stop'
if (-not $InstallRoot) { $InstallRoot = $PSScriptRoot }
Import-Module (Join-Path $PSScriptRoot 'LanChung.psm1') -Force
Stop-QuanLyKhoWeb -InstallRoot $InstallRoot -TaskName $TaskName
Write-Host 'Đã dừng web QuanLyKhoKCN.'
