using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using QuanLyKhoKCN.Models.ViewModels;

namespace QuanLyKhoKCN.Infrastructure;

/// <summary>Nhận số thập phân dấu chấm hoặc phẩy, không nhận dấu phân cách hàng nghìn.</summary>
public sealed class DecimalInputBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var input = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (input == ValueProviderResult.None) return Task.CompletedTask;
        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, input);
        var text = input.FirstValue?.Trim().Replace(',', '.');
        if (string.IsNullOrEmpty(text) && bindingContext.ModelMetadata.IsReferenceOrNullableType)
        {
            bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }
        var scale = bindingContext.ModelMetadata.ValidatorMetadata.OfType<DecimalValueAttribute>().FirstOrDefault()?.Scale ?? 28;
        var separator = text?.IndexOf('.') ?? -1;
        var excessScale = separator >= 0 && text!.Length - separator - 1 > scale;
        if (!excessScale && decimal.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value))
            bindingContext.Result = ModelBindingResult.Success(value);
        else
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Vui lòng nhập số hợp lệ, dùng dấu chấm hoặc phẩy cho phần thập phân và không dùng dấu phân cách hàng nghìn.");
        return Task.CompletedTask;
    }
}
