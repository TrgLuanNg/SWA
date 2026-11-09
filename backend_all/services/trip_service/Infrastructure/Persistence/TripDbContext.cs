using Microsoft.EntityFrameworkCore;
using TripService.Domain.Entities;

namespace TripService.Infrastructure.Persistence;

public class TripDbContext : DbContext
{
    public TripDbContext(DbContextOptions<TripDbContext> options) : base(options)
    {
    }

    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<TripEvent> TripEvents => Set<TripEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Trip>(entity =>
        {
            entity.ToTable("trips");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.RiderId).IsRequired().HasMaxLength(64);
            entity.Property(e => e.DriverId).HasMaxLength(64);
            entity.Property(e => e.Status).IsRequired().HasMaxLength(32);
            entity.Property(e => e.VehicleTier).IsRequired().HasMaxLength(32);
            entity.Property(e => e.EstimatedFare).HasPrecision(12, 2);
            entity.Property(e => e.FinalFare).HasPrecision(12, 2);
            entity.Property(e => e.Version).IsConcurrencyToken();

            entity.HasIndex(e => e.RiderId);
            entity.HasIndex(e => e.DriverId);
            entity.HasIndex(e => e.Status);
        });

        modelBuilder.Entity<TripEvent>(entity =>
        {
            entity.ToTable("trip_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.NewStatus).IsRequired().HasMaxLength(32);
            entity.Property(e => e.ActorId).IsRequired().HasMaxLength(64);
            entity.HasOne<Trip>().WithMany().HasForeignKey(e => e.TripId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => e.TripId);
        });
    }
}
