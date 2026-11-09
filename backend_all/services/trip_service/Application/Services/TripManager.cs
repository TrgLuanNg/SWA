using Microsoft.EntityFrameworkCore;
using TripService.Domain.Entities;
using TripService.Application.DTOs;
using TripService.Infrastructure.Persistence;
using System.Text.Json;

namespace TripService.Application.Services;

public class TripManager
{
    private readonly TripDbContext _db;
    private readonly HttpClient _http;
    private readonly ILogger<TripManager> _logger;

    public TripManager(TripDbContext db, HttpClient http, ILogger<TripManager> logger)
    {
        _db = db;
        _http = http;
        _logger = logger;
    }

    public static List<VehicleTierDto> GetVehicleTiers() =>
    [
        new("STANDARD_BIKE", "SWA Moto", "1 Rider", 15000m, 6000m, 3, ""),
        new("COMFORT_CAR", "SWA Car 4-Seat", "4 Riders", 25000m, 11000m, 5, ""),
        new("PREMIUM_XL", "SWA Premium 7-Seat", "7 Riders", 35000m, 15000m, 7, "")
    ];

    public static FareEstimateDto CalculateFare(double pickupLat, double pickupLng, double dropoffLat, double dropoffLng, string vehicleTier)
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

        var tier = GetVehicleTiers().FirstOrDefault(t => t.Id.Equals(vehicleTier, StringComparison.OrdinalIgnoreCase))
                   ?? GetVehicleTiers()[0];
        decimal baseFare = tier.BaseFare;
        decimal perKmRate = tier.PerKmRate;

        decimal totalFare = baseFare + (decimal)distanceKm * perKmRate;
        // Round to nearest 1,000 VND
        totalFare = Math.Ceiling(totalFare / 1000m) * 1000m;

        return new FareEstimateDto(vehicleTier, totalFare, distanceKm, durationMins);
    }

    public async Task<TripResponseDto> CreateTripAsync(CreateTripRequestDto req)
    {
        var fare = CalculateFare(req.PickupLat, req.PickupLng, req.DropoffLat, req.DropoffLng, req.VehicleTier);

        var trip = new Trip
        {
            RiderId = req.RiderId,
            PickupLat = req.PickupLat,
            PickupLng = req.PickupLng,
            PickupAddress = req.PickupAddress,
            DropoffLat = req.DropoffLat,
            DropoffLng = req.DropoffLng,
            DropoffAddress = req.DropoffAddress,
            VehicleTier = req.VehicleTier.ToUpperInvariant(),
            EstimatedFare = fare.EstimatedFare,
            DistanceKm = fare.DistanceKm,
            DurationMins = fare.DurationMins,
            Status = TripStatus.Searching,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _db.Trips.Add(trip);
        await _db.SaveChangesAsync();

        _db.TripEvents.Add(new TripEvent
        {
            TripId = trip.Id,
            PreviousStatus = null,
            NewStatus = TripStatus.Searching,
            ActorId = req.RiderId,
            Reason = "Trip requested by rider"
        });
        await _db.SaveChangesAsync();

        // Asynchronously query Matching Service in background or dispatch
        await TriggerMatchingAsync(trip.Id, trip.PickupLat, trip.PickupLng, trip.VehicleTier);

        return ToDto(trip);
    }

    private async Task TriggerMatchingAsync(Guid tripId, double pickupLat, double pickupLng, string vehicleTier)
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
            var response = await _http.PostAsJsonAsync($"{matchingUrl}/api/matching/match", matchPayload);
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                _logger.LogInformation("Matching Service responded for trip {TripId}: {Content}", tripId, content);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Matching service notification warning: {Message}", ex.Message);
        }
    }

    public async Task<TripResponseDto?> AcceptTripAsync(Guid tripId, string driverId)
    {
        var trip = await _db.Trips.FirstOrDefaultAsync(t => t.Id == tripId);
        if (trip == null) return null;

        if (trip.Status != TripStatus.Searching && trip.Status != TripStatus.Requested)
        {
            throw new InvalidOperationException($"Cannot accept trip in status '{trip.Status}'");
        }

        trip.DriverId = driverId;
        trip.Status = TripStatus.Accepted;
        trip.UpdatedAt = DateTime.UtcNow;
        trip.Version++;

        _db.TripEvents.Add(new TripEvent
        {
            TripId = trip.Id,
            PreviousStatus = TripStatus.Searching,
            NewStatus = TripStatus.Accepted,
            ActorId = driverId,
            Reason = "Driver accepted offer"
        });

        await _db.SaveChangesAsync();
        return ToDto(trip);
    }

    public async Task<TripResponseDto?> UpdateStatusAsync(Guid tripId, UpdateTripStatusDto req)
    {
        var trip = await _db.Trips.FirstOrDefaultAsync(t => t.Id == tripId);
        if (trip == null) return null;

        if (!TripStatus.CanTransition(trip.Status, req.TargetStatus))
        {
            throw new InvalidOperationException($"Invalid transition from '{trip.Status}' to '{req.TargetStatus}'");
        }

        var prevStatus = trip.Status;
        trip.Status = req.TargetStatus;
        trip.UpdatedAt = DateTime.UtcNow;
        trip.Version++;

        if (req.TargetStatus == TripStatus.Completed)
        {
            trip.FinalFare = trip.EstimatedFare;
        }

        _db.TripEvents.Add(new TripEvent
        {
            TripId = trip.Id,
            PreviousStatus = prevStatus,
            NewStatus = req.TargetStatus,
            ActorId = req.ActorId,
            Reason = req.Reason
        });

        await _db.SaveChangesAsync();

        // If completed, trigger settlement with Payment Service
        if (req.TargetStatus == TripStatus.Completed)
        {
            await NotifyPaymentServiceAsync(trip);
        }

        return ToDto(trip);
    }

    private async Task NotifyPaymentServiceAsync(Trip trip)
    {
        try
        {
            var paymentUrl = Environment.GetEnvironmentVariable("PAYMENT_SERVICE_URL") ?? "http://localhost:5300";
            var settlementPayload = new
            {
                tripId = trip.Id.ToString(),
                riderId = trip.RiderId,
                driverId = trip.DriverId ?? "UNKNOWN_DRIVER",
                totalFare = trip.FinalFare ?? trip.EstimatedFare,
                currency = "VND",
                idempotencyKey = $"trip-settle-{trip.Id}"
            };

            await _http.PostAsJsonAsync($"{paymentUrl}/api/payments/settle-trip", settlementPayload);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Payment settlement notification warning: {Message}", ex.Message);
        }
    }

    public async Task<TripResponseDto?> GetTripAsync(Guid id)
    {
        var trip = await _db.Trips.FirstOrDefaultAsync(t => t.Id == id);
        return trip != null ? ToDto(trip) : null;
    }

    public async Task<List<TripResponseDto>> GetActiveTripsAsync()
    {
        var trips = await _db.Trips
            .Where(t => t.Status != TripStatus.Completed && t.Status != TripStatus.Cancelled)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync();

        return trips.Select(ToDto).ToList();
    }

    private static TripResponseDto ToDto(Trip t) => new(
        t.Id,
        t.RiderId,
        t.DriverId,
        t.Status,
        t.PickupLat,
        t.PickupLng,
        t.PickupAddress,
        t.DropoffLat,
        t.DropoffLng,
        t.DropoffAddress,
        t.VehicleTier,
        t.EstimatedFare,
        t.FinalFare,
        t.DistanceKm,
        t.DurationMins,
        t.CreatedAt,
        t.UpdatedAt
    );
}
