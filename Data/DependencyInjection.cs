using Microsoft.EntityFrameworkCore;

namespace QuanLyKhoKCN.Data;

public static class DependencyInjection
{
    public static IServiceCollection AddWarehouseData(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connection))
        {
            throw new InvalidOperationException("Chưa cấu hình ConnectionStrings:DefaultConnection. Dùng User Secrets trong Development hoặc biến môi trường khi triển khai.");
        }

        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connection));
        services.AddOptions<InventoryOptions>()
            .Bind(configuration.GetSection(InventoryOptions.SectionName))
            .Validate(options => options.ValuationMethod == InventoryOptions.MovingWeightedAverage,
                "Phương pháp định giá hiện được hỗ trợ trong thiết kế là MovingWeightedAverage (bình quân di động).")
            .ValidateOnStart();
        return services;
    }
}
