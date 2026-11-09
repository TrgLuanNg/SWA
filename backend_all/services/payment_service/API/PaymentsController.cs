using Microsoft.AspNetCore.Mvc;
using PaymentService.Application.Services;

namespace PaymentService.API;

[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private readonly LedgerService _ledgerService;

    public PaymentsController(LedgerService ledgerService)
    {
        _ledgerService = ledgerService;
    }

    [HttpPost("settle-trip")]
    public async Task<IActionResult> SettleTrip([FromBody] TripSettlementRequest req)
    {
        try
        {
            var entry = await _ledgerService.SettleTripAsync(req);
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
        catch (Exception ex)
        {
            return BadRequest(new { success = false, error = ex.Message });
        }
    }

    [HttpPost("wallet/topup")]
    public async Task<IActionResult> TopUpWallet([FromBody] WalletTopUpRequest req)
    {
        try
        {
            var entry = await _ledgerService.TopUpWalletAsync(req);
            return Ok(new
            {
                success = true,
                message = "Wallet topped up successfully",
                journalEntryId = entry.Id,
                amount = req.Amount,
                userId = req.UserId
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, error = ex.Message });
        }
    }

    [HttpGet("drivers/{driverId}/balance")]
    public async Task<IActionResult> GetDriverBalance(string driverId)
    {
        var balance = await _ledgerService.GetDriverEarningsAsync(driverId);
        return Ok(new { driverId, balance, currency = "VND" });
    }

    [HttpGet("accounts")]
    public async Task<IActionResult> GetAccounts()
    {
        var accounts = await _ledgerService.GetAccountsAsync();
        return Ok(accounts);
    }

    [HttpGet("ledger")]
    public async Task<IActionResult> GetLedger([FromQuery] int limit = 50)
    {
        var entries = await _ledgerService.GetRecentJournalEntriesAsync(limit);
        return Ok(entries);
    }
}
