namespace QuanLyKhoKCN.Models.ViewModels;

/// <summary>Một lỗi trong tệp: trang tính, số dòng Excel, tên cột (nếu có) và nội dung lỗi.</summary>
public sealed record ImportIssue(string Sheet, int Row, string? Column, string Message);
public sealed record ImportNewItem(string Code, string Name);
public sealed record ImportProductPreview(int Row, string Code, string Name, string Unit, string Category);
public sealed record ImportWarehouseTotal(string Warehouse, int Lines, decimal Quantity, decimal Value);

public sealed class DataImportPreview
{
    public const int MaxIssuesShown = 300;
    public Guid? Token { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string FileHash { get; init; } = string.Empty;
    public int ProductRows { get; init; }
    public int NewProducts { get; init; }
    public IReadOnlyList<string> ExistingProducts { get; init; } = [];
    public IReadOnlyList<ImportNewItem> NewCategories { get; init; } = [];
    public IReadOnlyList<ImportNewItem> NewUnits { get; init; } = [];
    public IReadOnlyList<ImportProductPreview> SampleProducts { get; init; } = [];
    public int OpeningLines { get; init; }
    public IReadOnlyList<ImportWarehouseTotal> OpeningByWarehouse { get; init; } = [];
    public IReadOnlyList<ImportIssue> Issues { get; init; } = [];
    public int IssueCount { get; init; }
    public bool HasWork => NewProducts > 0 || OpeningLines > 0;
    public bool CanImport => IssueCount == 0 && HasWork && Token.HasValue;
}

public sealed record DataImportResult(int Categories, int Units, int Products, int OpeningLines, IReadOnlyList<(int Id, string Code, string Warehouse)> Receipts);
