using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace CondoPaymentManager.Tests;

public sealed class PaymentProcessingTests
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan Retry = TimeSpan.FromMinutes(1);

    [SqlServerFact]
    public async Task ProcessesOnlyApprovedDuePaymentsAndPreservesAuditOnRepeatedBatches()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new TestClock();
        var due = await ApproveAsync(database, clock);
        var future = await ApproveAsync(database, clock, future: true);
        var worker = CreateWorker(database, clock, SimulationMode.Success);

        await worker.RunAsync(JobKind.Execute, default);
        await worker.RunAsync(JobKind.Execute, default);

        await using var db = database.Open();
        Assert.Equal(PaymentStatus.Authorized, (await db.Payments.FindAsync(future.Id))!.Status);
        Assert.Equal(2, await db.Payments.CountAsync()); // Seed invoices remain unapproved.
        Assert.Equal(PaymentStatus.Executed, (await db.Payments.FindAsync(due.Id))!.Status);
        var mock = Assert.Single(await db.MockTransactions.ToListAsync());
        Assert.Equal(due.Id, mock.PaymentId);
        Assert.Equal(mock.ProviderReference, (await db.Payments.FindAsync(due.Id))!.ProviderReference);
        var events = await db.PaymentEvents.Where(x => x.PaymentId == due.Id).ToListAsync();
        Assert.Equal(3, events.Count);
        Assert.NotNull(Assert.Single(events, x => x.NewStatus == PaymentStatus.Authorized).ActorUserId);
        Assert.All(events.Where(x => x.NewStatus != PaymentStatus.Authorized), item => Assert.Null(item.ActorUserId));
        Assert.Equal(JobStatus.Completed, (await db.Jobs.SingleAsync(x => x.PaymentId == due.Id)).Status);
        var notices = await new EfNotificationStore(db).ListAsync(DemoUser.AdministratorId, 0, 10, default);
        Assert.Equal(3, notices.Length);
        Assert.Equal(Assert.Single(events, x => x.NewStatus == PaymentStatus.Executed).Id,
            Assert.Single(notices, item => item.Status == PaymentStatus.Executed).PaymentEventId);
    }

    [SqlServerFact]
    public async Task RecordsDefinitiveRejection()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new TestClock();
        var payment = await ApproveAsync(database, clock);
        await CreateWorker(database, clock, SimulationMode.Reject).RunAsync(JobKind.Execute, default);

        await using var db = database.Open();
        Assert.Equal(PaymentStatus.Failed, (await db.Payments.FindAsync(payment.Id))!.Status);
        Assert.Equal(MockOutcome.Rejected, (await db.MockTransactions.SingleAsync()).Outcome);
        Assert.Equal(JobStatus.Completed, (await db.Jobs.SingleAsync()).Status);
        var notices = await new EfNotificationStore(db).ListAsync(DemoUser.AdministratorId, 0, 10, default);
        Assert.Equal("Pagamento rifiutato.", Assert.Single(notices, item => item.Status == PaymentStatus.Failed).Message);
    }

    [SqlServerFact]
    public async Task CompetingWorkersSendOnlyOnce()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new TestClock();
        await ApproveAsync(database, clock);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var mock = new SimulatedPaymentProvider(database.Open, clock, SimulationMode.Success);
        var provider = new CallbackProvider(async (instruction, token) =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(token);
            return await mock.ExecuteAsync(instruction, token);
        });
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var first = new PaymentProcessingService(CreateStore(database, clock), provider, Lease, Retry)
            .RunAsync(JobKind.Execute, deadline.Token);
        try
        {
            await entered.Task.WaitAsync(deadline.Token);
            await new PaymentProcessingService(CreateStore(database, clock), provider, Lease, Retry)
                .RunAsync(JobKind.Execute, deadline.Token);
        }
        finally
        {
            release.SetResult();
            await first;
        }

        await using var db = database.Open();
        Assert.Equal(1, (await db.Jobs.SingleAsync()).Attempts);
        Assert.Equal(1, await db.MockTransactions.CountAsync());
    }

    [SqlServerFact]
    public async Task ExpiredClaimsAreFencedForExecutionAndReconciliation()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new TestClock();
        var payment = await ApproveAsync(database, clock);
        var store = CreateStore(database, clock);
        var execution = Assert.Single(await store.ListEligibleAsync(JobKind.Execute, false, default));
        var first = (await store.TryClaimAsync(execution, JobKind.Execute, Lease, default))!;
        clock.Advance(Lease);
        Assert.False(await store.IsCurrentAsync(first, default));
        var result = new ProviderResult(PaymentStatus.Executed, "late");
        Assert.False(await store.TryCompleteAsync(first, result, Retry, default));
        await Task.WhenAll(store.RecoverExecutionAsync(execution, default), store.RecoverExecutionAsync(execution, default));

        var reconciliation = Assert.Single(await store.ListEligibleAsync(JobKind.Reconcile, false, default));
        var stale = (await store.TryClaimAsync(reconciliation, JobKind.Reconcile, Lease, default))!;
        clock.Advance(Lease);
        Assert.False(await store.TryCompleteAsync(stale, result, Retry, default));
        var replacements = await Task.WhenAll(
            store.TryClaimAsync(reconciliation, JobKind.Reconcile, Lease, default),
            store.TryClaimAsync(reconciliation, JobKind.Reconcile, Lease, default));
        var current = Assert.Single(replacements.OfType<PaymentClaim>());
        Assert.False(await store.IsCurrentAsync(stale, default));
        Assert.False(await store.TryCompleteAsync(stale, result, Retry, default));
        Assert.True(await store.TryCompleteAsync(current, ProviderResult.Unknown, Retry, default));

        // A crash before submission leaves no provider record. Lookup must never resend.
        clock.Advance(Retry);
        await CreateWorker(database, clock, SimulationMode.Success).RunAsync(JobKind.Reconcile, default);
        await using var db = database.Open();
        Assert.Equal(PaymentStatus.Unknown, (await db.Payments.FindAsync(payment.Id))!.Status);
        Assert.Empty(await db.MockTransactions.ToListAsync());
        Assert.Equal(2, await db.Jobs.CountAsync());
        Assert.Equal(3, (await db.Jobs.FindAsync(reconciliation))!.Attempts);
    }

    [SqlServerFact]
    public async Task ReconcilesTimeoutAndTerminatesAfterInconclusiveLookup()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new TestClock();
        var payment = await ApproveAsync(database, clock);
        await CreateWorker(database, clock, SimulationMode.TimeoutAfterAcceptance).RunAsync(JobKind.Execute, default);
        await CreateWorker(database, clock, SimulationMode.InconclusiveLookup).RunAsync(JobKind.Reconcile, default);
        await CreateWorker(database, clock, SimulationMode.Success).RunAsync(JobKind.Reconcile, default);
        await using var db = database.Open();
        var unknown = await db.Payments.AsNoTracking().SingleAsync();
        Assert.Equal(PaymentStatus.Unknown, unknown.Status);
        Assert.Null(unknown.ProviderReference);
        var verification = await db.Jobs.AsNoTracking().SingleAsync(x => x.Kind == JobKind.Reconcile);
        Assert.Equal(1, verification.Attempts);
        Assert.Equal(clock.GetUtcNow().Add(Retry), verification.AvailableAt);

        clock.Advance(Retry);
        await CreateWorker(database, clock, SimulationMode.Reject).RunAsync(JobKind.Reconcile, default);
        var executed = await db.Payments.AsNoTracking().SingleAsync();
        Assert.Equal(PaymentStatus.Executed, executed.Status);
        Assert.Equal((await db.MockTransactions.SingleAsync()).ProviderReference, executed.ProviderReference);
        var notices = await new EfNotificationStore(db).ListAsync(DemoUser.AdministratorId, 0, 10, default);
        Assert.Equal(3, notices.Length);
        Assert.Single(notices, item => item.Status == PaymentStatus.Unknown);
        Assert.Single(notices, item => item.Status == PaymentStatus.Executed);
        Assert.Equal(2, await db.Jobs.CountAsync(x => x.Status == JobStatus.Completed));
        Assert.Equal(5, await db.PaymentEvents.CountAsync(x => x.PaymentId == payment.Id));
    }

    [SqlServerFact]
    public async Task RecoversCancellationAfterProviderCommit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new TestClock();
        await ApproveAsync(database, clock);
        using var cancellation = new CancellationTokenSource();
        var mock = new SimulatedPaymentProvider(database.Open, clock, SimulationMode.Success);
        var provider = new CallbackProvider(async (instruction, token) =>
        {
            await mock.ExecuteAsync(instruction, token);
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            return ProviderResult.Unknown;
        });
        var worker = new PaymentProcessingService(CreateStore(database, clock), provider, Lease, Retry);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker.RunAsync(JobKind.Execute, cancellation.Token));
        await using var db = database.Open();
        Assert.Equal(PaymentStatus.Processing, (await db.Payments.AsNoTracking().SingleAsync()).Status);

        clock.Advance(Lease);
        await CreateWorker(database, clock, SimulationMode.Success).RunAsync(JobKind.Reconcile, default);
        Assert.Equal(PaymentStatus.Executed, (await db.Payments.AsNoTracking().SingleAsync()).Status);
        Assert.Equal(1, await db.MockTransactions.CountAsync());
    }

    [SqlServerFact]
    public async Task ConcurrentProviderRequestsRecoverThePersistedResultAndRejectChangedInstructions()
    {
        await using var database = await TestDatabase.CreateAsync();
        var clock = new TestClock();
        var payment = await ApproveAsync(database, clock);
        var request = new PaymentInstruction(payment.Id, payment.InvoiceId, payment.IdempotencyKey, payment.Amount, payment.Currency);
        var gate = new ConcurrentInsertGate();
        PaymentDbContext Open() => new(new DbContextOptionsBuilder<PaymentDbContext>()
            .UseSqlServer(database.ConnectionString).AddInterceptors(gate).Options);
        var first = new SimulatedPaymentProvider(Open, clock, SimulationMode.Success);
        var second = new SimulatedPaymentProvider(Open, clock, SimulationMode.Reject);

        var results = await Task.WhenAll(first.ExecuteAsync(request, default), second.ExecuteAsync(request, default));
        Assert.Equal(results[0], results[1]);
        await using var db = database.Open();
        Assert.Equal(results[0].Reference, (await db.MockTransactions.SingleAsync()).ProviderReference);
        foreach (var mismatch in new[]
        {
            request with { PaymentId = Guid.NewGuid() }, request with { InvoiceId = Guid.NewGuid() },
            request with { Amount = request.Amount + 1 }, request with { Currency = "USD" },
        })
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => first.ExecuteAsync(mismatch, default));
        }
    }

    private static EfPaymentProcessingStore CreateStore(TestDatabase database, TimeProvider clock) =>
        new(database.Open, clock, NullLogger<EfPaymentProcessingStore>.Instance);

    private static PaymentProcessingService CreateWorker(TestDatabase database, TimeProvider clock, SimulationMode mode) =>
        new(CreateStore(database, clock), new SimulatedPaymentProvider(database.Open, clock, mode), Lease, Retry);

    private static async Task<Payment> ApproveAsync(TestDatabase database, TimeProvider clock, bool future = false)
    {
        await using var db = database.Open();
        var condo = await db.Condos.FirstAsync();
        var supplier = await db.Suppliers.FirstAsync();
        var management = new PaymentManagementService(new EfPaymentManagementStore(db), clock, new TestDocuments());
        var registration = await management.RegisterAsync(new RegisterInvoice(condo.Id, supplier.Id,
            Guid.NewGuid().ToString("N"), 42.12m, new DateOnly(2030, 7, future ? 16 : 14), "demo.pdf", TestDocuments.Signed), condo.UserId, default);
        return (await management.ApproveAsync(registration.Invoice!.Id, Guid.NewGuid(), condo.UserId, default))!;
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = new(2030, 7, 15, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan duration) => now += duration;
    }

    private sealed class CallbackProvider(Func<PaymentInstruction, CancellationToken, Task<ProviderResult>> execute)
        : IPaymentProvider
    {
        public Task<ProviderResult> ExecuteAsync(PaymentInstruction instruction, CancellationToken cancellationToken) =>
            execute(instruction, cancellationToken);

        public Task<ProviderResult> LookupAsync(PaymentInstruction instruction, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Lookup was not expected.");
    }

    private sealed class ConcurrentInsertGate : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int inserts;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref inserts) == 2)
            {
                release.SetResult();
            }

            await release.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellationToken);
            return result;
        }
    }
}
