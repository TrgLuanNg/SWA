namespace TripService.Application.Common.Interfaces;

public interface IMatchingClient
{
    Task TriggerMatchingAsync(Guid tripId, double pickupLat, double pickupLng, string vehicleTier, CancellationToken cancellationToken = default);
}
