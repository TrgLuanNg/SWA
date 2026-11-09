namespace MatchingService.Domain.Entities;

public record DriverLocation
{
    public required string DriverId { get; init; }
    public string? DriverName { get; init; }
    public string? LicensePlate { get; init; }
    public double Lat { get; init; }
    public double Lng { get; init; }
    public double Bearing { get; init; }
    public double Speed { get; init; }
    public string VehicleTier { get; init; } = "STANDARD_BIKE";
    public bool IsAvailable { get; init; } = true;
    public double Rating { get; init; } = 4.9;
    public long UpdatedAt { get; init; }
    public string GeohashBucket { get; init; } = "";
}
