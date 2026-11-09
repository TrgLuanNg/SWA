using MatchingService.Application.Interfaces;
using MatchingService.Domain.Entities;
using MongoDB.Driver;
namespace MatchingService.Infrastructure.Persistence;

public class MongoDriverRepository(IMongoDatabase database) : IDriverRepository
{
    private readonly IMongoCollection<DriverLocation> drivers = database.GetCollection<DriverLocation>("driver_locations");
    public Task<DriverLocation?> GetAsync(string id, CancellationToken ct) =>
        drivers.Find(d => d.DriverId == id).FirstOrDefaultAsync(ct)!;
    public async Task<DriverLocation> UpdateAsync(DriverLocation d, CancellationToken ct)
    {
        await drivers.ReplaceOneAsync(x => x.DriverId == d.DriverId, d, new ReplaceOptions { IsUpsert = true }, ct);
        return d;
    }
    public async Task<bool> SetAvailabilityAsync(string id, bool available, CancellationToken ct)
    {
        var result = await drivers.UpdateOneAsync(d => d.DriverId == id,
            Builders<DriverLocation>.Update.Set(d => d.IsAvailable, available)
                .Set(d => d.UpdatedAt, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), cancellationToken: ct);
        return result.MatchedCount > 0;
    }
    public Task<List<DriverLocation>> ListAvailableAsync(string? tier, long? updatedSince, CancellationToken ct)
    {
        var f = Builders<DriverLocation>.Filter;
        var filter = f.Eq(d => d.IsAvailable, true);
        if (tier != null) filter &= f.Eq(d => d.VehicleTier, tier.ToUpperInvariant());
        if (updatedSince != null) filter &= f.Gte(d => d.UpdatedAt, updatedSince.Value);
        return drivers.Find(filter).ToListAsync(ct);
    }
}
