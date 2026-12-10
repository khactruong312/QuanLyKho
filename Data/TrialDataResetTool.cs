using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Models.ViewModels;
using QuanLyKhoKCN.Services;

namespace QuanLyKhoKCN.Data;

/// <summary>
/// Lệnh --trial-data-summary (chỉ xem) và --clear-trial-data "XOA DU LIEU THU": xóa dữ liệu dùng thử để bắt đầu dùng thật.
/// Chỉ giữ tài khoản đăng nhập: tên, mật khẩu, vai trò không đổi; tài khoản được bỏ gán bộ phận vì bộ phận cũng bị xóa.
/// scripts/lan/Clear-TrialData.ps1 dừng web, sao lưu, gọi lệnh này rồi bật lại web.
/// Chỉ xóa khi: ghi đúng chữ xác nhận; database đúng cấu trúc của bản web này; có bản sao lưu thành công của chính database này
/// trong 1 giờ qua; không còn kết nối nào khác vào database (web đã dừng). Mọi bảng được xóa trong một transaction.
/// Đăng nhập SQL bằng tài khoản Windows (xem <see cref="AdminDatabase"/>): tài khoản SQL của web không được xóa lịch sử kho và nhật ký.
/// </summary>
internal static class TrialDataResetTool
{
    public const string Confirmation = "XOA DU LIEU THU";
    public const int Succeeded = 0;
    public const int NothingToClear = 3;
    public static readonly TimeSpan BackupMaxAge = TimeSpan.FromHours(1);
    private static readonly TimeSpan SessionWait = TimeSpan.FromSeconds(10);
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    // Thứ tự xóa: bảng con trước bảng cha. Bảng mới thêm vào model phải được khai báo ở đây; lệnh kiểm tra model trước khi xóa.
    private static readonly (Type Type, string Label)[] ClearedTables =
    [
        (typeof(NhatKyHoatDong), "Nhật ký hoạt động"),
        (typeof(ChotSoThang), "Bản chốt sổ tháng"),
        (typeof(LichSuKho), "Lịch sử kho"),
        (typeof(ChiTietKiemKe), "Dòng phiếu kiểm kê"),
        (typeof(KiemKe), "Phiếu kiểm kê"),
        (typeof(ChiTietPhieuTra), "Dòng phiếu trả hàng"),
        (typeof(PhieuTraHang), "Phiếu trả hàng"),
        (typeof(ChiTietPhieuNhap), "Dòng phiếu nhập"),
        (typeof(PhieuNhap), "Phiếu nhập"),
        (typeof(ChiTietPhieuXuat), "Dòng phiếu xuất"),
        (typeof(PhieuXuat), "Phiếu xuất"),
        (typeof(ChiTietPhieuChuyen), "Dòng phiếu chuyển kho"),
        (typeof(PhieuChuyenKho), "Phiếu chuyển kho"),
        (typeof(ChiTietYeuCau), "Dòng yêu cầu cấp phát"),
        (typeof(YeuCauCapPhat), "Yêu cầu cấp phát"),
        (typeof(TonKho), "Dòng tồn kho"),
        (typeof(SanPham), "Sản phẩm"),
        (typeof(ViTriKho), "Vị trí kho"),
        (typeof(Kho), "Kho"),
        (typeof(NhaCungCap), "Nhà cung cấp"),
        (typeof(DanhMuc), "Danh mục"),
        (typeof(DonViTinh), "Đơn vị tính"),
        (typeof(BoPhan), "Bộ phận")
    ];

    private sealed record Table(string Label, string Name)
    {
        public string Count => "SELECT COUNT_BIG(*) FROM " + Name + ";";
        public string Delete => "DELETE FROM " + Name + " WITH (TABLOCKX);";
    }

    private sealed record Plan(IReadOnlyList<Table> Tables, string UnlinkDepartments);

