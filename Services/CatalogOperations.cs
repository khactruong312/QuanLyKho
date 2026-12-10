using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QuanLyKhoKCN.Data;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Services;

public sealed record CatalogResult(bool Succeeded, int Id, IReadOnlyList<string> Errors, bool NotFound = false, bool Conflict = false);
public sealed record CatalogActor(string Id, string Role);
internal sealed class CatalogInputException(string message, bool notFound = false, bool conflict = false) : Exception(message)
{
    internal bool NotFound { get; } = notFound;
    internal bool Conflict { get; } = conflict;
}

public sealed class CatalogOperations(ApplicationDbContext db, IAuthorizationService authorization,
    IHttpContextAccessor http, ILogger<CatalogOperations> logger)
{
    public async Task<string> DemandAsync(string policy, CancellationToken cancellationToken = default)
        => (await DemandActorAsync(policy, cancellationToken)).Id;

    public async Task<CatalogActor> DemandActorAsync(string policy, CancellationToken cancellationToken = default)
    {
        var principal = http.HttpContext?.User;
        if (principal is null || !(await authorization.AuthorizeAsync(principal, policy)).Succeeded)
            throw new UnauthorizedAccessException("Bạn không có quyền thực hiện thao tác này.");
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var now = DateTimeOffset.UtcNow;
        var roles = await (from user in db.Users.AsNoTracking()
            join membership in db.UserRoles.AsNoTracking() on user.Id equals membership.UserId
            join role in db.Roles.AsNoTracking() on membership.RoleId equals role.Id
            where user.Id == id && user.DangHoatDong && (!user.LockoutEnabled || user.LockoutEnd == null || user.LockoutEnd <= now)
            select role.Name).ToListAsync(cancellationToken);
        string[] allowed = policy switch
        {
            AppPolicies.ManageCatalogs or AppPolicies.ApproveSupplies or AppPolicies.ApproveCounts or AppPolicies.ViewAudit
                or AppPolicies.CancelConfirmedDocuments or AppPolicies.CloseMonths => [AppRoles.Admin],
            AppPolicies.IssueSupplies or AppPolicies.CountStock => [AppRoles.ThuKho],
            AppPolicies.ManageWarehouse => [AppRoles.Admin, AppRoles.ThuKho],
            AppPolicies.ViewProducts or AppPolicies.RequestSupplies => AppRoles.All,
            _ => [] // Quyền chưa khai báo ở đây luôn bị từ chối.
        };
        if (roles.Count != 1 || roles[0] is null || !allowed.Contains(roles[0], StringComparer.Ordinal))
            throw new UnauthorizedAccessException("Quyền truy cập đã thay đổi. Vui lòng đăng nhập lại.");
        return new(id!, roles[0]!);
    }

    public async Task<CatalogResult> WriteAsync(string policy, Func<string, Task<int>> mutation, CancellationToken cancellationToken = default)
    {
        await DemandAsync(policy, cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var actor = await DemandAsync(policy, cancellationToken);
            var id = await mutation(actor);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(true, id, []);
        }
        catch (CatalogInputException exception)
        {
            await RollbackAsync(transaction);
            db.ChangeTracker.Clear();
            return new(false, 0, [exception.Message], exception.NotFound, exception.Conflict);
        }
        catch (DbUpdateConcurrencyException)
        {
            await RollbackAsync(transaction);
            db.ChangeTracker.Clear();
            return new(false, 0, ["Dữ liệu vừa được cập nhật ở nơi khác. Hãy tải lại trang trước khi lưu."], Conflict: true);
        }
        catch (DbUpdateException exception)
        {
            await RollbackAsync(transaction);
            db.ChangeTracker.Clear();
            logger.LogWarning("Không lưu được danh mục; lỗi database {Type}.", exception.InnerException?.GetType().Name);
            var duplicate = exception.InnerException is SqlException { Number: 2601 or 2627 };
            return new(false, 0, [duplicate ? "Mã đã được sử dụng. Vui lòng nhập mã khác." : "Không thể lưu vì dữ liệu liên quan vừa thay đổi hoặc không hợp lệ. Hãy tải lại trang."]);
        }
        catch (SqlException exception) when (exception.Number is 1205 or -2)
        {
            await RollbackAsync(transaction);
            db.ChangeTracker.Clear();
            return new(false, 0, ["Có thao tác khác đang cập nhật dữ liệu. Vui lòng tải lại và thử lại."], Conflict: true);
        }
        catch (InvalidOperationException exception) when (IsTransientSql(exception))
        {
            // EF có thể bọc deadlock/timeout của truy vấn trong InvalidOperationException.
            // Không tự retry một phần transaction; người dùng tải lại toàn bộ dữ liệu.
            await RollbackAsync(transaction);
            db.ChangeTracker.Clear();
            return new(false, 0, ["Có thao tác khác đang cập nhật dữ liệu. Vui lòng tải lại và thử lại."], Conflict: true);
        }
    }

    public string? ClientIp => http.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public static string RequestLock(int id) => $"SupplyRequest:{id}";

    /// <summary>Khóa trong transaction hiện tại. Thứ tự bắt buộc: chứng từ → yêu cầu cấp phát → tồn kho.</summary>
    public async Task LockAsync(string resource, CancellationToken cancellationToken)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource=@resource, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000; SELECT @result;";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@resource"; parameter.DbType = DbType.String; parameter.Size = 255; parameter.Value = "QuanLyKhoKCN:" + resource;
        command.Parameters.Add(parameter);
        if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) < 0)
            throw new CatalogInputException("Phiếu, yêu cầu hoặc tồn kho đang được xử lý. Hãy tải lại và thử lại.", conflict: true);
    }

    /// <summary>Số lượng theo sản phẩm trong các phiếu xuất nháp của yêu cầu, trừ phiếu đang xử lý.</summary>
    public Task<Dictionary<int, decimal>> DraftQuantitiesAsync(int requestId, int exceptIssueId, CancellationToken cancellationToken)
        => db.ChiTietPhieuXuats.AsNoTracking()
            .Where(row => row.PhieuXuat.YeuCauCapPhatId == requestId && row.PhieuXuat.TrangThai == TrangThaiChungTu.Nhap && row.PhieuXuatId != exceptIssueId)
            .GroupBy(row => row.SanPhamId).Select(group => new { group.Key, Quantity = group.Sum(row => row.SoLuong) })
            .ToDictionaryAsync(row => row.Key, row => row.Quantity, cancellationToken);

    /// <summary>Múi giờ Windows của Việt Nam (UTC+7, không đổi giờ mùa hè), dùng cho AT TIME ZONE của SQL Server khi gộp theo tháng.</summary>
    public const string VietnamTimeZone = "SE Asia Standard Time";

    public static DateTimeOffset VietnamStart(DateOnly day)
        => day == DateOnly.MinValue ? DateTimeOffset.MinValue : new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));

    private static bool IsTransientSql(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
            if (current is SqlException { Number: 1205 or -2 }) return true;
        return false;
    }

    private static async Task RollbackAsync(IDbContextTransaction transaction)
    {
        // SQL Server tự rollback transaction bị chọn làm deadlock victim.
        if (transaction.GetDbTransaction().Connection is null) return;
        try { await transaction.RollbackAsync(CancellationToken.None); }
        catch (InvalidOperationException) when (transaction.GetDbTransaction().Connection is null) { }
    }

    public static void Validate(object model)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(model, new ValidationContext(model), errors, true))
            throw new CatalogInputException(string.Join(" ", errors.Select(error => error.ErrorMessage)));
    }

    public static void Version(Entity entity, string? token)
    {
        byte[] supplied;
        try { supplied = Convert.FromBase64String(token ?? string.Empty); }
        catch (FormatException) { throw new CatalogInputException("Phiên bản dữ liệu không hợp lệ. Hãy tải lại trang.", conflict: true); }
        if (supplied.Length != 8 || !supplied.SequenceEqual(entity.RowVersion))
            throw new CatalogInputException("Dữ liệu đã được cập nhật. Hãy tải lại trang trước khi lưu.", conflict: true);
    }

    public void Audit(string actor, string type, int id, object? before, object after)
        => db.NhatKyHoatDongs.Add(new NhatKyHoatDong
        {
            NguoiThucHienId = actor, LoaiThaoTac = before is null ? "ThemMoi" : "CapNhat",
            LoaiDoiTuong = type, KhoaDoiTuong = id.ToString(System.Globalization.CultureInfo.InvariantCulture), ThanhCong = true,
            DuLieuThayDoi = AuditJson(before, after),
            DiaChiIp = ClientIp
        });

    private const int AuditJsonLimit = 4000; // Độ dài cột NhatKyHoatDong.DuLieuThayDoi.
    private static readonly JsonSerializerOptions AuditJsonOptions = new() { Encoder = JavaScriptEncoder.Create(UnicodeRanges.All) };

    // Chuỗi dài được rút gọn kèm độ dài và mã băm: JSON vẫn hợp lệ và vẫn nhận biết được nội dung đã đổi.
    private static string AuditJson(object? before, object after)
    {
        var json = JsonSerializer.Serialize(new { Before = before, After = after }, AuditJsonOptions);
        foreach (var limit in new[] { 1000, 500, 200, 100, 50, 20, 0 })
        {
            if (json.Length <= AuditJsonLimit) break;
            var node = JsonSerializer.SerializeToNode(new { Before = before, After = after }, AuditJsonOptions)!.AsObject();
            foreach (var snapshot in node.Select(item => item.Value).OfType<JsonObject>())
                foreach (var (name, value) in snapshot.ToArray())
                    if (value?.GetValueKind() == JsonValueKind.String && value.GetValue<string>() is var text && text.Length > limit)
                        snapshot[name] = Shorten(text, limit);
            json = node.ToJsonString(AuditJsonOptions);
        }
        return json;
    }

    private static string Shorten(string text, int limit)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];
        var cut = limit > 0 && char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit;
        var shortened = $"{text[..cut]}… [{text.Length} ký tự, SHA256 {hash}]";
        return shortened.Length < text.Length ? shortened : text;
    }

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    /// <summary>Số dòng tối đa của một tệp Excel xuất từ danh sách; nhiều hơn thì người dùng phải lọc bớt.</summary>
    public const int MaxExportRows = 20_000;

    /// <summary>Đọc tối đa <see cref="MaxExportRows"/> dòng; null nếu kết quả nhiều hơn.</summary>
    public static async Task<IReadOnlyList<T>?> ExportRowsAsync<T>(IQueryable<T> query, CancellationToken cancellationToken)
    {
        var rows = await query.Take(MaxExportRows + 1).ToListAsync(cancellationToken);
        return rows.Count > MaxExportRows ? null : rows;
    }

    public static async Task<PageResult<T>> PageAsync<T>(IQueryable<T> query, int page, CancellationToken cancellationToken, int pageSize = 20)
    {
        var count = await query.CountAsync(cancellationToken);
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(count / (double)pageSize)));
        return new() { Page = page, PageSize = pageSize, TotalCount = count, Items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken) };
    }
}
