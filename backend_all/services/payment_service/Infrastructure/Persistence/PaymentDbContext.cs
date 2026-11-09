using Microsoft.EntityFrameworkCore;
using PaymentService.Domain.Entities;

namespace PaymentService.Infrastructure.Persistence;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options)
    {
    }

    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<Posting> Postings => Set<Posting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Account>(entity =>
        {
            entity.ToTable("accounts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AccountNumber).IsRequired().HasMaxLength(32);
            entity.HasIndex(e => e.AccountNumber).IsUnique();
            entity.Property(e => e.Name).IsRequired().HasMaxLength(128);
            entity.Property(e => e.Type).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Balance).HasPrecision(14, 2);
        });

        modelBuilder.Entity<JournalEntry>(entity =>
        {
            entity.ToTable("journal_entries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.IdempotencyKey).IsRequired().HasMaxLength(128);
            entity.HasIndex(e => e.IdempotencyKey).IsUnique();
            entity.Property(e => e.ReferenceId).HasMaxLength(128);
            entity.HasMany(e => e.Postings)
                  .WithOne()
                  .HasForeignKey(p => p.JournalEntryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Posting>(entity =>
        {
            entity.ToTable("postings");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Amount).HasPrecision(14, 2);
            entity.Property(e => e.Direction).IsRequired().HasMaxLength(8);
            entity.HasIndex(e => e.AccountId);
            entity.HasOne(e => e.Account).WithMany().HasForeignKey(e => e.AccountId);
        });
    }

    public void SeedDefaults()
    {
        if (!Accounts.Any())
        {
            Accounts.AddRange(
                new Account { Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), AccountNumber = "1010", Name = "Asset:PlatformBank", Type = AccountType.Asset, Balance = 500000000.00m, Currency = "VND" },
                new Account { Id = Guid.Parse("22222222-2222-2222-2222-222222222222"), AccountNumber = "2010", Name = "Liability:RiderWalletPool", Type = AccountType.Liability, Balance = 10000000.00m, Currency = "VND" },
                new Account { Id = Guid.Parse("33333333-3333-3333-3333-333333333333"), AccountNumber = "2020", Name = "Liability:DriverPayablePool", Type = AccountType.Liability, Balance = 5000000.00m, Currency = "VND" },
                new Account { Id = Guid.Parse("44444444-4444-4444-4444-444444444444"), AccountNumber = "4010", Name = "Revenue:PlatformCommission", Type = AccountType.Revenue, Balance = 0.00m, Currency = "VND" }
            );
            SaveChanges();
        }
    }
}