    public static async Task<int> RunAsync(IConfiguration configuration, string contentRoot, bool apply, string? confirmation, TextWriter output)
    {
        if (apply && confirmation != Confirmation)
            return AdminDatabase.Fail(output, $"Phải ghi đúng chữ xác nhận \"{Confirmation}\" (chữ in hoa, không dấu) ngay sau --clear-trial-data. Không có thay đổi nào.");
        var settings = AdminDatabase.Settings(configuration, apply ? "QuanLyKhoKCN - xoa du lieu thu" : "QuanLyKhoKCN - xem du lieu thu", output);
        if (settings is null) return AdminDatabase.Failed;
        // Kết nối đóng là đóng hẳn (không giữ trong pool), để đếm đúng các kết nối khác vào database.
        settings.Pooling = false;
        var database = settings.InitialCatalog;
        var committed = false;
        try
        {
            if (!await AdminDatabase.ExistsAsync(settings)) return AdminDatabase.Fail(output, $"Không có database {database}. Không có thay đổi nào.");
            await using var db = AdminDatabase.Context(settings);
            var migrations = await AdminDatabase.MigrationsAsync(db);
            if (migrations.Applied.Count == 0) return AdminDatabase.Fail(output, AdminDatabase.NotWebDatabase(database));
            if (migrations.Unknown.Count > 0) return AdminDatabase.Fail(output, AdminDatabase.NewerDatabase(migrations.Unknown));
            if (migrations.Pending.Count > 0)
                return AdminDatabase.Fail(output, $"Database chưa được cập nhật cấu trúc theo bản web này (còn {migrations.Pending.Count} migration). Hãy cài bản web bằng scripts\\lan\\Install-LanHosting.ps1 trước. Không có thay đổi nào.");

            var plan = BuildPlan(db.Model);
            await db.Database.OpenConnectionAsync();
            var counts = new long[plan.Tables.Count];
            for (var index = 0; index < counts.Length; index++) counts[index] = await CountAsync(db, plan.Tables[index].Count);
            var accounts = await (from user in db.Users.AsNoTracking()
                orderby user.UserName
                select new
                {
                    user.UserName, user.DangHoatDong, user.BoPhanId,
                    Roles = (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id where membership.UserId == user.Id select role.Name).ToList()
                }).ToListAsync();
            var linked = accounts.Where(account => account.BoPhanId is not null).Select(account => account.UserName).ToList();
            var previous = await db.NhatKyHoatDongs.AsNoTracking().Where(row => row.LoaiThaoTac == AuditCatalog.ClearTrialData && row.ThanhCong)
                .OrderByDescending(row => row.ThoiGian).Select(row => (DateTimeOffset?)row.ThoiGian).FirstOrDefaultAsync();
            var imageFolder = ProductImageStore.FolderFor(contentRoot);
            var images = Directory.Exists(imageFolder)
                ? Directory.EnumerateFiles(imageFolder).Where(path => ProductImageStore.IsStoredName(Path.GetFileName(path))).ToList()
                : new List<string>();

            output.WriteLine("Dữ liệu dùng thử sẽ bị xóa (chỉ liệt kê bảng có dữ liệu):");
            for (var index = counts.Length - 1; index >= 0; index--)
                if (counts[index] > 0) output.WriteLine($"  {plan.Tables[index].Label,-24}{Number(counts[index]),10}");
            output.WriteLine($"  {"Tổng cộng",-24}{Number(counts.Sum()),10} dòng");
            output.WriteLine($"  {"Ảnh sản phẩm",-24}{Number(images.Count),10} tệp trong {imageFolder}");
            output.WriteLine($"Giữ lại {accounts.Count} tài khoản đăng nhập (tên đăng nhập, mật khẩu và vai trò không đổi):");
            foreach (var account in accounts)
            {
                var roles = account.Roles.Count == 0 ? UserRoleLabels.Get("") : string.Join(", ", account.Roles.Select(role => UserRoleLabels.Get(role ?? "")));
                output.WriteLine($"  {account.UserName,-24} {roles}{(account.DangHoatDong ? "" : " (ngừng hoạt động)")}");
            }
            if (linked.Count > 0)
                output.WriteLine($"Bỏ gán bộ phận của {linked.Count} tài khoản vì bộ phận cũng bị xóa: {string.Join(", ", linked)}. Sau khi tạo bộ phận mới, Admin gán lại ở mục Quản lý người dùng.");
            if (previous is { } earlier)
                output.WriteLine($"CẢNH BÁO: dữ liệu thử đã được xóa một lần lúc {earlier.ToLocalTime().ToString("HH:mm dd/MM/yyyy", Vietnamese)}. Dữ liệu hiện có có thể là dữ liệu THẬT nhập sau đó.");
            if (counts.Sum() == 0 && images.Count == 0 && linked.Count == 0)
            {
                output.WriteLine("Không còn dữ liệu nào ngoài tài khoản đăng nhập. Không có thay đổi nào.");
                return NothingToClear;
            }
            if (!apply)
            {
                output.WriteLine("Chưa xóa gì (chỉ xem).");
                return Succeeded;
            }

            var (backupFolder, backupError) = FindFreshBackup(configuration, contentRoot, database);
            if (backupError is not null) return AdminDatabase.Fail(output, backupError + " Không có thay đổi nào.");
            output.WriteLine("Bản sao lưu ngay trước khi xóa: " + backupFolder);

            // Web còn chạy thì có thể giữ dữ liệu cũ trong bộ nhớ (tệp Excel đã kiểm tra, form đang mở) và ghi tiếp sau khi xóa.
            if (!await CanSeeSessionsAsync(db))
                return AdminDatabase.Fail(output, "Tài khoản Windows đang chạy lệnh không có quyền xem kết nối của người khác trên SQL Server (VIEW SERVER STATE), "
                    + "nên không kiểm tra được web hay phần mềm khác còn mở database. Hãy chạy bằng tài khoản quản trị SQL Server. Không có thay đổi nào.");
            var others = await OtherSessionsAsync(db);
            for (var waited = TimeSpan.Zero; others.Count > 0 && waited < SessionWait; waited += TimeSpan.FromSeconds(1))
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
                others = await OtherSessionsAsync(db);
            }
            if (others.Count > 0)
                return AdminDatabase.Fail(output, $"Đang có {others.Count} kết nối khác vào database {database} ({string.Join("; ", others.Distinct())}). "
                    + "Hãy dừng web (Clear-TrialData.ps1 tự dừng) và đóng phần mềm khác đang mở database này (ví dụ SSMS) rồi chạy lại. Không có thay đổi nào.");

            var deleted = new long[plan.Tables.Count];
            int unlinked;
            await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
            {
                unlinked = await db.Database.ExecuteSqlRawAsync(plan.UnlinkDepartments);
                for (var index = 0; index < deleted.Length; index++) deleted[index] = await db.Database.ExecuteSqlRawAsync(plan.Tables[index].Delete);
                var removed = new Dictionary<string, long>();
                for (var index = deleted.Length - 1; index >= 0; index--) removed[plan.Tables[index].Label] = deleted[index];
                db.NhatKyHoatDongs.Add(new NhatKyHoatDong
                {
                    NguoiThucHienId = null, LoaiThaoTac = AuditCatalog.ClearTrialData, LoaiDoiTuong = AuditCatalog.Maintenance, ThanhCong = true,
                    ThongDiep = "Xóa dữ liệu dùng thử để bắt đầu dùng thật bằng lệnh --clear-trial-data trên máy chủ; chỉ giữ tài khoản đăng nhập.",
                    DuLieuThayDoi = JsonSerializer.Serialize(new
                    {
                        DaXoa = removed, TongSoDong = deleted.Sum(), AnhSanPham = images.Count, TaiKhoanGiuLai = accounts.Count, BoGanBoPhan = unlinked,
                        BanSaoLuu = backupFolder, TaiKhoanWindows = Environment.UserDomainName + "\\" + Environment.UserName, May = Environment.MachineName
                    })
                });
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                committed = true;
            }

            // Sau khi database đã xóa xong: ảnh của sản phẩm đã xóa không còn dùng, bản sao lưu vẫn giữ ảnh trong App_Data.zip.
            var kept = new List<string>();
            foreach (var path in images)
            {
                try { File.Delete(path); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { kept.Add(Path.GetFileName(path)); }
            }
            output.WriteLine($"ĐÃ XÓA {Number(deleted.Sum())} dòng dữ liệu dùng thử và {Number(images.Count - kept.Count)} ảnh sản phẩm.");
            if (unlinked > 0) output.WriteLine($"Đã bỏ gán bộ phận của {unlinked} tài khoản.");
            if (kept.Count > 0)
                output.WriteLine($"CẢNH BÁO: không xóa được {kept.Count} ảnh trong {imageFolder} (đang bị mở?): {string.Join(", ", kept)}. Có thể xóa tay sau; ảnh thừa không ảnh hưởng web.");
            output.WriteLine($"Còn lại {accounts.Count} tài khoản đăng nhập. Nhật ký mới có 1 dòng ghi lại lần xóa này.");
            output.WriteLine($"Muốn lấy lại dữ liệu cũ: khôi phục bản sao lưu {backupFolder} bằng scripts\\backup\\Restore-QuanLyKhoKCN.ps1.");
            return Succeeded;
        }
        catch (Exception exception)
        {
            return AdminDatabase.Fail(output, committed
                ? $"Đã xóa dữ liệu dùng thử trong database nhưng bước sau bị lỗi: {exception.Message}"
                : apply
                    ? $"Xóa dữ liệu dùng thử thất bại: {exception.Message} Phần đã làm dở được hoàn tác. Không có thay đổi nào."
                    : $"Xem dữ liệu dùng thử thất bại: {exception.Message}");
        }
    }

