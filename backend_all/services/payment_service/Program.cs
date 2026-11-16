using PaymentService.Application.Common.Interfaces;
using PaymentService.Application.Services;
using PaymentService.ExceptionHandling;
using PaymentService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();
builder.Services.AddExceptionHandler<PaymentExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddScoped<ILedgerService, LedgerService>();
builder.Services.AddPaymentInfrastructure(builder.Configuration);
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();
await app.Services.InitializePaymentDatabaseAsync();

app.UseExceptionHandler();
app.UseCors("AllowAll");
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.MapGet("/health", () => Results.Ok(new
{
    status = "healthy",
    service = "payment_service",
    model = "double-entry-ledger",
    timestamp = DateTime.UtcNow
}));

app.Run();

public partial class Program;
