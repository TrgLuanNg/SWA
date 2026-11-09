namespace TripService.Domain.Entities;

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
        return (current, target) switch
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
