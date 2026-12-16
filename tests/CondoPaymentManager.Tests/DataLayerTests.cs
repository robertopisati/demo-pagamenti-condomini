using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CondoPaymentManager.Tests;

public sealed class SqlServerFactAttribute : FactAttribute
{
    internal const string ConnectionVariable = "CONDO_SQLSERVER_TEST_CONNECTION";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
        {
            Skip = $"Set {ConnectionVariable} to run SQL Server integration tests.";
        }
    }
}

public sealed class DataLayerTests
{
    [Theory]
    [InlineData("0", false)]
    [InlineData("-1.00", false)]
    [InlineData("0.001", false)]
    [InlineData("1.234", false)]
    [InlineData("1.230", true)]
    [InlineData("0.01", true)]
    [InlineData("9999999999999999.99", true)]
    [InlineData("10000000000000000.00", false)]
    public void AmountMustFitSqlPrecisionWithoutRounding(string value, bool expected)
    {
        var amount = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, PaymentAmount.IsValid(amount));
    }

    [SqlServerFact]
    public async Task ValidationRequiresOriginalDigestAndPendingState()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.Open();
        var ids = await context.Invoices.Select(i => i.Id).ToArrayAsync();
        foreach (var id in ids)
        {
            var pdf = TestDocuments.Signed;
            context.InvoiceDocuments.Add(new InvoiceDocument
            {
                InvoiceId = id, Original = pdf, FileName = "demo.pdf",
                Sha256 = System.Security.Cryptography.SHA256.HashData(pdf),
            });
        }
        await context.SaveChangesAsync();
        var store = new EfPaymentManagementStore(context);
        var invoices = await context.Invoices.Include(i => i.Document).ToListAsync();
        var result = new DocumentResult("Valid", "SignatureValid", DateTimeOffset.UtcNow);
        // Simulate two stale responses. Neither may publish a notice.
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE InvoiceDocuments SET Sha256 = {new byte[32]} WHERE InvoiceId = {invoices[0].Id}");
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE InvoiceDocuments SET Status = 'Unavailable' WHERE InvoiceId = {invoices[1].Id}");
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            store.CompleteValidationAsync(invoices[0], result, default));
        context.ChangeTracker.Clear();
        var stale = invoices[1];
        context.Attach(stale);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            store.CompleteValidationAsync(stale, result, default));
        Assert.False(await context.Notifications.AnyAsync());
        Assert.Empty(await store.PendingInvoicesAsync(null, default));
    }

    [SqlServerFact]
    public async Task LegacyInvoicesRetainHistoryButCannotBeApprovedWithoutDocuments()
    {
        await using var database = await TestDatabase.CreateAsync("20261216191208_InvoiceApproverRoles");
        await using var context = database.Open();
        var ids = await context.Invoices.Select(i => i.Id).ToArrayAsync();
        var payment = AddPayment(context, ids[0]);
        await context.SaveChangesAsync();
        await context.Database.MigrateAsync();
        Assert.Equal(payment.Id, (await context.Payments.SingleAsync()).Id);
        Assert.Equal(ids.Length, await context.Invoices.CountAsync());
        var store = new EfPaymentManagementStore(context);
        Assert.Empty(await store.PendingInvoicesAsync(null, default));
        var service = new PaymentManagementService(store, TimeProvider.System, new TestDocuments());
        Assert.Null(await service.ApproveAsync(ids[1], Guid.NewGuid(), DemoUser.AdministratorId, default));
        Assert.False(await context.InvoiceDocuments.AnyAsync());
    }

    [SqlServerFact]
    public async Task MigrationsCreateSchemaAndDeterministicSeed()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.Open();
        var original = await context.Invoices.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync();

        await context.Database.MigrateAsync();
        Assert.Equal(context.Database.GetMigrations(), await context.Database.GetAppliedMigrationsAsync());
        Assert.Equal(2, await context.DemoUsers.CountAsync());
        Assert.Equal(2, await context.Condos.CountAsync());
        Assert.Equal(2, await context.Suppliers.CountAsync());
        Assert.Equal(2, original.Length);
        Assert.Equal(original, await context.Invoices.OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync());
        Assert.Empty(await context.Payments.ToListAsync());
        Assert.Equal("17", await context.Database.SqlQueryRaw<string>(
            "SELECT CONVERT(nvarchar(10), SERVERPROPERTY('ProductMajorVersion')) AS [Value]").SingleAsync());
        Assert.Contains("Standard Developer", await context.Database.SqlQueryRaw<string>(
            "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('Edition')) AS [Value]").SingleAsync());
    }

    [SqlServerFact]
    public async Task InvalidAmountsReferencesAndDuplicatesAreRejected()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.Open();
        var invoice = await context.Invoices.FirstAsync();
        var payment = AddPayment(context, invoice.Id);
        await context.SaveChangesAsync();

        await AssertSqlErrorAsync(2601, async invalid =>
        {
            AddPayment(invalid, invoice.Id);
            await invalid.SaveChangesAsync();
        });

        await AssertSqlErrorAsync(547, async invalid =>
        {
            AddPayment(invalid, Guid.NewGuid());
            await invalid.SaveChangesAsync();
        });

        await AssertSqlErrorAsync(547, async invalid =>
        {
            await invalid.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE payments SET Amount = 0 WHERE Id = {payment.Id}");
        });

        await AssertSqlErrorAsync(547, async invalid =>
        {
            var invalidCurrency = "USD";
            await invalid.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE payments SET Currency = {invalidCurrency} WHERE Id = {payment.Id}");
        });

        await using var invalidAmount = database.Open();
        invalidAmount.Invoices.Add(new Invoice
        {
            Id = Guid.NewGuid(),
            CondoId = invoice.CondoId,
            SupplierId = invoice.SupplierId,
            InvoiceNumber = "INVALID",
            Amount = 42.001m,
            CreatedAt = invoice.CreatedAt,
            DueDate = invoice.DueDate,
        });
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => invalidAmount.SaveChangesAsync());

        async Task AssertSqlErrorAsync(int number, Func<PaymentDbContext, Task> action)
        {
            await using var invalid = database.Open();
            var error = await Record.ExceptionAsync(() => action(invalid));
            var sqlError = Assert.IsType<SqlException>(error is DbUpdateException ? error.InnerException : error);
            Assert.Equal(number, sqlError.Number);
        }
    }

    [SqlServerFact]
    public async Task DatabasePreventsDuplicateMockTransactionsAndNotifications()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.Open();
        var invoice = await context.Invoices.FirstAsync();
        var user = await context.DemoUsers.SingleAsync(u => u.Id == DemoUser.AdministratorId);
        var payment = AddPayment(context, invoice.Id);
        var paymentEvent = new PaymentEvent
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            NewStatus = PaymentStatus.Authorized,
            EventType = "Authorized",
            CorrelationId = Guid.NewGuid(),
            CreatedAt = payment.UpdatedAt,
        };
        context.PaymentEvents.Add(paymentEvent);
        context.Notifications.Add(CreateNotification());
        context.MockTransactions.Add(CreateMockTransaction("DEMO-REFERENCE-1"));
        await context.SaveChangesAsync();

        await using var duplicateTransaction = database.Open();
        duplicateTransaction.MockTransactions.Add(CreateMockTransaction("DEMO-REFERENCE-2"));
        var mockError = await Assert.ThrowsAsync<DbUpdateException>(() => duplicateTransaction.SaveChangesAsync());
        Assert.Equal(2601, Assert.IsType<SqlException>(mockError.InnerException).Number);

        await using var duplicateNotification = database.Open();
        duplicateNotification.Notifications.Add(CreateNotification());
        var notificationError = await Assert.ThrowsAsync<DbUpdateException>(() => duplicateNotification.SaveChangesAsync());
        Assert.Equal(2601, Assert.IsType<SqlException>(notificationError.InnerException).Number);

        Notification CreateNotification() => new()
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PaymentEventId = paymentEvent.Id,
            Message = "Disposizione autorizzata",
            CreatedAt = payment.UpdatedAt,
        };

        MockTransaction CreateMockTransaction(string reference) => new()
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            IdempotencyKey = payment.IdempotencyKey,
            Amount = payment.Amount,
            Outcome = MockOutcome.Executed,
            ProviderReference = reference,
            CreatedAt = payment.UpdatedAt,
        };
    }

    [SqlServerFact]
    public async Task PaymentVersionRejectsStaleWriteAndOnlyOneJobClaimWins()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var first = database.Open();
        await using var second = database.Open();
        var invoice = await first.Invoices.FirstAsync();
        var payment = AddPayment(first, invoice.Id);
        var job = new Job
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            Kind = JobKind.Execute,
            Status = JobStatus.Pending,
            AvailableAt = payment.ScheduledAt,
        };
        first.Jobs.Add(job);
        await first.SaveChangesAsync();

        var stale = await second.Payments.SingleAsync();
        payment.Status = PaymentStatus.Processing;
        await first.SaveChangesAsync();
        stale.Status = PaymentStatus.Failed;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        var claims = await Task.WhenAll(ClaimAsync(), ClaimAsync());
        Assert.Equal(new[] { 0, 1 }, claims.Order().ToArray());

        async Task<int> ClaimAsync()
        {
            await using var context = database.Open();
            var token = Guid.NewGuid();
            var leaseUntil = job.AvailableAt.AddMinutes(1);
            return await context.Jobs.Where(x => x.Id == job.Id && x.Status == JobStatus.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.Status, JobStatus.Claimed)
                    .SetProperty(x => x.ClaimToken, token)
                    .SetProperty(x => x.LeaseUntil, leaseUntil)
                    .SetProperty(x => x.Attempts, x => x.Attempts + 1));
        }
    }

    private static Payment AddPayment(PaymentDbContext context, Guid invoiceId)
    {
        var scheduledAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoiceId,
            Amount = 450.00m,
            Status = PaymentStatus.Authorized,
            IdempotencyKey = Guid.NewGuid(),
            ScheduledAt = scheduledAt,
            UpdatedAt = scheduledAt,
        };
        context.Payments.Add(payment);
        return payment;
    }
}
