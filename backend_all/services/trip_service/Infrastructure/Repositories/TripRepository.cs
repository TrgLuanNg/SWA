namespace TripService.Infrastructure.Repositories;

using Microsoft.EntityFrameworkCore;
using TripService.Application.Common.Interfaces;
using TripService.Domain;
using TripService.Infrastructure;

public class TripRepository : ITripRepository
{
    private readonly TripDbContext _db;

    public TripRepository(TripDbContext db)
    {
        _db = db;
    }

    public async Task<Trip?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _db.Trips.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    public async Task<List<Trip>> GetActiveTripsAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Trips
            .Where(t => t.Status != TripStatus.Completed && t.Status != TripStatus.Cancelled)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AddTripAsync(Trip trip, CancellationToken cancellationToken = default)
    {
        await _db.Trips.AddAsync(trip, cancellationToken);
    }

    public async Task AddTripEventAsync(TripEvent tripEvent, CancellationToken cancellationToken = default)
    {
        await _db.TripEvents.AddAsync(tripEvent, cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _db.SaveChangesAsync(cancellationToken);
    }
}
