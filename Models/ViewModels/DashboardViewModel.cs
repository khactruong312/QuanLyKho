using QuanLyKhoKCN.Models.Entities;
using QuanLyKhoKCN.Security;

namespace QuanLyKhoKCN.Models.ViewModels;

public enum DashboardPeriod { Today, Week, Month, Custom }

public sealed class DashboardViewModel
{
    public int ProductCount { get; init; }
    public int TotalProductCount { get; init; }
    public int NewProductCount { get; init; }
    public int StockedProductCount { get; init; }
    public decimal StockValue { get; init; }
    public int LowStockCount { get; init; }
    public int OutOfStockCount { get; init; }
    public IReadOnlyList<WarehouseStockCount> StockedByWarehouse { get; init; } = [];

    // Phiếu trong kỳ đang chọn: đã xác nhận tính theo ngày xác nhận, nháp tính theo ngày tạo.
    public DashboardPeriod Period { get; init; }
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int ReceiptCount { get; init; }
    public int ReceiptDraftCount { get; init; }
    public decimal ReceiptValue { get; init; }
    public int IssueCount { get; init; }
    public int IssueDraftCount { get; init; }
    public decimal IssueValue { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string RoleLabel { get; init; } = string.Empty;
    /// <summary>Số liệu kho (người xem được tồn kho hoặc báo cáo). Người khác thấy việc cần làm và yêu cầu cấp phát của mình.</summary>
    public bool CanViewWarehouseMetrics { get; init; }
    /// <summary>Vai trò và quyền của người xem, để chỉ hiện liên kết tới trang người đó mở được.</summary>
    public UserAccess? Access { get; init; }
    public bool IsAdmin => Access?.IsAdmin == true;
    public bool Can(string permission) => Access?.Has(permission) == true;
    public bool Allows(string policy) => Access?.Allows(policy) == true;
    /// <summary>Khung Việc cần làm: người xem số liệu kho, hoặc người có việc phải duyệt, xuất hàng, xác nhận phiếu.</summary>
    public bool ShowTasks => CanViewWarehouseMetrics || Access?.HasAny(AppPermissions.ApproveSupplies, AppPermissions.IssueSupplies,
        AppPermissions.ApproveCounts, AppPermissions.Receipts, AppPermissions.Issues) == true;
    public IReadOnlyList<LowStockItemViewModel> LowStockItems { get; init; } = [];

    // Mở rộng giao diện Enterprise WMS
    public bool IsDatabaseConnected { get; init; } = true;
    public IReadOnlyList<MonthlyTurnoverViewModel> MonthlyTurnovers { get; init; } = [];
    public WarehouseOccupancyViewModel Occupancy { get; init; } = new();
    public IReadOnlyList<DetailedLowStockItemViewModel> DetailedLowStockItems { get; init; } = [];
    public IReadOnlyList<ActivityTimelineViewModel> RecentActivities { get; init; } = [];
    /// <summary>Vài yêu cầu cấp phát gần nhất của chính người xem (trang chủ của Nhân viên).</summary>
    public IReadOnlyList<DashboardRequest> MyRequests { get; init; } = [];
}

public sealed record DashboardRequest(int Id, string Code, TrangThaiYeuCau Status, DateTimeOffset CreatedAt, int Lines);

public sealed class LowStockItemViewModel
{
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal Minimum { get; init; }
}

public sealed class DetailedLowStockItemViewModel
{
    public int ProductId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string LocationName { get; init; } = string.Empty;
    public decimal CurrentQuantity { get; init; }
    public decimal MinimumQuantity { get; init; }
    public decimal DeficitQuantity => MinimumQuantity > CurrentQuantity ? MinimumQuantity - CurrentQuantity : 0m;
    public string SupplierName { get; init; } = string.Empty;
    public string UnitName { get; init; } = string.Empty;
    public string StatusText => CurrentQuantity <= 0m ? "Hết hàng" : "Dưới tối thiểu";
    public string StatusColor => CurrentQuantity <= 0m ? "danger" : "warning";
}

public sealed class MonthlyTurnoverViewModel
{
    public string MonthLabel { get; init; } = string.Empty;
    public decimal ImportValue { get; init; }
    public decimal ExportValue { get; init; }
    public int ImportCount { get; init; }
    public int ExportCount { get; init; }
}

/// <summary>Mức sử dụng tính theo số vị trí có hàng; hệ thống chưa lưu dung tích m³.</summary>
public sealed class WarehouseOccupancyViewModel
{
    public int UsedLocations { get; init; }
    public int TotalLocations { get; init; }
    public int WarehouseCount { get; init; }
    public decimal Percentage => TotalLocations == 0 ? 0m : UsedLocations * 100m / TotalLocations;
    public IReadOnlyList<WarehouseZoneViewModel> Zones { get; init; } = [];
}

public sealed class WarehouseZoneViewModel
{
    public string Name { get; init; } = string.Empty;
    public int Used { get; init; }
    public int Total { get; init; }
    public int Free => Total - Used;
    public decimal Percentage => Total == 0 ? 0m : Used * 100m / Total;
}

public sealed record WarehouseStockCount(string Code, int Products);

public sealed class ActivityTimelineViewModel
{
    public long Id { get; init; }
    public string ActivityType { get; init; } = string.Empty;
    public string ActivityTypeKey { get; init; } = string.Empty;
    public string DocumentCode { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public DateTimeOffset Timestamp { get; init; }
    public string ActorName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool Succeeded { get; init; } = true;
    public string Icon { get; init; } = "info";
    public string BadgeColor { get; init; } = "primary";
    /// <summary>Trang của đối tượng (phiếu, sản phẩm...) nếu còn tồn tại; null thì mục nhật ký không có liên kết.</summary>
    public (string Controller, string Action, string? Kind, string Key)? Link { get; init; }
}
