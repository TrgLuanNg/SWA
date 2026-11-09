using Microsoft.AspNetCore.Mvc;
using MatchingService.Application.DTOs;
using MatchingService.Application.Interfaces;
using MatchingService.Application.Services;
using MatchingService.Infrastructure.Routing;
namespace MatchingService.API;

[ApiController]
[Route("api/matching")]
public class MatchingController(MatchingEngine engine, IDriverRepository repository, OsrmRoutingService routing) : ControllerBase
{
    [HttpPost("match")]
    public async Task<IActionResult> Match(MatchRequestDto request, CancellationToken ct) => Ok(await engine.MatchAsync(request, ct));
    [HttpPost("drivers/location")]
    public async Task<IActionResult> Update(DriverLocationUpdateDto request, CancellationToken ct) => Ok(await engine.UpdateAsync(request, ct));
    [HttpPost("drivers/availability")]
    public async Task<IActionResult> Availability(SetAvailabilityDto request, CancellationToken ct) =>
        await repository.SetAvailabilityAsync(request.DriverId, request.IsAvailable, ct)
            ? Ok(new { success = true, driver_id = request.DriverId, is_available = request.IsAvailable })
            : NotFound(new { error = "Driver not found" });
    [HttpGet("drivers/{id}")]
    public async Task<IActionResult> Driver(string id, CancellationToken ct)
    {
        var driver = await repository.GetAsync(id, ct);
        return driver == null ? NotFound(new { error = "Driver not found" }) : Ok(driver);
    }
    [HttpGet("drivers")]
    public async Task<IActionResult> Drivers([FromQuery] double? lat, [FromQuery] double? lng,
        [FromQuery(Name = "radius_km")] double radius = 5, [FromQuery] string? tier = null, CancellationToken ct = default)
    {
        if (lat.HasValue != lng.HasValue || lat is < -90 or > 90 || lng is < -180 or > 180 || !double.IsFinite(radius) || radius <= 0
            || lat.HasValue && !double.IsFinite(lat.Value) || lng.HasValue && !double.IsFinite(lng.Value))
            return BadRequest(new { error = "Invalid coordinates or radius" });
        var drivers = await engine.ListAsync(lat, lng, radius, tier, ct);
        return Ok(new { total = drivers.Count, drivers });
    }
    [HttpPost("routing/shortest-path")]
    public async Task<IActionResult> Route(ShortestPathRequestDto request, CancellationToken ct)
    {
        var route = await routing.RouteAsync(request, ct);
        return route == null ? StatusCode(503, new { success = false, message = "Routing service unavailable" }) : Ok(route);
    }
    [HttpGet("routing/route")]
    public Task<IActionResult> RouteGet([FromQuery(Name = "from_lat")] double fromLat, [FromQuery(Name = "from_lng")] double fromLng,
        [FromQuery(Name = "to_lat")] double toLat, [FromQuery(Name = "to_lng")] double toLng, CancellationToken ct)
    {
        var request = new ShortestPathRequestDto(fromLat, fromLng, toLat, toLng);
        return TryValidateModel(request) ? Route(request, ct) : Task.FromResult<IActionResult>(ValidationProblem(ModelState));
    }
}
