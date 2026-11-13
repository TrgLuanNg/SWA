namespace TripService.Domain;

public static class TripStatus
{
    public const string Requested = "REQUESTED";
    public const string Searching = "SEARCHING";
    public const string Accepted = "ACCEPTED";
    public const string ArrivedAtPickup = "ARRIVED_AT_PICKUP";
    public const string InTransit = "IN_TRANSIT";
    public const string Completed = "COMPLETED";
    public const string Cancelled = "CANCELLED";

    public static readonly HashSet<string> AllStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        Requested, Searching, Accepted, ArrivedAtPickup, InTransit, Completed, Cancelled
    };

    public static bool CanTransition(string current, string target)
    {
        return (current.ToUpperInvariant(), target.ToUpperInvariant()) switch
        {
            (Requested, Searching) => true,
            (Requested, Cancelled) => true,
            (Searching, Accepted) => true,
            (Searching, Cancelled) => true,
            (Accepted, ArrivedAtPickup) => true,
            (Accepted, InTransit) => true,
            (Accepted, Completed) => true,
            (Accepted, Cancelled) => true,
            (ArrivedAtPickup, InTransit) => true,
            (ArrivedAtPickup, Completed) => true,
            (ArrivedAtPickup, Cancelled) => true,
            (InTransit, Completed) => true,
            (InTransit, Cancelled) => true,
            _ => false
        };
    }
}

public class Trip
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string RiderId { get; set; } = string.Empty;
    public string? DriverId { get; set; }
    public string Status { get; set; } = TripStatus.Requested;
    
    public double PickupLat { get; set; }
    public double PickupLng { get; set; }
    public string PickupAddress { get; set; } = string.Empty;
    
    public double DropoffLat { get; set; }
    public double DropoffLng { get; set; }
    public string DropoffAddress { get; set; } = string.Empty;
    
    public string VehicleTier { get; set; } = "STANDARD_BIKE";
    public decimal EstimatedFare { get; set; }
    public decimal? FinalFare { get; set; }
    
    public double DistanceKm { get; set; }
    public int DurationMins { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    
    public int Version { get; set; } = 1; // Optimistic locking

    public static Trip Create(
        string riderId,
        double pickupLat,
        double pickupLng,
        string pickupAddress,
        double dropoffLat,
        double dropoffLng,
        string dropoffAddress,
        string vehicleTier,
        decimal estimatedFare,
        double distanceKm,
        int durationMins)
    {
        return new Trip
        {
            RiderId = riderId,
            PickupLat = pickupLat,
            PickupLng = pickupLng,
            PickupAddress = pickupAddress,
            DropoffLat = dropoffLat,
            DropoffLng = dropoffLng,
            DropoffAddress = dropoffAddress,
            VehicleTier = vehicleTier.ToUpperInvariant(),
            EstimatedFare = estimatedFare,
            DistanceKm = distanceKm,
            DurationMins = durationMins,
            Status = TripStatus.Searching,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Version = 1
        };
    }

    public TripEvent Accept(string driverId)
    {
        if (Status != TripStatus.Searching && Status != TripStatus.Requested)
        {
            throw new InvalidOperationException($"Cannot accept trip in status '{Status}'");
        }

        var prevStatus = Status;
        DriverId = driverId;
        Status = TripStatus.Accepted;
        UpdatedAt = DateTime.UtcNow;
        Version++;

        return new TripEvent
        {
            TripId = Id,
            PreviousStatus = prevStatus,
            NewStatus = TripStatus.Accepted,
            ActorId = driverId,
            Reason = "Driver accepted offer",
            CreatedAt = DateTime.UtcNow
        };
    }

    public TripEvent UpdateStatus(string targetStatus, string actorId, string? reason = null)
    {
        var normalizedTarget = targetStatus.Trim().ToUpperInvariant();
        if (!TripStatus.CanTransition(Status, normalizedTarget))
        {
            throw new InvalidOperationException($"Invalid transition from '{Status}' to '{targetStatus}'");
        }

        var prevStatus = Status;
        Status = normalizedTarget;
        UpdatedAt = DateTime.UtcNow;
        Version++;

        if (normalizedTarget == TripStatus.Completed)
        {
            FinalFare = EstimatedFare;
        }

        return new TripEvent
        {
            TripId = Id,
            PreviousStatus = prevStatus,
            NewStatus = normalizedTarget,
            ActorId = actorId,
            Reason = reason,
            CreatedAt = DateTime.UtcNow
        };
    }
}

public class TripEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TripId { get; set; }
    public string? PreviousStatus { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
