namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Số liệu một sản phẩm tại một kho trong tháng. Xuất là số dương (đã đổi dấu), giống báo cáo nhập–xuất–tồn.</summary>
public sealed record MonthCloseRow(int ProductId, string Code, string Name, string Unit, int WarehouseId, string Warehouse,
    decimal OpeningQuantity, decimal OpeningValue, decimal ReceivedQuantity, decimal ReceivedValue, decimal IssuedQuantity, decimal IssuedValue,
    decimal AdjustedQuantity, decimal AdjustedValue, decimal TransferredQuantity, decimal TransferredValue, decimal ClosingQuantity, decimal ClosingValue,
    // Thêm sau: bản chốt lưu trước khi có trả hàng không có các số này và đọc ra là 0.
    decimal DepartmentReturnedQuantity = 0, decimal DepartmentReturnedValue = 0, decimal SupplierReturnedQuantity = 0, decimal SupplierReturnedValue = 0);

/// <summary>Kết quả đối chiếu số liệu hiện tại với bản đã chốt. <see cref="Examples"/>: vài dòng lệch đầu tiên (mã sản phẩm, kho).</summary>
public sealed record MonthCloseCheck(int Mismatches, IReadOnlyList<string> Examples)
{
    public bool Matches => Mismatches == 0;
}

public sealed class MonthCloseItem
{
    public DateOnly Month { get; init; }
    /// <summary>Tháng đã kết thúc (chốt được).</summary>
    public bool Ended { get; init; }
    public bool Closed { get; init; }
    public string? ClosedBy { get; init; }
    public DateTimeOffset? ClosedAt { get; init; }
    public int Rows { get; init; }
    public decimal Received { get; init; }
    public decimal Issued { get; init; }
    public decimal Closing { get; init; }
    public MonthCloseCheck? Check { get; init; }
}

public sealed class MonthCloseList
{
    public IReadOnlyList<MonthCloseItem> Months { get; init; } = [];
    public DateOnly ThisMonth { get; init; }
    /// <summary>Tháng có biến động kho đầu tiên (giờ Việt Nam); null khi chưa có lịch sử kho nào.</summary>
    public DateOnly? FirstActivity { get; init; }
}

/// <summary>Bản đã chốt của một tháng, kèm kết quả đối chiếu với số liệu hiện tại.</summary>
public sealed class MonthCloseDetails
{
    public DateOnly Month { get; init; }
    public string ClosedBy { get; init; } = "";
    public DateTimeOffset ClosedAt { get; init; }
    public IReadOnlyList<MonthCloseRow> Rows { get; init; } = [];
    public MonthCloseCheck Check { get; init; } = new(0, []);
}

/// <summary>Tình trạng chốt sổ của một tháng, để báo cáo nhập–xuất–tồn ghi rõ.</summary>
public sealed record MonthCloseStatus(DateOnly Month, string ClosedBy, DateTimeOffset ClosedAt, MonthCloseCheck Check);
