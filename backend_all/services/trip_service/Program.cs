using Microsoft.EntityFrameworkCore;
using TripService.Infrastructure.Persistence;
using TripService.Application.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();
builder.Services.AddHttpClient();

// SQL Server is required; fail explicitly instead of silently losing data in memory.
var sqlConnection = Environment.GetEnvironmentVariable("SQLSERVER_CONNECTION")
    ?? builder.Configuration.GetConnectionString("SqlServerConnection");
if (string.IsNullOrWhiteSpace(sqlConnection))
    throw new InvalidOperationException("Configure SQLSERVER_CONNECTION or ConnectionStrings:SqlServerConnection for Trip Service.");

builder.Services.AddDbContext<TripDbContext>(options =>
    options.UseSqlServer(sqlConnection, sql => sql.EnableRetryOnFailure())
           .UseSnakeCaseNamingConvention());

builder.Services.AddScoped<TripManager>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

// Create the dedicated SQL Server database and schema on first startup.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TripDbContext>();
    await db.Database.EnsureCreatedAsync();
}

app.UseCors("AllowAll");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.MapGet("/health", async (TripDbContext db, CancellationToken ct) =>
{
    var connected = await db.Database.CanConnectAsync(ct);
    return Results.Json(new
    {
        status = connected ? "healthy" : "unhealthy",
        service = "trip_service",
        persistence = "sqlserver",
        timestamp = DateTime.UtcNow
    }, statusCode: connected ? 200 : 503);
});

app.Run();
