# Payment Service

The service keeps the existing payment routes and JSON success responses while enforcing dependency boundaries with separate .NET projects:

```text
PaymentService (HTTP host) --> Application --> Domain
           |                     ^
           +--> Infrastructure --+
```

- **Domain** owns accounts, balanced journal entries, posting directions, monetary validation and the 80/20 settlement policy. Entities expose private setters; balances change through a validated journal entry.
- **Application** owns request/response DTOs, `ILedgerService`, payment use cases and the `ILedgerRepository` port. It has no ASP.NET Core or EF Core dependency.
- **Infrastructure** implements persistence, EF mappings, PostgreSQL configuration and default account initialization. A single `SaveChangesAsync` commits the journal, postings and balances together on the relational provider. The existing balance column acts as an optimistic concurrency token, so no schema migration is required.
- **HTTP host** binds requests, invokes `ILedgerService`, and maps expected failures to HTTP responses. Validation returns 400, concurrent writes return 409, and unexpected failures use the default 500 problem response.

## Run and test

Requires the .NET 10 SDK:

```sh
dotnet test PaymentService.sln
dotnet run --project PaymentService.csproj
```

Configure `ConnectionStrings:PostgresConnection` or `POSTGRES_CONNECTION` to use PostgreSQL. Without either, the existing in-memory development fallback is used. Docker Compose continues to build from this service directory.

Tests cover domain rules, HTTP contracts with SQLite, idempotent replay, cancellation, and rollback of a concurrent losing write on a relational database.

## API

| Method | Route | Purpose |
| --- | --- | --- |
| POST | `/api/payments/settle-trip` | Debit rider wallet pool; credit driver payable and commission |
| POST | `/api/payments/wallet/topup` | Debit platform bank; credit rider wallet pool |
| GET | `/api/payments/drivers/{driverId}/balance` | Read cumulative settled driver earnings |
| GET | `/api/payments/accounts` | List ledger accounts |
| GET | `/api/payments/ledger?limit=50` | List recent entries; limit 1–1000 |
| GET | `/health` | Service status |

Amounts must be positive, fit the existing NUMERIC(14,2) columns and have at most two decimal places; only VND is supported. Commission rounding remains to two decimal places with midpoint-to-even rounding. A commission that rounds to zero does not produce a zero-value posting.

Retries must use the original idempotency key. A committed key returns its existing journal without applying balances again. Concurrent balance changes or a PostgreSQL duplicate-key race return 409 so the caller can retry. The previous key-only replay semantics remain: request fingerprints are not stored or compared.

The shared wallet/payable pools and default seed balances remain as before. Driver earnings still use the existing description format because this refactor does not add driver metadata columns; queries now match the complete driver marker to avoid prefix matches. This is cumulative earnings, not an individual wallet's spendable balance.
