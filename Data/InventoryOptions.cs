namespace QuanLyKhoKCN.Data;

public sealed class InventoryOptions
{
    public const string SectionName = "Inventory";
    public const string MovingWeightedAverage = "MovingWeightedAverage";
    public string ValuationMethod { get; set; } = MovingWeightedAverage;
}
