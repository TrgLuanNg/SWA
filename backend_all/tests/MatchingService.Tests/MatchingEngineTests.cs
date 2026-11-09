using MatchingService.Application.DTOs;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Domain.Entities;
using MatchingService.Domain.Strategies;
using Xunit;
namespace MatchingService.Tests;
public class MatchingEngineTests
{
    [Fact]
    public async Task MatchFiltersRadiusTierAvailabilityAndLimitsCandidates()
    {
        var repo = new MemoryDrivers(); var engine = new MatchingEngine(repo); var ct = CancellationToken.None;
        await engine.UpdateAsync(new("near", 10.776, 106.701), ct);
        await engine.UpdateAsync(new("across-cells", 10.800, 106.701), ct);
        await engine.UpdateAsync(new("far", 11.776, 106.701), ct);
        await engine.UpdateAsync(new("car", 10.776, 106.701, VehicleTier: "COMFORT_CAR"), ct);
        await engine.UpdateAsync(new("offline", 10.776, 106.701, IsAvailable: false), ct);
        var result = await engine.MatchAsync(new("trip", 10.776, 106.701, "standard_bike"), ct);
        Assert.True(result.Success); Assert.Equal("near", result.SelectedDriverId);
        Assert.Equal(new[] { "near", "across-cells" }, result.Candidates.Select(d => d.DriverId));
        Assert.Single((await engine.MatchAsync(new("trip", 10.776, 106.701, "STANDARD_BIKE", MaxCandidates: 1), ct)).Candidates);
        Assert.False((await engine.MatchAsync(new("trip", 0, 0, "STANDARD_BIKE"), ct)).Success);
    }
    [Fact]
    public async Task TelemetryPreservesProfileAndAvailabilityAndMovesDriver()
    {
        var repo = new MemoryDrivers(); var engine = new MatchingEngine(repo); var ct = CancellationToken.None;
        await engine.UpdateAsync(new("driver", 10.776, 106.701, DriverName: "Driver", VehicleTier: "COMFORT_CAR", Rating: 4.7), ct);
        Assert.True(await repo.SetAvailabilityAsync("driver", false, ct));
        var updated = await engine.UpdateAsync(new("driver", 11, 107), ct);
        Assert.False(updated.IsAvailable); Assert.Equal("Driver", updated.DriverName);
        Assert.Equal("COMFORT_CAR", updated.VehicleTier); Assert.Equal(4.7, updated.Rating);
        Assert.Equal(GeoDistance.Geohash(11, 107), updated.GeohashBucket);
        Assert.Empty(await engine.ListAsync(null, null, 5, null, ct));
        Assert.False(await repo.SetAvailabilityAsync("missing", true, ct));
    }
    [Fact]
    public async Task NearbyListingExcludesStaleDrivers()
    {
        var repo = new MemoryDrivers(); var engine = new MatchingEngine(repo); var ct = CancellationToken.None;
        await repo.UpdateAsync(new DriverLocation { DriverId = "stale", UpdatedAt = 0 }, ct);
        await engine.UpdateAsync(new("fresh", 0, 0), ct);
        Assert.Equal("fresh", Assert.Single(await engine.ListAsync(0, 0, 5, null, ct)).DriverId);
    }
    private class MemoryDrivers : IDriverRepository
    {
        private readonly Dictionary<string, DriverLocation> data = new();
        public Task<DriverLocation?> GetAsync(string id, CancellationToken ct) => Task.FromResult(data.GetValueOrDefault(id));
        public Task<DriverLocation> UpdateAsync(DriverLocation d, CancellationToken ct) { data[d.DriverId] = d; return Task.FromResult(d); }
        public Task<bool> SetAvailabilityAsync(string id, bool available, CancellationToken ct) {
            if (!data.TryGetValue(id, out var d)) return Task.FromResult(false);
            data[id] = d with { IsAvailable = available }; return Task.FromResult(true);
        }
        public Task<List<DriverLocation>> ListAvailableAsync(string? tier, long? since, CancellationToken ct) =>
            Task.FromResult(data.Values.Where(d => d.IsAvailable && (tier == null || d.VehicleTier.Equals(tier, StringComparison.OrdinalIgnoreCase))
                && (since == null || d.UpdatedAt >= since)).ToList());
    }
}
