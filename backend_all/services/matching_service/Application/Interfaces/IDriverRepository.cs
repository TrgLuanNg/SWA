using MatchingService.Domain.Entities;
namespace MatchingService.Application.Interfaces;
public interface IDriverRepository
{
    Task<DriverLocation?> GetAsync(string id, CancellationToken ct);
    Task<DriverLocation> UpdateAsync(DriverLocation location, CancellationToken ct);
    Task<bool> SetAvailabilityAsync(string id, bool available, CancellationToken ct);
    Task<List<DriverLocation>> ListAvailableAsync(string? tier, long? updatedSince, CancellationToken ct);
}
