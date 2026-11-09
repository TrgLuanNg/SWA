# Databases

| Service | Database | Local port |
| --- | --- | --- |
| Trip Service | SQL Server 2022 Developer, swa_trip_db | 1433 |
| Matching Service | MongoDB, swa_matching | 27017 |
| Payment Service | PostgreSQL, swa_payment_db | 5432 |

Start dependencies from the repository root:

```powershell
docker compose -f backend_all/docker-compose.yml up -d sqlserver mongodb postgres
```

Trip Service uses `SQLSERVER_CONNECTION` or `ConnectionStrings:SqlServerConnection`.
Its Development settings connect to localhost with the example SQL Server password.
For containers, both compose files use `MSSQL_SA_PASSWORD` (default `SwaLocal_2026!`).
If you override that password, also override the local connection string when running outside Docker.
SQL Server Developer is for development/testing. The local connection trusts the server certificate.
Trip Service uses EF Core SQL Server with snake_case names and creates its dedicated database
and tables with EnsureCreatedAsync on first startup. Subsequent schema changes require a migration
plan; EnsureCreated is not a migration mechanism. SQL Server unavailability fails startup rather
than falling back to an in-memory database. `/health` checks database connectivity.

Matching Service uses `MONGO_CONNECTION` and `MONGO_DATABASE`; see its README.
Payment Service continues using `POSTGRES_CONNECTION` or `ConnectionStrings:PostgresConnection`.
`scripts/init-db.sql` now initializes only the PostgreSQL payment database.
Existing PostgreSQL volumes keep their data, including old trip tables; the init script only runs
for a new volume. Existing trip data is not automatically copied from PostgreSQL to SQL Server.
No database volumes need to be deleted for this change.
