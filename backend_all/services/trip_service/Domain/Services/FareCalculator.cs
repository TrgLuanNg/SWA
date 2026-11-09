namespace TripService.Domain.Services;

public record VehicleTierInfo(
    string Id,
    string Name,
    string Capacity,
    decimal BaseFare,
    decimal PerKmRate,
    int EtaMins,
    string Icon
);

public static class FareCalculator
{
    private static readonly List<VehicleTierInfo> AvailableTiers =
    [
        new("STANDARD_BIKE", "SWA Moto", "1 Rider", 15000m, 6000m, 3, ""),
        new("COMFORT_CAR", "SWA Car 4-Seat", "4 Riders", 25000m, 11000m, 5, ""),
        new("PREMIUM_XL", "SWA Premium 7-Seat", "7 Riders", 35000m, 15000m, 7, "")
    ];

    public static IReadOnlyList<VehicleTierInfo> GetVehicleTiers() => AvailableTiers;

    public static (decimal EstimatedFare, double DistanceKm, int DurationMins) Calculate(
        double pickupLat, double pickupLng, double dropoffLat, double dropoffLng, string vehicleTier)
    {
        // Haversine distance
        const double earthRadiusKm = 6371.0;
        double dLat = (dropoffLat - pickupLat) * Math.PI / 180.0;
        double dLon = (dropoffLng - pickupLng) * Math.PI / 180.0;

        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(pickupLat * Math.PI / 180.0) * Math.Cos(dropoffLat * Math.PI / 180.0) *
                   Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        double distanceKm = Math.Round(earthRadiusKm * c, 2);
        if (distanceKm < 0.5) distanceKm = 0.5;

        int durationMins = (int)Math.Ceiling((distanceKm / 25.0) * 60.0) + 3; // buffer

        var tier = AvailableTiers.FirstOrDefault(t => t.Id.Equals(vehicleTier, StringComparison.OrdinalIgnoreCase))
                   ?? AvailableTiers[0];
        decimal baseFare = tier.BaseFare;
        decimal perKmRate = tier.PerKmRate;

        decimal totalFare = baseFare + (decimal)distanceKm * perKmRate;
        // Round to nearest 1,000 VND
        totalFare = Math.Ceiling(totalFare / 1000m) * 1000m;

        return (totalFare, distanceKm, durationMins);
    }
}
