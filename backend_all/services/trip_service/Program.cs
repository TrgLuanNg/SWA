using Microsoft.EntityFrameworkCore;
using TripService.Application.Common.Interfaces;
using TripService.Application.Services;
using TripService.Infrastructure;
using TripService.Infrastructure.External;
using TripService.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();
builder.Services.AddHttpClient();

// Database setup: Use PostgreSQL if configured, otherwise use in-memory database
var pgConnection = builder.Configuration.GetConnectionString("PostgresConnection") 
    ?? Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");

builder.Services.AddDbContext<TripDbContext>(options =>
{
    if (!string.IsNullOrEmpty(pgConnection))
    {
        options.UseNpgsql(pgConnection)
               .UseSnakeCaseNamingConvention();
    }
    else
    {
        options.UseInMemoryDatabase("swa_trip_db");
    }
});

// Clean Architecture Dependency Injection
builder.Services.AddScoped<ITripRepository, TripRepository>();
builder.Services.AddHttpClient<IMatchingClient, HttpMatchingClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddHttpClient<IPaymentClient, HttpPaymentClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddScoped<ITripService, TripAppService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

// Ensure DB is initialized (and created if in-memory)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TripDbContext>();
    db.Database.EnsureCreated();
}

app.UseCors("AllowAll");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    service = "trip_service",
    timestamp = DateTime.UtcNow
}));

app.Run();
