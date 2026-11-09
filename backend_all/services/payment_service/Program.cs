using Microsoft.EntityFrameworkCore;
using PaymentService.Infrastructure.Persistence;
using PaymentService.Application.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

var pgConnection = builder.Configuration.GetConnectionString("PostgresConnection") 
    ?? Environment.GetEnvironmentVariable("POSTGRES_CONNECTION");

builder.Services.AddDbContext<PaymentDbContext>(options =>
{
    if (!string.IsNullOrEmpty(pgConnection))
    {
        options.UseNpgsql(pgConnection)
               .UseSnakeCaseNamingConvention();
    }
    else
    {
        options.UseInMemoryDatabase("swa_payment_db");
    }
});

builder.Services.AddScoped<LedgerService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
    });
});

var app = builder.Build();

// Seed initial default accounts
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
    db.Database.EnsureCreated();
    db.SeedDefaults();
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
    service = "payment_service",
    model = "double-entry-ledger",
    timestamp = DateTime.UtcNow
}));

app.Run();
