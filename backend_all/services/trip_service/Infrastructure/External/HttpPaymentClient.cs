namespace TripService.Infrastructure.External;

using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using TripService.Application.Common.Interfaces;

public class HttpPaymentClient : IPaymentClient
{
    private readonly HttpClient _http;
    private readonly ILogger<HttpPaymentClient> _logger;

    public HttpPaymentClient(HttpClient http, ILogger<HttpPaymentClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task SettleTripAsync(Guid tripId, string riderId, string driverId, decimal totalFare, CancellationToken cancellationToken = default)
    {
        try
        {
            var paymentUrl = Environment.GetEnvironmentVariable("PAYMENT_SERVICE_URL") ?? "http://localhost:5300";
            var settlementPayload = new
            {
                tripId = tripId.ToString(),
                riderId = riderId,
                driverId = driverId,
                totalFare = totalFare,
                currency = "VND",
                idempotencyKey = $"trip-settle-{tripId}"
            };

            await _http.PostAsJsonAsync($"{paymentUrl}/api/payments/settle-trip", settlementPayload, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Payment settlement notification warning: {Message}", ex.Message);
        }
    }
}
