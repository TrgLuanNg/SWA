namespace TripService.Application.Services;

using TripService.DTOs;

public interface ITripService
{
    List<VehicleTierDto> GetVehicleTiers();
    FareEstimateDto EstimateFare(EstimateFareRequestDto req);
    Task<TripResponseDto> CreateTripAsync(CreateTripRequestDto req, CancellationToken cancellationToken = default);
    Task<TripResponseDto?> GetTripAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<TripResponseDto>> GetActiveTripsAsync(CancellationToken cancellationToken = default);
    Task<TripResponseDto?> AcceptTripAsync(Guid id, string driverId, CancellationToken cancellationToken = default);
    Task<TripResponseDto?> UpdateStatusAsync(Guid id, UpdateTripStatusDto req, CancellationToken cancellationToken = default);
}
