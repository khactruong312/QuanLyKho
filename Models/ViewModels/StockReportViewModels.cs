using System.ComponentModel.DataAnnotations;

namespace QuanLyKhoKCN.Models.ViewModels;

public sealed class StockReportFilter
{
    /// <summary>Trống cả hai ngày nghĩa là từ đầu tháng này đến hôm nay (giờ Việt Nam).</summary>
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? WarehouseId { get; set; }
    public int? CategoryId { get; set; }
    [StringLength(200)] public string? Search { get; set; }
    /// <summary>Hiện cả sản phẩm không có tồn và không có thay đổi trong kỳ.</summary>
    public bool ShowEmpty { get; set; }
    public int Page { get; set; } = 1;
}
public sealed class StockReportRow
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Unit { get; init; } = "";
    public StockCardAmount Opening { get; init; } = StockCardAmount.Zero;
    /// <summary>Nhập kho trừ phần của các phiếu nhập bị hủy sau xác nhận trong kỳ; có thể âm.</summary>
    public StockCardAmount Received { get; init; } = StockCardAmount.Zero;
    /// <summary>Số dương: lượng và giá trị đã xuất, trừ phần của các phiếu xuất bị hủy sau xác nhận trong kỳ.</summary>
    public StockCardAmount Issued { get; init; } = StockCardAmount.Zero;
    /// <summary>Kiểm kê thừa trừ kiểm kê thiếu; có thể âm.</summary>
    public StockCardAmount Adjusted { get; init; } = StockCardAmount.Zero;
    /// <summary>Chuyển đến trừ chuyển đi (trong phạm vi kho đang xem); xem mọi kho thì thường bằng 0.</summary>
    public StockCardAmount Transferred { get; init; } = StockCardAmount.Zero;
    /// <summary>Bộ phận trả lại vật tư thừa (vào kho) trừ phần của phiếu trả bị hủy; tính theo giá đã xuất cho bộ phận.</summary>
    public StockCardAmount DepartmentReturned { get; init; } = StockCardAmount.Zero;
    /// <summary>Số dương: hàng trả nhà cung cấp (ra khỏi kho) trừ phần của phiếu trả bị hủy; tính theo giá mua.</summary>
    public StockCardAmount SupplierReturned { get; init; } = StockCardAmount.Zero;
    public StockCardAmount Closing => new(Opening.Quantity + Received.Quantity - Issued.Quantity + Adjusted.Quantity + Transferred.Quantity + DepartmentReturned.Quantity - SupplierReturned.Quantity,
        Opening.Value + Received.Value - Issued.Value + Adjusted.Value + Transferred.Value + DepartmentReturned.Value - SupplierReturned.Value);
}
/// <summary>Chỉ cộng giá trị; không cộng số lượng của các đơn vị tính khác nhau.</summary>
public sealed record StockReportTotals(decimal Opening, decimal Received, decimal Issued, decimal Adjusted, decimal Transferred, decimal Closing,
    decimal DepartmentReturned = 0, decimal SupplierReturned = 0);
public sealed class StockReport
{
    public StockReportFilter Filter { get; init; } = new();
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public DateOnly Today { get; init; }
    public string? Warehouse { get; init; }
    public string? Category { get; init; }
    /// <summary>Mọi dòng của báo cáo, dùng cho bản in và Excel.</summary>
    public IReadOnlyList<StockReportRow> Rows { get; init; } = [];
    public StockReportTotals Totals { get; init; } = new(0, 0, 0, 0, 0, 0);
    /// <summary>Sản phẩm (theo bộ lọc) có tổng lịch sử khác tồn hiện tại, không phụ thuộc kỳ báo cáo.</summary>
    public IReadOnlyList<ChoiceItem> Mismatches { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Categories { get; init; } = [];
    public PageResult<StockReportRow> Results { get; init; } = new();
}
