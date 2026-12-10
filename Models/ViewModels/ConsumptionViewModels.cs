using System.ComponentModel.DataAnnotations;

namespace QuanLyKhoKCN.Models.ViewModels;

public sealed class ConsumptionFilter
{
    /// <summary>Tháng báo cáo dạng yyyy-MM (ô chọn tháng của trình duyệt). Trống = tháng này.</summary>
    [RegularExpression(@"^(20\d{2}|2100)-(0[1-9]|1[0-2])$", ErrorMessage = "Tháng không hợp lệ.")]
    public string? Month { get; set; }
    public int? WarehouseId { get; set; }
    public int? DepartmentId { get; set; }
    public int? CategoryId { get; set; }
}

/// <summary>Một bộ phận: giá trị vật tư đã nhận trong tháng, tháng trước và <see cref="ConsumptionReport.Months"/> tháng gần nhất.</summary>
public sealed record ConsumptionDepartment(int Id, string Code, string Name, int Documents, decimal Value, decimal Previous, IReadOnlyList<decimal> Trend)
{
    public decimal Change => Value - Previous;
}

public sealed record ConsumptionLine(int DepartmentId, string Department, int ProductId, string Code, string Name, string Category, string Unit,
    decimal Quantity, decimal Value, decimal PreviousQuantity, decimal PreviousValue);

public sealed class ConsumptionReport
{
    public ConsumptionFilter Filter { get; init; } = new();
    /// <summary>Ngày đầu của tháng báo cáo.</summary>
    public DateOnly Month { get; init; }
    public DateOnly PreviousMonth => Month.AddMonths(-1);
    /// <summary>Các tháng của bảng xu hướng, cũ trước, tháng báo cáo cuối cùng.</summary>
    public IReadOnlyList<DateOnly> Months { get; init; } = [];
    public IReadOnlyList<ConsumptionDepartment> Departments { get; init; } = [];
    public IReadOnlyList<ConsumptionLine> Lines { get; init; } = [];
    public decimal Total => Departments.Sum(row => row.Value);
    public decimal PreviousTotal => Departments.Sum(row => row.Previous);
    public IReadOnlyList<ChoiceItem> Warehouses { get; init; } = [];
    public IReadOnlyList<ChoiceItem> DepartmentChoices { get; init; } = [];
    public IReadOnlyList<ChoiceItem> Categories { get; init; } = [];
    public string? Warehouse { get; init; }
    public string? Department { get; init; }
    public string? Category { get; init; }
    public DateOnly ThisMonth { get; init; }
}
