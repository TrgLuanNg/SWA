using Microsoft.AspNetCore.Mvc;
using PaymentService.Application.Common.Interfaces;
using PaymentService.Application.DTOs.Requests;

namespace PaymentService.Controllers;

[ApiController]
[Route("api/payments")]
public class PaymentsController(ILedgerService ledgerService) : ControllerBase
{
    [HttpPost("settle-trip")]
    public async Task<IActionResult> SettleTrip([FromBody] TripSettlementRequest request, CancellationToken cancellationToken)
    {
        var entry = await ledgerService.SettleTripAsync(request, cancellationToken);
        return Ok(new
        {
            success = true,
            message = "Trip settled with balanced double-entry postings",
            journalEntryId = entry.Id,
            referenceId = entry.ReferenceId,
            description = entry.Description,
            createdAt = entry.CreatedAt
        });
    }

    [HttpPost("wallet/topup")]
    public async Task<IActionResult> TopUpWallet([FromBody] WalletTopUpRequest request, CancellationToken cancellationToken)
    {
        var entry = await ledgerService.TopUpWalletAsync(request, cancellationToken);
        return Ok(new
        {
            success = true,
            message = "Wallet topped up successfully",
            journalEntryId = entry.Id,
            amount = request.Amount,
            userId = request.UserId
        });
    }

    [HttpGet("drivers/{driverId}/balance")]
    public async Task<IActionResult> GetDriverBalance(string driverId, CancellationToken cancellationToken)
    {
        var balance = await ledgerService.GetDriverEarningsAsync(driverId, cancellationToken);
        return Ok(new { driverId, balance, currency = "VND" });
    }

    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts(CancellationToken cancellationToken) =>
        Ok(await ledgerService.GetAccountsAsync(cancellationToken));

    [HttpGet("ledger")]
    public async Task<IActionResult> GetLedger([FromQuery] int limit = 50, CancellationToken cancellationToken = default) =>
        Ok(await ledgerService.GetRecentJournalEntriesAsync(limit, cancellationToken));
}
