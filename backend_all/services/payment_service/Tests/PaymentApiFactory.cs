using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PaymentService.PostgresTests;

public sealed class PaymentApiFactory : WebApplicationFactory<Program>
{
    private readonly TestDatabase _database = new();
    private readonly string? _previousConnection;

    public PaymentApiFactory()
    {
        _previousConnection = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");
        Environment.SetEnvironmentVariable("POSTGRES_CONNECTION", _database.ConnectionString);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:PostgresConnection", _database.ConnectionString);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        Environment.SetEnvironmentVariable("POSTGRES_CONNECTION", _previousConnection);
        _database.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
