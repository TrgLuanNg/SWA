namespace TripService.Infrastructure.External;

using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using TripService.Application.Common.Interfaces;

public class HttpMatchingClient : IMatchingClient
{
    private readonly HttpClient _http;
    private readonly ILogger<HttpMatchingClient> _logger;

    public HttpMatchingClient(HttpClient http, ILogger<HttpMatchingClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task TriggerMatchingAsync(Guid tripId, double pickupLat, double pickupLng, string vehicleTier, CancellationToken cancellationToken = default)
    {
        try
        {
            var matchPayload = new
            {
                trip_id = tripId.ToString(),
                pickup_lat = pickupLat,
                pickup_lng = pickupLng,
                vehicle_tier = vehicleTier,
                search_radius_km = 5.0,
                max_candidates = 5
            };

            var matchingUrl = Environment.GetEnvironmentVariable("MATCHING_SERVICE_URL") ?? "http://localhost:5200";
            var response = await _http.PostAsJsonAsync($"{matchingUrl}/api/matching/match", matchPayload, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogInformation("Matching Service responded for trip {TripId}: {Content}", tripId, content);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Matching service notification warning: {Message}", ex.Message);
        }
    }
}
