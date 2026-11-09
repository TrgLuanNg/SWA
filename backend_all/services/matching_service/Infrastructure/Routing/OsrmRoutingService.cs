using System.Globalization;
using System.Text.Json;
using MatchingService.Application.DTOs;
namespace MatchingService.Infrastructure.Routing;

public class OsrmRoutingService(HttpClient http, IConfiguration config, ILogger<OsrmRoutingService> logger)
{
    public async Task<ShortestPathResponseDto?> RouteAsync(ShortestPathRequestDto req, CancellationToken ct)
    {
        var urls = new[] { config["OSRM_URL"] ?? "http://localhost:5001", config["OSRM_FALLBACK_URL"] ?? "https://router.project-osrm.org" };
        foreach (var url in urls.Where(u => !string.IsNullOrWhiteSpace(u)).Distinct())
        {
            try
            {
                var path = string.Create(CultureInfo.InvariantCulture,
                    $"{url.TrimEnd('/')}/route/v1/driving/{req.FromLng},{req.FromLat};{req.ToLng},{req.ToLat}?overview=full&geometries=geojson");
                using var response = await http.GetAsync(path, ct);
                if (!response.IsSuccessStatusCode) continue;
                using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                var root = json.RootElement;
                if (root.GetProperty("code").GetString() != "Ok" || root.GetProperty("routes").GetArrayLength() == 0) continue;
                var route = root.GetProperty("routes")[0];
                var points = route.GetProperty("geometry").GetProperty("coordinates").EnumerateArray()
                    .Select(p => new[] { p[1].GetDouble(), p[0].GetDouble() }).ToArray();
                if (points.Length == 0) continue;
                return new(true, Math.Max(0.1, Math.Round(route.GetProperty("distance").GetDouble() / 1000, 1)),
                    (int)route.GetProperty("duration").GetDouble(), points, points.Length);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException || ex is OperationCanceledException && !ct.IsCancellationRequested)
            { logger.LogWarning(ex, "OSRM request failed for {Url}", url); }
        }
        return null;
    }
}
