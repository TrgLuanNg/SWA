using Microsoft.EntityFrameworkCore;
using PaymentService.Domain;

namespace PaymentService.Infrastructure;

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
            entity.Property(e => e.Balance).HasPrecision(14, 2).IsConcurrencyToken();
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
            entity.Navigation(e => e.Postings).UsePropertyAccessMode(PropertyAccessMode.Field);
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

    public async Task SeedDefaultsAsync(CancellationToken cancellationToken = default)
    {
        if (!await Accounts.AnyAsync(cancellationToken))
        {
            Accounts.AddRange(
                Account.Create(Guid.Parse("11111111-1111-1111-1111-111111111111"), "1010", "Asset:PlatformBank", AccountType.Asset, 500000000.00m),
                Account.Create(Guid.Parse("22222222-2222-2222-2222-222222222222"), "2010", "Liability:RiderWalletPool", AccountType.Liability, 10000000.00m),
                Account.Create(Guid.Parse("33333333-3333-3333-3333-333333333333"), "2020", "Liability:DriverPayablePool", AccountType.Liability, 5000000.00m),
                Account.Create(Guid.Parse("44444444-4444-4444-4444-444444444444"), "4010", "Revenue:PlatformCommission", AccountType.Revenue, 0.00m)
            );
            await SaveChangesAsync(cancellationToken);
        }
    }
}
