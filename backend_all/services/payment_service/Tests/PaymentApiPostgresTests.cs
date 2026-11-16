using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using PaymentService.Application.Common.Exceptions;
using PaymentService.Application.DTOs;
using PaymentService.ExceptionHandling;
using Xunit;

namespace PaymentService.PostgresTests;

public class PaymentApiPostgresTests
{
    [Fact]
    public async Task Topup_settlement_replay_and_queries_preserve_the_api_contract()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        var accountsBefore = await client.GetFromJsonAsync<List<AccountDto>>("/api/payments/accounts");

        var topup = await client.PostAsJsonAsync("/api/payments/wallet/topup", new WalletTopUpRequest("rider", 200000, "topup-1"));
        Assert.Equal(HttpStatusCode.OK, topup.StatusCode);
        var topupBody = await topup.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(topupBody.GetProperty("success").GetBoolean());
        Assert.Equal(200000, topupBody.GetProperty("amount").GetDecimal());

        var request = new TripSettlementRequest("trip-1", "rider", "driver-1", 100000);
        var settlement = await client.PostAsJsonAsync("/api/payments/settle-trip", request);
        Assert.Equal(HttpStatusCode.OK, settlement.StatusCode);
        var settlementBody = await settlement.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("trip-1", settlementBody.GetProperty("referenceId").GetString());

        var replay = await client.PostAsJsonAsync("/api/payments/settle-trip", request);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var replayBody = await replay.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(settlementBody.GetProperty("journalEntryId").GetGuid(), replayBody.GetProperty("journalEntryId").GetGuid());

        var accounts = (await client.GetFromJsonAsync<List<AccountDto>>("/api/payments/accounts"))!;
        decimal Delta(string number) => accounts.Single(a => a.AccountNumber == number).Balance - accountsBefore!.Single(a => a.AccountNumber == number).Balance;
        Assert.Equal(200000, Delta("1010"));
        Assert.Equal(100000, Delta("2010"));
        Assert.Equal(80000, Delta("2020"));
        Assert.Equal(20000, Delta("4010"));

        var balance = await client.GetFromJsonAsync<JsonElement>("/api/payments/drivers/driver-1/balance");
        Assert.Equal(80000, balance.GetProperty("balance").GetDecimal());
        var otherDriver = await client.GetFromJsonAsync<JsonElement>("/api/payments/drivers/driver/balance");
        Assert.Equal(0, otherDriver.GetProperty("balance").GetDecimal());

        var ledger = (await client.GetFromJsonAsync<List<JournalEntryDto>>("/api/payments/ledger"))!;
        Assert.Equal(2, ledger.Count);
        Assert.All(ledger, entry =>
        {
            Assert.Equal(entry.Postings.Where(p => p.Direction == "DEBIT").Sum(p => p.Amount),
                entry.Postings.Where(p => p.Direction == "CREDIT").Sum(p => p.Amount));
            Assert.All(entry.Postings, posting => Assert.NotNull(posting.Account));
        });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Invalid_requests_return_400_without_writing_ledger_entries()
    {
        using var factory = new PaymentApiFactory();
        using var client = factory.CreateClient();
        foreach (var request in new[]
        {
            new TripSettlementRequest("trip", "rider", "driver", -1),
            new TripSettlementRequest("trip", "rider", "driver", 100, "USD"),
            new TripSettlementRequest("trip", "rider", "", 100),
            new TripSettlementRequest("trip", "rider", "driver", 1.001m)
        })
        {
            var response = await client.PostAsJsonAsync("/api/payments/settle-trip", request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(error.GetProperty("success").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("error").GetString()));
        }

        foreach (var request in new[]
        {
            new WalletTopUpRequest("rider", 0, "ref"),
            new WalletTopUpRequest("rider", 100, ""),
            new WalletTopUpRequest("rider", 0.001m, "ref")
        })
        {
            var response = await client.PostAsJsonAsync("/api/payments/wallet/topup", request);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/payments/ledger?limit=-1")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<JournalEntryDto>>("/api/payments/ledger"))!);
    }

    [Fact]
    public async Task Payment_conflict_exception_maps_to_http_409()
    {
        var handler = new PaymentExceptionHandler();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = body;

        var handled = await handler.TryHandleAsync(context, new PaymentConflictException("conflict"), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        body.Position = 0;
        using var reader = new StreamReader(body);
        var payload = await reader.ReadToEndAsync();
        Assert.Contains("\"success\":false", payload);
        Assert.Contains("conflict", payload);
    }
}
