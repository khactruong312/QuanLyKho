using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

/// <summary>Tra cứu nhật ký, chỉ dành cho Admin. Không có chức năng sửa hoặc xóa; mỗi lần xuất Excel được ghi thêm một dòng.</summary>
public sealed class AuditLogService(ApplicationDbContext db, CatalogOperations operations, TimeProvider clock)
{
    public const int MaxExportRows = 10_000;

    public async Task<AuditLogPage> PageAsync(AuditLogFilter filter, CancellationToken ct)
    {
        await operations.DemandAsync(AppPermissions.ViewAudit, ct);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        var dayStart = CatalogOperations.VietnamStart(today);
        var weekStart = dayStart.AddDays(-6);
        var logs = db.NhatKyHoatDongs.AsNoTracking();
        var stats = new AuditLogStats(
            await logs.CountAsync(row => row.ThoiGian >= dayStart, ct),
            await logs.CountAsync(row => row.ThoiGian >= dayStart && !row.ThanhCong, ct),
            await logs.CountAsync(row => row.ThoiGian >= weekStart && row.LoaiThaoTac == AuditCatalog.Login && !row.ThanhCong, ct),
            // Đăng nhập sai không tính là người thao tác vì chưa xác thực.
            await logs.Where(row => row.ThoiGian >= dayStart && row.NguoiThucHienId != null && !(row.LoaiThaoTac == AuditCatalog.Login && !row.ThanhCong))
                .Select(row => row.NguoiThucHienId).Distinct().CountAsync(ct));

        var results = await CatalogOperations.PageAsync(Rows(Filter(filter)).OrderByDescending(row => row.At).ThenByDescending(row => row.Id), filter.Page, ct);
        await FillCodesAsync(results.Items, ct);
        var selected = results.Items.FirstOrDefault(row => row.Id == filter.Selected) ?? results.Items.FirstOrDefault();
        AuditLogDetails? details = null;
        if (selected is not null)
        {
            var data = new AuditData(selected.Type, selected.Data);
            details = new() { Row = selected, Comparison = data.Comparison, Changes = data.Changes(await CodesAsync(data.References(), ct)) };
        }
        var actors = await db.Users.AsNoTracking().OrderBy(row => row.HoTen).ThenBy(row => row.UserName)
            .Select(row => new { row.Id, row.HoTen, row.UserName }).ToListAsync(ct);
        return new()
        {
            Filter = filter, Today = today, Stats = stats, Results = results, Selected = details,
            Actors = actors.Select(row => new AuditActor(row.Id, $"{row.HoTen} ({row.UserName})")).ToList()
        };
    }

