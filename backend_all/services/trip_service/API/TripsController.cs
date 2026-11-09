using Microsoft.AspNetCore.Mvc;
using TripService.Application.DTOs;
using TripService.Application.Services;

namespace TripService.API;

[ApiController]
[Route("api/trips")]
public class TripsController : ControllerBase
{
    private readonly TripManager _tripManager;

    public TripsController(TripManager tripManager)
    {
        _tripManager = tripManager;
    }

    [HttpGet("tiers")]
    public ActionResult<List<VehicleTierDto>> GetTiers()
    {
        return Ok(TripManager.GetVehicleTiers());
    }

    [HttpPost("estimate")]
    public ActionResult<FareEstimateDto> EstimateFare([FromBody] EstimateFareRequestDto req)
    {
        var estimate = TripManager.CalculateFare(req.PickupLat, req.PickupLng, req.DropoffLat, req.DropoffLng, req.VehicleTier);
        return Ok(estimate);
    }

    [HttpPost]
    public async Task<ActionResult<TripResponseDto>> CreateTrip([FromBody] CreateTripRequestDto req)
    {
        var trip = await _tripManager.CreateTripAsync(req);
        return CreatedAtAction(nameof(GetTrip), new { id = trip.Id }, trip);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TripResponseDto>> GetTrip(Guid id)
    {
        var trip = await _tripManager.GetTripAsync(id);
        if (trip == null) return NotFound(new { error = "Trip not found" });
        return Ok(trip);
    }

    [HttpGet("active")]
    public async Task<ActionResult<List<TripResponseDto>>> GetActiveTrips()
    {
        var trips = await _tripManager.GetActiveTripsAsync();
        return Ok(trips);
    }

    [HttpPost("{id:guid}/accept")]
    public async Task<ActionResult<TripResponseDto>> AcceptTrip(Guid id, [FromBody] AcceptTripDto req)
    {
        try
        {
            var trip = await _tripManager.AcceptTripAsync(id, req.DriverId);
            if (trip == null) return NotFound(new { error = "Trip not found" });
            return Ok(trip);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
    }

    [HttpPost("{id:guid}/status")]
    public async Task<ActionResult<TripResponseDto>> UpdateStatus(Guid id, [FromBody] UpdateTripStatusDto req)
    {
        try
        {
            var trip = await _tripManager.UpdateStatusAsync(id, req);
            if (trip == null) return NotFound(new { error = "Trip not found" });
            return Ok(trip);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
