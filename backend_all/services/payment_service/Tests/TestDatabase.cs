using Microsoft.EntityFrameworkCore;
using Npgsql;
using PaymentService.Infrastructure;

namespace PaymentService.PostgresTests;

/// <summary>
/// Creates a uniquely named, disposable PostgreSQL database on a loopback-only
/// test server. It never touches databases that do not carry the test prefix.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private const string Prefix = "swa_payment_test_";
    private const string AdminDatabase = "postgres";
    private readonly NpgsqlConnectionStringBuilder _adminBuilder;

    public TestDatabase()
    {
        var adminConnectionString = Environment.GetEnvironmentVariable("PAYMENT_TEST_POSTGRES_ADMIN");
        if (string.IsNullOrWhiteSpace(adminConnectionString))
            throw new InvalidOperationException(
                "PAYMENT_TEST_POSTGRES_ADMIN must point at the local disposable PostgreSQL admin database.");

        _adminBuilder = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = AdminDatabase,
            Pooling = false,
            Timeout = 15,
            CommandTimeout = 30
        };
        EnsureLoopback(_adminBuilder);
        Name = Prefix + Guid.NewGuid().ToString("N");

        using var connection = new NpgsqlConnection(_adminBuilder.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE \"{Name}\"";
        command.ExecuteNonQuery();

        ConnectionString = new NpgsqlConnectionStringBuilder(adminConnectionString)
        {
            Database = Name,
            Pooling = false,
            Timeout = 15,
            CommandTimeout = 30
        }.ConnectionString;
    }

    public string Name { get; }
    public string ConnectionString { get; }

    public DbContextOptions<PaymentDbContext> CreateOptions() =>
        new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

    public async Task InitializeAsync()
    {
        await using var db = new PaymentDbContext(CreateOptions());
        await db.Database.EnsureCreatedAsync();
        await db.SeedDefaultsAsync();
    }

    public async ValueTask DisposeAsync()
    {
        EnsureLoopback(_adminBuilder);
        if (!Name.StartsWith(Prefix, StringComparison.Ordinal) || Name.Length != Prefix.Length + 32)
            throw new InvalidOperationException($"Refusing to drop unexpected database name '{Name}'.");

        NpgsqlConnection.ClearAllPools();
        await using var connection = new NpgsqlConnection(_adminBuilder.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)";
        await command.ExecuteNonQueryAsync();
    }

    private static void EnsureLoopback(NpgsqlConnectionStringBuilder builder)
    {
        var hosts = (builder.Host ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (hosts.Length == 0 || hosts.Any(host => !IsLoopback(host)))
            throw new InvalidOperationException(
                "PAYMENT_TEST_POSTGRES_ADMIN must target a loopback PostgreSQL host (127.0.0.1, localhost, or ::1).");
    }

    private static bool IsLoopback(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        host is "127.0.0.1" or "::1" or "[::1]";
}
