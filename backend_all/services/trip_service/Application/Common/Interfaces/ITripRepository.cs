namespace TripService.Application.Common.Interfaces;

using TripService.Domain;

public interface ITripRepository
{
    Task<Trip?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Trip>> GetActiveTripsAsync(CancellationToken cancellationToken = default);
    Task AddTripAsync(Trip trip, CancellationToken cancellationToken = default);
    Task AddTripEventAsync(TripEvent tripEvent, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
