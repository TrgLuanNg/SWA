using MatchingService.Application.DTOs;
using MatchingService.Application.Interfaces;
using MatchingService.Domain.Entities;
using MatchingService.Domain.Strategies;
namespace MatchingService.Application.Services;

public class MatchingEngine(IDriverRepository repository)
{
    public async Task<DriverLocation> UpdateAsync(DriverLocationUpdateDto dto, CancellationToken ct)
    {
        var old = await repository.GetAsync(dto.DriverId, ct);
        return await repository.UpdateAsync(new DriverLocation {
            DriverId = dto.DriverId, DriverName = dto.DriverName ?? old?.DriverName,
            LicensePlate = dto.LicensePlate ?? old?.LicensePlate, Lat = dto.Lat, Lng = dto.Lng,
            Bearing = dto.Bearing ?? 0, Speed = dto.Speed ?? 0,
            VehicleTier = (dto.VehicleTier ?? old?.VehicleTier ?? "STANDARD_BIKE").ToUpperInvariant(),
            IsAvailable = dto.IsAvailable ?? old?.IsAvailable ?? true, Rating = dto.Rating ?? old?.Rating ?? 4.9,
            UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), GeohashBucket = GeoDistance.Geohash(dto.Lat, dto.Lng)
        }, ct);
    }
    public async Task<MatchResponseDto> MatchAsync(MatchRequestDto req, CancellationToken ct)
    {
        var drivers = await repository.ListAvailableAsync(req.VehicleTier, null, ct);
        var candidates = drivers.Select(d => new { Driver = d, Distance = GeoDistance.Between(req.PickupLat, req.PickupLng, d.Lat, d.Lng) })
            .Where(x => x.Distance <= req.SearchRadiusKm).OrderBy(x => x.Distance).ThenByDescending(x => x.Driver.Rating)
            .Take(req.MaxCandidates).Select(x => new DriverCandidateDto(x.Driver.DriverId, x.Driver.DriverName,
                x.Driver.LicensePlate, x.Driver.Lat, x.Driver.Lng, Math.Round(x.Distance, 2),
                (int)Math.Max(60, x.Distance / 25 * 3600), x.Driver.Rating, x.Driver.VehicleTier, x.Driver.GeohashBucket)).ToList();
        return new(candidates.Count > 0, candidates.Count > 0 ? $"Found {candidates.Count} matching drivers" : "No available drivers found within radius",
            candidates, candidates.FirstOrDefault()?.DriverId);
    }
    public async Task<List<DriverLocation>> ListAsync(double? lat, double? lng, double radius, string? tier, CancellationToken ct)
    {
        var drivers = await repository.ListAvailableAsync(tier, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 30000, ct);
        return drivers.Where(d => lat == null || lng == null || GeoDistance.Between(lat.Value, lng.Value, d.Lat, d.Lng) <= radius).ToList();
    }
}
