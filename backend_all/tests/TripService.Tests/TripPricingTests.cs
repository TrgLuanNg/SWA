using Xunit;
using TripService.Application.Services;

namespace TripService.Tests;

public class TripPricingTests
{
    [Fact]
    public void CalculateFare_ReturnsMinimumDistanceAndPositiveFare()
    {
        var estimate = TripManager.CalculateFare(
            10.7769,
            106.7009,
            10.7769,
            106.7009,
            "STANDARD_BIKE");

        Assert.Equal(0.5, estimate.DistanceKm);
        Assert.True(estimate.EstimatedFare > 0);
    }
}
