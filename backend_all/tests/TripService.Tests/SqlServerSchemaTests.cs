using Microsoft.EntityFrameworkCore;
using TripService.Domain.Entities;
using TripService.Infrastructure.Persistence;
using Xunit;

namespace TripService.Tests;

public class SqlServerSchemaTests
{
    [Fact]
    public void SqlServerSchemaSupportsTripAmountsEventsAndConcurrency()
    {
        var options = new DbContextOptionsBuilder<TripDbContext>()
            .UseSqlServer("Server=localhost;Database=schema_test;Integrated Security=True;TrustServerCertificate=True")
            .UseSnakeCaseNamingConvention().Options;
        using var db = new TripDbContext(options);
        // Generate SQL without connecting to a database to verify provider-specific mapping.
        var sql = db.Database.GenerateCreateScript();
        Assert.Contains("CREATE TABLE [trips]", sql);
        Assert.Contains("[id] uniqueidentifier", sql);
        Assert.Contains("[estimated_fare] decimal(12,2)", sql);
        Assert.Contains("[final_fare] decimal(12,2)", sql);
        Assert.Contains("CREATE TABLE [trip_events]", sql);
        Assert.Contains("ON DELETE CASCADE", sql);
        var trip = db.Model.FindEntityType(typeof(Trip))!;
        Assert.True(trip.FindProperty(nameof(Trip.Version))!.IsConcurrencyToken);
        Assert.Contains("[rider_id]", db.Trips.Where(t => t.RiderId == "rider").ToQueryString());
    }
}