    public async Task<AuditLogExport> ExportAsync(AuditLogFilter filter, CancellationToken ct)
    {
        var actor = await operations.DemandAsync(AppPermissions.ViewAudit, ct);
        var rows = await Rows(Filter(filter)).OrderByDescending(row => row.At).ThenByDescending(row => row.Id).Take(MaxExportRows + 1).ToListAsync(ct);
        if (rows.Count > MaxExportRows) return new([], true);
        await FillCodesAsync(rows, ct);
        var data = rows.Select(row => (Row: row, Data: new AuditData(row.Type, row.Data))).ToList();
        var codes = await CodesAsync(data.SelectMany(item => item.Data.References()), ct);

        // Ghi nhật ký trước khi trả tệp: nếu không ghi được thì không xuất.
        db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = actor, ThoiGian = clock.GetUtcNow(), LoaiThaoTac = AuditCatalog.ExportLog, LoaiDoiTuong = AuditCatalog.Log,
            ThanhCong = true, ThongDiep = $"Xuất {rows.Count} dòng nhật ký ra Excel.", DiaChiIp = operations.ClientIp,
            DuLieuThayDoi = JsonSerializer.Serialize(new
            {
                TuNgay = filter.From, DenNgay = filter.To, NguoiThucHien = filter.ActorId, Loai = filter.Type,
                KetQua = filter.Success, TimKiem = filter.Search, SoDong = rows.Count
            })
        });
        await db.SaveChangesAsync(ct);
        return new(data.Select(item => new AuditLogDetails { Row = item.Row, Comparison = item.Data.Comparison, Changes = item.Data.Changes(codes) }).ToList(), false);
    }

    private IQueryable<NhatKyHoatDong> Filter(AuditLogFilter filter)
    {
        var rows = db.NhatKyHoatDongs.AsNoTracking();
        if (filter.From is { } from) { var start = CatalogOperations.VietnamStart(from); rows = rows.Where(row => row.ThoiGian >= start); }
        if (filter.To is { } to && to != DateOnly.MaxValue) { var end = CatalogOperations.VietnamStart(to.AddDays(1)); rows = rows.Where(row => row.ThoiGian < end); }
        if (filter.ActorId == AuditLogFilter.NoActor) rows = rows.Where(row => row.NguoiThucHienId == null);
        else if (!string.IsNullOrEmpty(filter.ActorId))
        {
            // Không gộp các lần đăng nhập sai vào thao tác của chủ tài khoản; tìm chúng bằng tên đăng nhập hoặc kết quả "Thất bại".
            var actor = filter.ActorId;
            rows = rows.Where(row => row.NguoiThucHienId == actor && !(row.LoaiThaoTac == AuditCatalog.Login && !row.ThanhCong));
        }
        if (!string.IsNullOrEmpty(filter.Type)) { var type = filter.Type; rows = rows.Where(row => row.LoaiDoiTuong == type); }
        if (filter.Success is { } success) rows = rows.Where(row => row.ThanhCong == success);
        var search = filter.Search = CatalogOperations.Clean(filter.Search);
        if (search is null) return rows;
        // Một số dòng lưu chữ có dấu dạng \uXXXX trong JSON nên tìm cả hai dạng.
        var encoded = JsonEncodedText.Encode(search).ToString();
        var actions = AuditCatalog.ActionsMatching(search);
        return rows.Where(row => row.LoaiThaoTac.Contains(search) || actions.Contains(row.LoaiThaoTac)
            || (row.ThongDiep != null && row.ThongDiep.Contains(search)) || (row.DiaChiIp != null && row.DiaChiIp.Contains(search))
            || (row.DuLieuThayDoi != null && (row.DuLieuThayDoi.Contains(search) || row.DuLieuThayDoi.Contains(encoded)))
            || db.Users.Any(user => (user.Id == row.NguoiThucHienId || (row.LoaiDoiTuong == AuditCatalog.Account && user.Id == row.KhoaDoiTuong))
                && (user.HoTen.Contains(search) || user.UserName!.Contains(search))));
    }

    private IQueryable<AuditLogRow> Rows(IQueryable<NhatKyHoatDong> source)
        => from row in source
            join account in db.Users.AsNoTracking() on row.NguoiThucHienId equals account.Id into accounts
            from user in accounts.DefaultIfEmpty()
            select new AuditLogRow
            {
                Id = row.Id, At = row.ThoiGian, Action = row.LoaiThaoTac, Type = row.LoaiDoiTuong, Key = row.KhoaDoiTuong, Success = row.ThanhCong,
                Message = row.ThongDiep, Ip = row.DiaChiIp, Data = row.DuLieuThayDoi, ActorId = row.NguoiThucHienId, ActorName = user!.HoTen, ActorLogin = user.UserName
            };

    private async Task FillCodesAsync(IReadOnlyList<AuditLogRow> rows, CancellationToken ct)
    {
        var codes = await CodesAsync(rows.Where(row => row.Key is not null).Select(row => (row.Type, row.Key!)), ct);
        foreach (var row in rows) row.Code = row.Key is null ? null : codes.GetValueOrDefault((row.Type, row.Key));
    }

    private async Task<Dictionary<(string Type, string Key), string>> CodesAsync(IEnumerable<(string Type, string Key)> references, CancellationToken ct)
    {
        var codes = new Dictionary<(string Type, string Key), string>();
        foreach (var group in references.Distinct().GroupBy(item => item.Type))
            foreach (var (key, code) in await AuditCatalog.CodesAsync(db, group.Key, group.Select(item => item.Key).ToArray(), ct))
                codes[(group.Key, key)] = code;
        return codes;
    }
}
