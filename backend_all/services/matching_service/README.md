# Matching Service (.NET 10)

ASP.NET Core REST service, with MongoDB persistence and OSRM routing.
The API keeps the existing snake_case JSON contract and port 5200.

Run locally:

```powershell
docker compose -f backend_all/docker-compose.yml up -d mongodb
dotnet run --project backend_all/services/matching_service
```

Configuration: `MONGO_CONNECTION` (default `mongodb://localhost:27017`),
`MONGO_DATABASE` (default `swa_matching`), `OSRM_URL` (default
`http://localhost:5001`), `OSRM_FALLBACK_URL`, `SEED_DEMO_DRIVERS` (default false).
The local OSRM container requires prepared Vietnam map files in
`services/osrm_vietnam/data`. If OSRM endpoints fail, routing returns HTTP 503;
it does not present a synthetic route as a road route.

Endpoints:
- `GET /health`: pings MongoDB; returns 503 when unavailable.
- `POST /api/matching/match`: filters available drivers by tier and radius, ranks by distance then rating.
- `POST /api/matching/drivers/location`: upserts a driver document keyed by driver ID.
- `POST /api/matching/drivers/availability`: changes persisted availability.
- `GET /api/matching/drivers/{id}`: reads the persisted driver.
- `GET /api/matching/drivers?lat=10.776&lng=106.701&radius_km=5&tier=STANDARD_BIKE`: available drivers updated within 30 seconds.
- `POST /api/matching/routing/shortest-path` and `GET /api/matching/routing/route`: OSRM road routing; polyline pairs are latitude, longitude.

MongoDB replaces ScyllaDB; existing ScyllaDB records are not migrated automatically.
The matching query currently scans available drivers of the requested tier and applies exact
Haversine filtering in the application. A geospatial MongoDB index is a future scaling improvement.
Concurrent telemetry updates for the same driver currently use last-write-wins semantics.
The old Rust/CCH implementation has been removed. Pricing and other numbered
requirements in can_thuc_hien.txt are outside this migration.
