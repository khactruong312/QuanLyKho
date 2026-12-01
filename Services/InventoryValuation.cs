using System.Numerics;

namespace QuanLyKhoKCN.Services;

/// <summary>Tính bằng số nguyên có scale để khớp decimal SQL, không qua double.</summary>
public static class InventoryValuation
{
    public const decimal QuantityLimit = 1_000_000_000_000_000m;
    public const decimal PriceLimit = 100_000_000_000_000m;
    public const decimal MoneyLimit = 1_000_000_000_000_000_000_000_000m;
    public static decimal Money(decimal quantity, decimal price)
    {
        var units = Round(new BigInteger(quantity * 1000m) * new BigInteger(price * 10000m), 1000);
        if (units < 0 || units >= BigInteger.Pow(10, 28)) throw new OverflowException("Giá trị vượt giới hạn lưu trữ.");
        return (decimal)units / 10000m;
    }
    public static decimal Average(decimal previousValue, decimal receiptValue, decimal newQuantity)
    {
        var units = Round((new BigInteger(previousValue * 10000m) + new BigInteger(receiptValue * 10000m)) * 1000,
            new BigInteger(newQuantity * 1000m));
        if (units < 0 || units >= BigInteger.Pow(10, 18)) throw new OverflowException("Giá vốn vượt giới hạn lưu trữ.");
        return (decimal)units / 10000m;
    }
    private static BigInteger Round(BigInteger numerator, BigInteger denominator)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        return remainder * 2 >= denominator ? quotient + 1 : quotient;
    }
}
