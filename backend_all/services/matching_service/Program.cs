using System.Text.Json;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Domain.Entities;
using MatchingService.Infrastructure.Persistence;
using MatchingService.Infrastructure.Routing;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);
if (string.IsNullOrEmpty(builder.Configuration["ASPNETCORE_URLS"])) builder.WebHost.UseUrls("http://0.0.0.0:5200");
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
BsonClassMap.RegisterClassMap<DriverLocation>(map => { map.AutoMap(); map.MapIdMember(d => d.DriverId); });
var settings = MongoClientSettings.FromConnectionString(builder.Configuration["MONGO_CONNECTION"] ?? "mongodb://localhost:27017");
settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);
builder.Services.AddSingleton<IMongoClient>(new MongoClient(settings));
builder.Services.AddSingleton(sp => sp.GetRequiredService<IMongoClient>().GetDatabase(builder.Configuration["MONGO_DATABASE"] ?? "swa_matching"));
builder.Services.AddSingleton<IDriverRepository, MongoDriverRepository>();
builder.Services.AddScoped<MatchingEngine>();
builder.Services.AddHttpClient<OsrmRoutingService>(c => c.Timeout = TimeSpan.FromSeconds(6));
var app = builder.Build();
app.UseCors();
app.MapControllers();
app.MapGet("/health", async (IMongoDatabase db, CancellationToken ct) => {
    try {
        await db.RunCommandAsync<MongoDB.Bson.BsonDocument>(new MongoDB.Bson.BsonDocument("ping", 1), cancellationToken: ct);
        return Results.Ok(new { status = "healthy", service = "matching_service", persistence = "mongodb", routing_engine = "osrm", timestamp = DateTimeOffset.UtcNow });
    }
    catch (MongoException) { return Results.Json(new { status = "unhealthy", service = "matching_service" }, statusCode: 503); }
});
if (builder.Configuration["SEED_DEMO_DRIVERS"] is "true" or "1") {
    using var scope = app.Services.CreateScope();
    var engine = scope.ServiceProvider.GetRequiredService<MatchingEngine>();
    await engine.UpdateAsync(new("DRV-8411", 10.7765, 106.7010, "Nguyen Van A", "59P1-841.47"), CancellationToken.None);
    await engine.UpdateAsync(new("DRV-8412", 10.7715, 106.6985, "Tran Thi B", "59K2-999.01"), CancellationToken.None);
    await engine.UpdateAsync(new("DRV-8413", 10.7740, 106.7030, "Le Van C", "51H-567.89", VehicleTier: "COMFORT_CAR"), CancellationToken.None);
    await engine.UpdateAsync(new("DRV-8414", 10.7810, 106.6990, "Pham Minh D", "51K-888.99", VehicleTier: "PREMIUM_XL"), CancellationToken.None);
}
app.Run();
