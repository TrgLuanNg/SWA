namespace TripService.Application.Common.Interfaces;

public interface IPaymentClient
{
    Task SettleTripAsync(Guid tripId, string riderId, string driverId, decimal totalFare, CancellationToken cancellationToken = default);
}
