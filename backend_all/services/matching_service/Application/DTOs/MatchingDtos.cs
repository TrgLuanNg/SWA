using System.ComponentModel.DataAnnotations;
namespace MatchingService.Application.DTOs;

public record DriverLocationUpdateDto(
    [Required] string DriverId, [Range(-90,90)] double Lat, [Range(-180,180)] double Lng,
    string? DriverName = null, string? LicensePlate = null, double? Bearing = null,
    [Range(0,double.MaxValue)] double? Speed = null, string? VehicleTier = null,
    bool? IsAvailable = null, [Range(0,5)] double? Rating = null);
public record MatchRequestDto(
    [Required] string TripId, [Range(-90,90)] double PickupLat, [Range(-180,180)] double PickupLng,
    [Required] string VehicleTier, [Range(0.001,20000)] double SearchRadiusKm = 5,
    [Range(1,100)] int MaxCandidates = 5);
public record SetAvailabilityDto([Required] string DriverId, bool IsAvailable);
public record DriverCandidateDto(string DriverId, string? DriverName, string? LicensePlate,
    double Lat, double Lng, double DistanceKm, int EstimatedEtaSeconds, double Rating,
    string VehicleTier, string GeohashBucket);
public record MatchResponseDto(bool Success, string Message, IReadOnlyList<DriverCandidateDto> Candidates, string? SelectedDriverId);
public record ShortestPathRequestDto([Range(-90,90)] double FromLat, [Range(-180,180)] double FromLng,
    [Range(-90,90)] double ToLat, [Range(-180,180)] double ToLng);
public record ShortestPathResponseDto(bool Success, double DistanceKm, int DurationSeconds,
    double[][] Polyline, int NodeCount);
