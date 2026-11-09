using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PaymentService.Application.Common.Interfaces;
using PaymentService.Infrastructure.Repositories;

namespace PaymentService.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("PostgresConnection") ?? configuration["POSTGRES_CONNECTION"];
        services.AddDbContext<PaymentDbContext>(options =>
        {
            if (!string.IsNullOrWhiteSpace(connection))
                options.UseNpgsql(connection).UseSnakeCaseNamingConvention();
            else
                options.UseInMemoryDatabase("swa_payment_db");
        });
        services.AddScoped<ILedgerRepository, LedgerRepository>();
        return services;
    }

    public static async Task InitializePaymentDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        await db.Database.EnsureCreatedAsync(cancellationToken);
        await db.SeedDefaultsAsync(cancellationToken);
    }
}
