using System.ComponentModel.DataAnnotations;

namespace QuanLyKhoKCN.Models.ViewModels;

public sealed class ReorderFilter
{
    [StringLength(200)] public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public int? SupplierId { get; set; }
    public int Page { get; set; } = 1;
}

/// <summary>
/// Một sản phẩm cần đặt thêm. Dự kiến còn = tồn hiện tại − số đã duyệt cấp nhưng chưa xuất + số trên phiếu nhập nháp.
/// Cần đặt khi dự kiến còn ≤ điểm đặt hàng lại, hoặc dưới tồn tối thiểu.
/// </summary>
public sealed class ReorderRow
{
    public int ProductId { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Unit { get; init; } = "";
    public decimal Stock { get; init; }
    /// <summary>Đã duyệt trong yêu cầu cấp phát nhưng chưa xuất.</summary>
    public decimal Reserved { get; init; }
    /// <summary>Đang nằm trên phiếu nhập nháp (chưa xác nhận).</summary>
    public decimal Incoming { get; init; }
    public decimal Projected => Stock - Reserved + Incoming;
    public decimal Minimum { get; init; }
    public decimal? ReorderPoint { get; init; }
    public decimal? Maximum { get; init; }
    /// <summary>Mức bắt đầu đặt hàng: lớn hơn giữa điểm đặt hàng lại và tồn tối thiểu.</summary>
    public decimal Threshold { get; init; }
    public decimal Suggested { get; init; }
    /// <summary>Gợi ý chỉ đưa về mức đặt hàng vì sản phẩm chưa có tồn tối đa.</summary>
    public bool NoMaximum { get; init; }
    public int? SupplierId { get; init; }
    public string? Supplier { get; init; }
    public string? SupplierSource { get; init; }
    public decimal? Price { get; init; }
    public string? PriceSource { get; init; }
    public DateTimeOffset? LastReceiptAt { get; init; }
    public decimal? EstimatedCost { get; init; }
}

public sealed class ReorderList
{
    public ReorderFilter Filter { get; init; } = new();
    public IReadOnlyList<ChoiceItem> Categories { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Suppliers { get; init; } = [];
    public PageResult<ReorderRow> Results { get; init; } = new();
    public decimal EstimatedTotal { get; init; }
    public int MissingPrice { get; init; }
    public int MissingSupplier { get; init; }
}
