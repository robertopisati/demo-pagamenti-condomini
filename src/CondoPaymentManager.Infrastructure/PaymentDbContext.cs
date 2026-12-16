using Microsoft.AspNetCore.Identity;
using CondoPaymentManager.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace CondoPaymentManager.Infrastructure;

public sealed class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<DemoUser> DemoUsers => Set<DemoUser>();
    public DbSet<Condo> Condos => Set<Condo>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<InvoiceDocument> InvoiceDocuments => Set<InvoiceDocument>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<MockTransaction> MockTransactions => Set<MockTransaction>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(PaymentAmount.Precision, PaymentAmount.Scale);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<InvoiceDocument>(entity =>
        {
            entity.HasKey(x => x.InvoiceId);
            entity.HasOne<Invoice>().WithOne(x => x.Document)
                .HasForeignKey<InvoiceDocument>(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.FileName).HasMaxLength(128);
            entity.Property(x => x.Sha256).HasColumnType("binary(32)").IsConcurrencyToken();
            entity.Property(x => x.Status).HasMaxLength(16).IsConcurrencyToken();
            entity.Property(x => x.ReasonCode).HasMaxLength(32);
            foreach (var name in new[] { "Original", "FileName", "Sha256" })
                entity.Property(name).Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
        });
        modelBuilder.Entity<UsedAuthenticatorCode>(entity =>
        {
            entity.ToTable("UsedAuthenticatorCodes");
            entity.HasKey(x => new { x.UserId, x.CodeFingerprint });
            entity.Property(x => x.CodeFingerprint).HasMaxLength(32);
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId);
        });
        modelBuilder.Entity<ApplicationUser>().HasOne<DemoUser>().WithOne()
            .HasForeignKey<ApplicationUser>(x => x.Id).OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<DemoUser>(entity =>
        {
            entity.ToTable("users");
            entity.Property(x => x.DisplayName).HasMaxLength(200);
        });

        modelBuilder.Entity<Condo>(entity =>
        {
            entity.ToTable("condos");
            entity.HasOne<DemoUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            entity.Property(x => x.Name).HasMaxLength(200);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("suppliers");
            entity.Property(x => x.Name).HasMaxLength(200);
            entity.Property(x => x.ExternalCode).HasMaxLength(64);
            entity.HasIndex(x => x.ExternalCode).IsUnique();
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.ToTable("invoices", table =>
            {
                table.HasCheckConstraint("CK_invoices_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_invoices_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
            });
            entity.HasOne<Condo>().WithMany().HasForeignKey(x => x.CondoId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<DemoUser>().WithMany().HasForeignKey(x => x.RegisteredByUserId).OnDelete(DeleteBehavior.NoAction);
            entity.Property(x => x.InvoiceNumber).HasMaxLength(Invoice.NumberMaxLength);
            entity.HasIndex(x => new { x.CondoId, x.SupplierId, x.InvoiceNumber }).IsUnique();
            entity.HasIndex(x => x.DueDate);
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.ToTable("payments", table =>
            {
                table.HasCheckConstraint("CK_payments_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_payments_Status", "[Status] IN (1, 2, 3, 4, 5)");
                table.HasCheckConstraint("CK_payments_ScheduledAt", "DATEPART(TZOFFSET, [ScheduledAt]) = 0");
                table.HasCheckConstraint("CK_payments_UpdatedAt", "DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                table.HasCheckConstraint("CK_payments_Currency", "[Currency] COLLATE Latin1_General_100_BIN2 = 'EUR'");
            });
            entity.HasOne<Invoice>().WithOne().HasForeignKey<Payment>(x => x.InvoiceId).OnDelete(DeleteBehavior.NoAction);
            entity.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
            entity.Property(x => x.ProviderReference).HasMaxLength(100);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
        });

        modelBuilder.Entity<PaymentEvent>(entity =>
        {
            entity.ToTable("payment_events", table =>
            {
                table.HasCheckConstraint("CK_payment_events_PreviousStatus", "[PreviousStatus] IN (1, 2, 3, 4, 5)");
                table.HasCheckConstraint("CK_payment_events_NewStatus", "[NewStatus] IN (1, 2, 3, 4, 5)");
                table.HasCheckConstraint("CK_payment_events_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
            });
            entity.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<DemoUser>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.NoAction);
            entity.Property(x => x.EventType).HasMaxLength(64);
            entity.HasIndex(x => new { x.PaymentId, x.CreatedAt });
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("notifications", table =>
            {
                table.HasCheckConstraint("CK_notifications_Source",
                    "([InvoiceId] IS NULL AND [PaymentEventId] IS NOT NULL) OR ([InvoiceId] IS NOT NULL AND [PaymentEventId] IS NULL)");
                table.HasCheckConstraint("CK_notifications_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                table.HasCheckConstraint("CK_notifications_ReadAt", "DATEPART(TZOFFSET, [ReadAt]) = 0");
            });
            entity.HasOne<DemoUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<PaymentEvent>().WithMany().HasForeignKey(x => x.PaymentEventId).OnDelete(DeleteBehavior.NoAction);
            entity.Property(x => x.Message).HasMaxLength(500);
            entity.HasOne<Invoice>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.UserId, x.InvoiceId }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.PaymentEventId }).IsUnique();
            entity.HasIndex(x => new { x.DispatchedAt, x.CreatedAt, x.Id }).HasFilter("[DispatchedAt] IS NULL");
            entity.HasIndex(x => new { x.UserId, x.ReadAt }).HasFilter("[ReadAt] IS NULL");
        });

        modelBuilder.Entity<Job>(entity =>
        {
            entity.ToTable("jobs", table =>
            {
                table.HasCheckConstraint("CK_jobs_Kind", "[Kind] IN (1, 2)");
                table.HasCheckConstraint("CK_jobs_Status", "[Status] IN (1, 2, 3)");
                table.HasCheckConstraint("CK_jobs_AvailableAt", "DATEPART(TZOFFSET, [AvailableAt]) = 0");
                table.HasCheckConstraint("CK_jobs_LeaseUntil", "DATEPART(TZOFFSET, [LeaseUntil]) = 0");
                table.HasCheckConstraint("CK_jobs_Attempts", "[Attempts] >= 0");
            });
            entity.HasOne<Payment>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.PaymentId, x.Kind }).IsUnique();
            entity.HasIndex(x => new { x.Status, x.AvailableAt });
            entity.HasIndex(x => new { x.Status, x.LeaseUntil });
        });

        modelBuilder.Entity<MockTransaction>(entity =>
        {
            entity.ToTable("mock_transactions", table =>
            {
                table.HasCheckConstraint("CK_mock_transactions_Amount", "[Amount] > 0");
                table.HasCheckConstraint("CK_mock_transactions_Outcome", "[Outcome] IN (1, 2)");
                table.HasCheckConstraint("CK_mock_transactions_CreatedAt", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
            });
            entity.HasOne<Payment>().WithOne().HasForeignKey<MockTransaction>(x => x.PaymentId).OnDelete(DeleteBehavior.NoAction);
            entity.Property(x => x.ProviderReference).HasMaxLength(100);
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasIndex(x => x.ProviderReference).IsUnique();
        });

        DemoData.Configure(modelBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateAmounts();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidateAmounts();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ValidateAmounts()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            // SQL Server can round excess fractional digits during parameter conversion.
            var amount = entry.Entity switch
            {
                Invoice invoice => invoice.Amount,
                Payment payment => payment.Amount,
                MockTransaction transaction => transaction.Amount,
                _ => (decimal?)null,
            };

            if (amount is decimal value && !PaymentAmount.IsValid(value))
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "The amount must be positive and fit decimal(18,2) without rounding.");
            }
        }
    }
}