    /// <summary>
    /// Thứ tự xóa lấy từ <see cref="ClearedTables"/> và được đối chiếu với model: mọi bảng phải là bảng bị xóa hoặc bảng tài khoản,
    /// bảng con xóa trước bảng cha, và bảng tài khoản chỉ được trỏ tới bảng bị xóa qua cột bộ phận (cho phép trống, được bỏ gán).
    /// </summary>
    private static Plan BuildPlan(IModel model)
    {
        ITable TableOf(Type type) => (model.FindEntityType(type) ?? throw new InvalidOperationException($"Model không có bảng cho {type.Name}."))
            .GetTableMappings().Single().Table;
        var order = new Dictionary<ITable, int>();
        var tables = new List<Table>();
        foreach (var (type, label) in ClearedTables)
        {
            var table = TableOf(type);
            order.Add(table, tables.Count);
            tables.Add(new(label, Quote(table)));
        }
        var users = model.FindEntityType(typeof(ApplicationUser)) ?? throw new InvalidOperationException("Model không có bảng tài khoản.");
        var usersTable = TableOf(typeof(ApplicationUser));
        var department = usersTable.FindColumn(users.FindProperty(nameof(ApplicationUser.BoPhanId))!)
            ?? throw new InvalidOperationException("Bảng tài khoản không có cột bộ phận.");
        foreach (var table in model.GetRelationalModel().Tables)
        {
            var cleared = order.TryGetValue(table, out var position);
            if (!cleared && !table.EntityTypeMappings.All(mapping => IsAccountType(mapping.TypeBase.ClrType)))
                throw new InvalidOperationException($"Bảng {table.Name} chưa được khai báo là xóa hay giữ trong lệnh xóa dữ liệu thử.");
            foreach (var key in table.ForeignKeyConstraints)
            {
                if (!order.TryGetValue(key.PrincipalTable, out var principal)) continue;
                var allowed = cleared
                    ? key.PrincipalTable == table || position < principal
                    : table == usersTable && key.Columns.Count == 1 && key.Columns[0] == department && department.IsNullable;
                if (!allowed) throw new InvalidOperationException($"Khóa ngoại {key.Name} ({table.Name} → {key.PrincipalTable.Name}) không khớp thứ tự xóa của lệnh xóa dữ liệu thử.");
            }
        }
        var column = QuoteName(department.Name);
        return new(tables, "UPDATE " + Quote(usersTable) + " SET " + column + " = NULL WHERE " + column + " IS NOT NULL;");
    }

