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
        _ => "Không xác định"
    };
    public string Controller => Type switch
    { LoaiBienDongKho.NhapKho => "Receipts", LoaiBienDongKho.XuatKho => "Issues", _ => "StockCounts" };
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
    public StockCardAmount Increase => Received + CountUp;
    public StockCardAmount Decrease => Issued + CountDown;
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
