using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using QuanLyKhoKCN.Models.ViewModels;

namespace QuanLyKhoKCN.Infrastructure;

/// <summary>
/// Nhận số thập phân dấu chấm hoặc phẩy, không nhận dấu phân cách hàng nghìn.
/// Dấu chấm có đúng 3 chữ số phía sau ("1.500") không rõ là 1500 hay 1,5 nên báo lỗi, giống khi nhập Excel.
/// </summary>
public sealed partial class DecimalInputBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var input = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (input == ValueProviderResult.None) return Task.CompletedTask;
        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, input);
        var raw = input.FirstValue?.Trim();
        if (string.IsNullOrEmpty(raw) && bindingContext.ModelMetadata.IsReferenceOrNullableType)
        {
            bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }
        if (AmbiguousMessage(raw) is { } ambiguous)
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, ambiguous);
            return Task.CompletedTask;
        }
        var text = raw?.Replace(',', '.');
        var scale = bindingContext.ModelMetadata.ValidatorMetadata.OfType<DecimalValueAttribute>().FirstOrDefault()?.Scale ?? 28;
        var separator = text?.IndexOf('.') ?? -1;
        var excessScale = separator >= 0 && text!.Length - separator - 1 > scale;
        if (!excessScale && decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value))
            bindingContext.Result = ModelBindingResult.Success(value);
        else
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Vui lòng nhập số hợp lệ, dùng dấu phẩy cho phần thập phân (2,5) và không dùng dấu phân cách hàng nghìn.");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Thông báo cho số kiểu "1.500" (dấu chấm, đúng 3 chữ số phía sau); null nếu không phải kiểu đó.
    /// Ví dụ: "1.500" → gõ 1500 hoặc 1,5; "25.000" → gõ 25000 hoặc 25.
    /// </summary>
    public static string? AmbiguousMessage(string? text)
    {
        var match = text is null ? Match.Empty : AmbiguousPattern().Match(text);
        if (!match.Success) return null;
        var whole = match.Groups[1].Value;
        var fraction = match.Groups[2].Value.TrimEnd('0');
        var plain = (whole + match.Groups[2].Value).TrimStart('0');
        var asDecimal = fraction.Length == 0 ? whole : whole + "," + fraction;
        return $"Không rõ “{text}” là {(plain.Length == 0 ? "0" : plain)} hay {asDecimal}. Gõ số liền không có dấu chấm ngăn hàng nghìn, số lẻ dùng dấu phẩy.";
    }

    [GeneratedRegex(@"^(\d+)\.(\d{3})$")]
    private static partial Regex AmbiguousPattern();
}