    private static bool IsAccountType(Type type) => type == typeof(ApplicationUser) || type.Namespace == "Microsoft.AspNetCore.Identity";

    /// <summary>Bản sao lưu do Backup-QuanLyKhoKCN.ps1 tạo: thành công trong 1 giờ qua, đúng database, còn tệp .bak. Trả về thư mục hoặc lỗi.</summary>
    private static (string? Folder, string? Error) FindFreshBackup(IConfiguration configuration, string contentRoot, string database)
    {
        const string howTo = "Hãy chạy scripts\\lan\\Clear-TrialData.ps1 (tự sao lưu ngay trước khi xóa), hoặc sao lưu bằng scripts\\backup\\Backup-QuanLyKhoKCN.ps1 rồi chạy lại lệnh trong vòng 1 giờ.";
        var path = BackupStatusService.StatusFilePath(configuration, contentRoot);
        string json;
        try
        {
            if (!File.Exists(path)) return (null, $"Chưa có bản sao lưu nào (không thấy {path}). {howTo}");
            json = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, $"Không đọc được {path}: {exception.Message} {howTo}");
        }
        var now = DateTimeOffset.Now;
        var status = BackupStatusService.Evaluate(json, now);
        if (status.State == BackupState.Unreadable) return (null, $"Tệp trạng thái sao lưu {path} bị hỏng. {howTo}");
        if (status.State == BackupState.Failed) return (null, $"Lần sao lưu gần nhất bị lỗi ({status.Message ?? "không rõ lỗi"}). {howTo}");
        if (status.LastSuccess is not { } success || now - success > BackupMaxAge || success - now > TimeSpan.FromMinutes(5))
        {
            var when = status.LastSuccess is { } time ? "lúc " + time.ToLocalTime().ToString("HH:mm dd/MM/yyyy", Vietnamese) : "không rõ thời điểm";
            return (null, $"Bản sao lưu thành công gần nhất {when}, không nằm trong 1 giờ qua. {howTo}");
        }
        if (string.IsNullOrWhiteSpace(status.Folder)) return (null, $"Tệp trạng thái sao lưu không ghi thư mục sao lưu. {howTo}");
        var manifest = Path.Combine(status.Folder, "manifest.json");
        if (!File.Exists(manifest)) return (null, $"Không thấy manifest.json trong thư mục sao lưu {status.Folder}. {howTo}");
        string? backedUp;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifest));
            backedUp = document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("database", out var value)
                && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return (null, $"Không đọc được {manifest}: {exception.Message} {howTo}");
        }
        if (!string.Equals(backedUp, database, StringComparison.OrdinalIgnoreCase))
            return (null, $"Bản sao lưu gần nhất ({status.Folder}) là của database {backedUp ?? "không rõ"}, không phải {database}. {howTo}");
        if (!File.Exists(Path.Combine(status.Folder, database + ".bak")))
            return (null, $"Thư mục sao lưu {status.Folder} thiếu tệp {database}.bak. {howTo}");
        return (status.Folder, null);
    }

    /// <summary>
    /// Thiếu quyền này thì sys.dm_exec_sessions chỉ trả về phiên của chính lệnh, nên bước kiểm tra kết nối khác luôn "đạt".
    /// SQL Server 2022 dùng quyền VIEW SERVER PERFORMANCE STATE (nằm trong VIEW SERVER STATE); bản cũ không có tên quyền này và trả về NULL.
    /// </summary>
    private static async Task<bool> CanSeeSessionsAsync(ApplicationDbContext db)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT CASE WHEN HAS_PERMS_BY_NAME(NULL, NULL, N'VIEW SERVER STATE') = 1
                OR HAS_PERMS_BY_NAME(NULL, NULL, N'VIEW SERVER PERFORMANCE STATE') = 1 THEN 1 ELSE 0 END;
            """;
        return await command.ExecuteScalarAsync() is 1;
    }

    /// <summary>Kết nối khác đang dùng database này (web, SSMS...), trừ chính lệnh này.</summary>
    private static async Task<List<string>> OtherSessionsAsync(ApplicationDbContext db)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT COALESCE(NULLIF(program_name, N''), N'không rõ chương trình') + N', ' + login_name
            FROM sys.dm_exec_sessions WHERE database_id = DB_ID() AND session_id <> @@SPID AND is_user_process = 1;
            """;
        var sessions = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) sessions.Add(reader.GetString(0));
        return sessions;
    }

    private static async Task<long> CountAsync(ApplicationDbContext db, string sql)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private static string QuoteName(string name) => "[" + name.Replace("]", "]]", StringComparison.Ordinal) + "]";
    private static string Quote(ITable table) => (table.Schema is null ? "" : QuoteName(table.Schema) + ".") + QuoteName(table.Name);
    private static string Number(long value) => value.ToString("N0", Vietnamese);
}
