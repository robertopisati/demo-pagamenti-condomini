using CondoPaymentManager.Core;
using Microsoft.EntityFrameworkCore;

namespace CondoPaymentManager.Infrastructure;

internal static class DemoData
{
    internal static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DemoUser>().HasData(new DemoUser { Id = DemoUser.ApproverId, DisplayName = "Approvatore fatture" });
        var userId = DemoUser.AdministratorId;
        var verdi = Guid.Parse("20000000-0000-0000-0000-000000000001");
        var manzoni = Guid.Parse("20000000-0000-0000-0000-000000000002");
        var cleaning = Guid.Parse("30000000-0000-0000-0000-000000000001");
        var maintenance = Guid.Parse("30000000-0000-0000-0000-000000000002");
        var createdAt = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

        modelBuilder.Entity<DemoUser>().HasData(new DemoUser { Id = userId, DisplayName = "Amministratore demo" });
        modelBuilder.Entity<Condo>().HasData(
            new Condo { Id = verdi, UserId = userId, Name = "Condominio Verdi" },
            new Condo { Id = manzoni, UserId = userId, Name = "Condominio Manzoni" });
        modelBuilder.Entity<Supplier>().HasData(
            new Supplier { Id = cleaning, Name = "Servizi di pulizia demo", ExternalCode = "DEMO-PUL" },
            new Supplier { Id = maintenance, Name = "Manutenzione impianti demo", ExternalCode = "DEMO-MAN" });
        modelBuilder.Entity<Invoice>().HasData(
            new Invoice
            {
                Id = Guid.Parse("40000000-0000-0000-0000-000000000001"),
                CondoId = verdi,
                SupplierId = cleaning,
                InvoiceNumber = "DEMO-001",
                Amount = 450.00m,
                DueDate = new DateOnly(2026, 12, 1),
                CreatedAt = createdAt,
            },
            new Invoice
            {
                Id = Guid.Parse("40000000-0000-0000-0000-000000000002"),
                CondoId = manzoni,
                SupplierId = maintenance,
                InvoiceNumber = "DEMO-002",
                Amount = 725.50m,
                DueDate = new DateOnly(2030, 1, 15),
                CreatedAt = createdAt,
            });
    }
}
