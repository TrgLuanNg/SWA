namespace TripService.Application.Services;

using Microsoft.Extensions.Logging;
using TripService.Application.Common.Interfaces;
using TripService.Domain;
using TripService.Domain.Services;
using TripService.DTOs;

public class TripAppService : ITripService
{
    private readonly ITripRepository _repository;
    private readonly IMatchingClient _matchingClient;
    private readonly IPaymentClient _paymentClient;
    private readonly ILogger<TripAppService> _logger;

    public TripAppService(
        ITripRepository repository,
        IMatchingClient matchingClient,
        IPaymentClient paymentClient,
        ILogger<TripAppService> logger)
    {
        _repository = repository;
        _matchingClient = matchingClient;
        _paymentClient = paymentClient;
        _logger = logger;
    }

    public List<VehicleTierDto> GetVehicleTiers()
    {
        return FareCalculator.GetVehicleTiers()
            .Select(t => new VehicleTierDto(t.Id, t.Name, t.Capacity, t.BaseFare, t.PerKmRate, t.EtaMins, t.Icon))
            .ToList();
    }

    public FareEstimateDto EstimateFare(EstimateFareRequestDto req)
    {
        var (estimatedFare, distanceKm, durationMins) = FareCalculator.Calculate(
            req.PickupLat, req.PickupLng, req.DropoffLat, req.DropoffLng, req.VehicleTier);

        return new FareEstimateDto(req.VehicleTier, estimatedFare, distanceKm, durationMins);
    }

    public async Task<TripResponseDto> CreateTripAsync(CreateTripRequestDto req, CancellationToken cancellationToken = default)
    {
        var (estimatedFare, distanceKm, durationMins) = FareCalculator.Calculate(
            req.PickupLat, req.PickupLng, req.DropoffLat, req.DropoffLng, req.VehicleTier);

        var trip = Trip.Create(
            req.RiderId,
            req.PickupLat,
            req.PickupLng,
            req.PickupAddress,
            req.DropoffLat,
            req.DropoffLng,
            req.DropoffAddress,
            req.VehicleTier,
            estimatedFare,
            distanceKm,
            durationMins);

        await _repository.AddTripAsync(trip, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        var tripEvent = new TripEvent
        {
            TripId = trip.Id,
            PreviousStatus = null,
            NewStatus = TripStatus.Searching,
            ActorId = req.RiderId,
            Reason = "Trip requested by rider",
            CreatedAt = DateTime.UtcNow
        };

        await _repository.AddTripEventAsync(tripEvent, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        // Asynchronously query Matching Service in background or dispatch
        await _matchingClient.TriggerMatchingAsync(trip.Id, trip.PickupLat, trip.PickupLng, trip.VehicleTier, cancellationToken);

        return ToDto(trip);
    }

    public async Task<TripResponseDto?> GetTripAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var trip = await _repository.GetByIdAsync(id, cancellationToken);
        return trip != null ? ToDto(trip) : null;
    }

    public async Task<List<TripResponseDto>> GetActiveTripsAsync(CancellationToken cancellationToken = default)
    {
        var trips = await _repository.GetActiveTripsAsync(cancellationToken);
        return trips.Select(ToDto).ToList();
    }

    public async Task<TripResponseDto?> AcceptTripAsync(Guid id, string driverId, CancellationToken cancellationToken = default)
    {
        var trip = await _repository.GetByIdAsync(id, cancellationToken);
        if (trip == null) return null;

        var tripEvent = trip.Accept(driverId);
        await _repository.AddTripEventAsync(tripEvent, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        return ToDto(trip);
    }

    public async Task<TripResponseDto?> UpdateStatusAsync(Guid id, UpdateTripStatusDto req, CancellationToken cancellationToken = default)
    {
        var trip = await _repository.GetByIdAsync(id, cancellationToken);
        if (trip == null) return null;

        var tripEvent = trip.UpdateStatus(req.TargetStatus, req.ActorId, req.Reason);
        await _repository.AddTripEventAsync(tripEvent, cancellationToken);
        await _repository.SaveChangesAsync(cancellationToken);

        if (req.TargetStatus == TripStatus.Completed)
        {
            await _paymentClient.SettleTripAsync(
                trip.Id,
                trip.RiderId,
                trip.DriverId ?? "UNKNOWN_DRIVER",
                trip.FinalFare ?? trip.EstimatedFare,
                cancellationToken);
        }

        return ToDto(trip);
    }

    private static TripResponseDto ToDto(Trip t) => new(
        t.Id,
        t.RiderId,
        t.DriverId,
        t.Status,
        t.PickupLat,
        t.PickupLng,
        t.PickupAddress,
        t.DropoffLat,
        t.DropoffLng,
        t.DropoffAddress,
        t.VehicleTier,
        t.EstimatedFare,
        t.FinalFare,
        t.DistanceKm,
        t.DurationMins,
        t.CreatedAt,
        t.UpdatedAt
    );
}
