namespace TripService.Application.DTOs;

public record CreateTripRequestDto(
    string RiderId,
    double PickupLat,
    double PickupLng,
    string PickupAddress,
    double DropoffLat,
    double DropoffLng,
    string DropoffAddress,
    string VehicleTier = "STANDARD_BIKE"
);

public record EstimateFareRequestDto(
    double PickupLat,
    double PickupLng,
    double DropoffLat,
    double DropoffLng,
    string VehicleTier = "STANDARD_BIKE"
);

public record VehicleTierDto(
    string Id,
    string Name,
    string Capacity,
    decimal BaseFare,
    decimal PerKmRate,
    int EtaMins,
    string Icon
);

public record FareEstimateDto(
    string VehicleTier,
    decimal EstimatedFare,
    double DistanceKm,
    int DurationMins,
    string Currency = "VND"
);

public record AcceptTripDto(
    string DriverId
);

public record UpdateTripStatusDto(
    string TargetStatus,
    string ActorId,
    string? Reason = null
);

public record TripResponseDto(
    Guid Id,
    string RiderId,
    string? DriverId,
    string Status,
    double PickupLat,
    double PickupLng,
    string PickupAddress,
    double DropoffLat,
    double DropoffLng,
    string DropoffAddress,
    string VehicleTier,
    decimal EstimatedFare,
    decimal? FinalFare,
    double DistanceKm,
    int DurationMins,
    DateTime CreatedAt,
    DateTime UpdatedAt
);
