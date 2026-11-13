namespace TripService.Controllers;

using Microsoft.AspNetCore.Mvc;
using TripService.Application.Services;
using TripService.DTOs;

[ApiController]
[Route("api/trips")]
public class TripsController : ControllerBase
{
    private readonly ITripService _tripService;

    public TripsController(ITripService tripService)
    {
        _tripService = tripService;
    }

    [HttpGet("tiers")]
    public ActionResult<List<VehicleTierDto>> GetTiers()
    {
        return Ok(_tripService.GetVehicleTiers());
    }

    [HttpPost("estimate")]
    public ActionResult<FareEstimateDto> EstimateFare([FromBody] EstimateFareRequestDto req)
    {
        var estimate = _tripService.EstimateFare(req);
        return Ok(estimate);
    }

    [HttpPost]
    public async Task<ActionResult<TripResponseDto>> CreateTrip([FromBody] CreateTripRequestDto req)
    {
        if (string.IsNullOrWhiteSpace(req.RiderId))
        {
            return BadRequest(new { error = "RiderId is required" });
        }

        var trip = await _tripService.CreateTripAsync(req);
        return CreatedAtAction(nameof(GetTrip), new { id = trip.Id }, trip);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TripResponseDto>> GetTrip(Guid id)
    {
        var trip = await _tripService.GetTripAsync(id);
        if (trip == null) return NotFound(new { error = "Trip not found" });
        return Ok(trip);
    }

    [HttpGet("active")]
    public async Task<ActionResult<List<TripResponseDto>>> GetActiveTrips()
    {
        var trips = await _tripService.GetActiveTripsAsync();
        return Ok(trips);
    }

    [HttpPost("{id:guid}/accept")]
    public async Task<ActionResult<TripResponseDto>> AcceptTrip(Guid id, [FromBody] AcceptTripDto req)
    {
        try
        {
            var trip = await _tripService.AcceptTripAsync(id, req.DriverId);
            if (trip == null) return NotFound(new { error = "Trip not found" });
            return Ok(trip);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { error = ex.Message });
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
        {
            return Conflict(new { error = "Trip has already been accepted or modified by another driver" });
        }
    }

    [HttpPost("{id:guid}/status")]
    public async Task<ActionResult<TripResponseDto>> UpdateStatus(Guid id, [FromBody] UpdateTripStatusDto req)
    {
        try
        {
            var trip = await _tripService.UpdateStatusAsync(id, req);
            if (trip == null) return NotFound(new { error = "Trip not found" });
            return Ok(trip);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
