namespace PaymentService.Application.DTOs.Requests;

public record TripSettlementRequest(
    string TripId,
    string RiderId,
    string DriverId,
    decimal TotalFare,
    string Currency = "VND",
    string? IdempotencyKey = null);
