using QuanLyKhoKCN.Models.Entities;

namespace QuanLyKhoKCN.Models.ViewModels;

public sealed class StockCardFilter
{
    public int? ProductId { get; set; }
    public int? WarehouseId { get; set; }
    public int? LocationId { get; set; }
    /// <summary>Chỉ ẩn bớt dòng. Tồn đầu/cuối kỳ và cột tồn sau luôn tính đủ mọi loại.</summary>
    public LoaiBienDongKho? Type { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
}
public sealed class StockCardRow
{
    public long Id { get; init; }
    public DateTimeOffset At { get; init; }
    public LoaiBienDongKho Type { get; init; }
    public bool FromRequest { get; init; }
    public int DocumentId { get; init; }
    public string Code { get; init; } = "";
    public string Warehouse { get; init; } = "";
    public string Location { get; init; } = "";
    public string Actor { get; init; } = "";
    public string Reason { get; init; } = "";
    public decimal Change { get; init; }
    public decimal ValueChange { get; init; }
    /// <summary>Tồn và giá trị sau biến động, cộng dồn trong phạm vi kho/vị trí đang xem.</summary>
    public decimal Balance { get; set; }
    public decimal ValueBalance { get; set; }

    public string Label => Type switch
    {
        LoaiBienDongKho.NhapKho => "Nhập kho",
        LoaiBienDongKho.XuatKho => FromRequest ? "Xuất theo yêu cầu" : "Xuất kho",
        LoaiBienDongKho.KiemKe => Change > 0 ? "Kiểm kê thừa" : "Kiểm kê thiếu",
        LoaiBienDongKho.HuyNhapKho => "Hủy phiếu nhập",
        LoaiBienDongKho.HuyXuatKho => "Hủy phiếu xuất",
        LoaiBienDongKho.ChuyenDi => "Chuyển đi",
        LoaiBienDongKho.ChuyenDen => "Chuyển đến",
        LoaiBienDongKho.TraLaiTuBoPhan => "Bộ phận trả lại",
        LoaiBienDongKho.TraNhaCungCap => "Trả nhà cung cấp",
        LoaiBienDongKho.HuyTraLaiTuBoPhan => "Hủy phiếu bộ phận trả",
        LoaiBienDongKho.HuyTraNhaCungCap => "Hủy phiếu trả NCC",
        _ => "Không xác định"
    };
    public string Controller => Type switch
    {
        LoaiBienDongKho.NhapKho or LoaiBienDongKho.HuyNhapKho => "Receipts",
        LoaiBienDongKho.XuatKho or LoaiBienDongKho.HuyXuatKho => "Issues",
        LoaiBienDongKho.ChuyenDi or LoaiBienDongKho.ChuyenDen => "Transfers",
        LoaiBienDongKho.TraLaiTuBoPhan or LoaiBienDongKho.TraNhaCungCap or LoaiBienDongKho.HuyTraLaiTuBoPhan or LoaiBienDongKho.HuyTraNhaCungCap => "Returns",
        _ => "StockCounts"
    };
    /// <summary>Tên các loại cho bộ lọc, theo thứ tự hiển thị.</summary>
    public static readonly IReadOnlyList<(LoaiBienDongKho Type, string Name)> Types =
    [
        (LoaiBienDongKho.NhapKho, "Nhập kho"), (LoaiBienDongKho.XuatKho, "Xuất kho"), (LoaiBienDongKho.KiemKe, "Kiểm kê"),
        (LoaiBienDongKho.ChuyenDi, "Chuyển đi"), (LoaiBienDongKho.ChuyenDen, "Chuyển đến"),
        (LoaiBienDongKho.HuyNhapKho, "Hủy phiếu nhập"), (LoaiBienDongKho.HuyXuatKho, "Hủy phiếu xuất"),
        (LoaiBienDongKho.TraLaiTuBoPhan, "Bộ phận trả lại"), (LoaiBienDongKho.TraNhaCungCap, "Trả nhà cung cấp"),
        (LoaiBienDongKho.HuyTraLaiTuBoPhan, "Hủy phiếu bộ phận trả"), (LoaiBienDongKho.HuyTraNhaCungCap, "Hủy phiếu trả NCC")
    ];
}
public sealed record StockCardAmount(decimal Quantity, decimal Value)
{
    public static readonly StockCardAmount Zero = new(0, 0);
    public static StockCardAmount operator +(StockCardAmount left, StockCardAmount right) => new(left.Quantity + right.Quantity, left.Value + right.Value);
}
public sealed class StockCardSummary
{
    public StockCardAmount Opening { get; init; } = StockCardAmount.Zero;
    public StockCardAmount Received { get; init; } = StockCardAmount.Zero;
    /// <summary>Số âm.</summary>
    public StockCardAmount Issued { get; init; } = StockCardAmount.Zero;
    public StockCardAmount CountUp { get; init; } = StockCardAmount.Zero;
    /// <summary>Số âm.</summary>
    public StockCardAmount CountDown { get; init; } = StockCardAmount.Zero;
    public StockCardAmount TransferIn { get; init; } = StockCardAmount.Zero;
    /// <summary>Số âm.</summary>
    public StockCardAmount TransferOut { get; init; } = StockCardAmount.Zero;
    /// <summary>Hủy phiếu xuất đã xác nhận: hàng trở lại kho.</summary>
    public StockCardAmount CancelledIssues { get; init; } = StockCardAmount.Zero;
    /// <summary>Số âm. Hủy phiếu nhập đã xác nhận: bớt số đã nhập.</summary>
    public StockCardAmount CancelledReceipts { get; init; } = StockCardAmount.Zero;
    /// <summary>Bộ phận trả lại vật tư thừa: hàng vào kho.</summary>
    public StockCardAmount DepartmentReturns { get; init; } = StockCardAmount.Zero;
    /// <summary>Số âm. Hủy phiếu bộ phận trả lại.</summary>
    public StockCardAmount CancelledDepartmentReturns { get; init; } = StockCardAmount.Zero;
    /// <summary>Số âm. Trả nhà cung cấp: hàng ra khỏi kho.</summary>
    public StockCardAmount SupplierReturns { get; init; } = StockCardAmount.Zero;
    /// <summary>Hủy phiếu trả nhà cung cấp: hàng trở lại kho.</summary>
    public StockCardAmount CancelledSupplierReturns { get; init; } = StockCardAmount.Zero;
    public StockCardAmount Increase => Received + CountUp + TransferIn + CancelledIssues + DepartmentReturns + CancelledSupplierReturns;
    public StockCardAmount Decrease => Issued + CountDown + TransferOut + CancelledReceipts + SupplierReturns + CancelledDepartmentReturns;
    public StockCardAmount Closing => Opening + Increase + Decrease;
}
public sealed record StockCardProduct(int Id, string Code, string Name, string Unit);
public sealed class StockCardPage
{
    public StockCardFilter Filter { get; init; } = new();
    public IReadOnlyList<ChoiceItem> Products { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public IReadOnlyList<WarehouseLocationChoice> Locations { get; init; } = [];
    /// <summary>null khi chưa chọn sản phẩm.</summary>
    public StockCardProduct? Product { get; init; }
    public StockCardSummary Summary { get; init; } = new();
    public PageResult<StockCardRow> Results { get; init; } = new();
    /// <summary>Tồn hiện tại trong phạm vi kho/vị trí, không phụ thuộc ngày.</summary>
    public decimal CurrentStock { get; init; }
    /// <summary>Tổng mọi biến động trong cùng phạm vi; phải bằng <see cref="CurrentStock"/>.</summary>
    public decimal HistoryStock { get; init; }
}
public sealed record StockCardExport(StockCardFilter Filter, StockCardProduct Product, StockCardSummary Summary, IReadOnlyList<StockCardRow> Rows, bool TooMany);
