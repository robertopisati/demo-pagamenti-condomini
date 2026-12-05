using CondoPaymentManager.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CondoPaymentManager.Infrastructure;

public sealed class EfPaymentProcessingStore(
    Func<PaymentDbContext> openContext, TimeProvider clock, ILogger<EfPaymentProcessingStore> logger)
    : IPaymentProcessingStore
{
    public async Task<IReadOnlyList<Guid>> ListEligibleAsync(
        JobKind kind, bool expiredExecutionOnly, CancellationToken cancellationToken)
    {
        await using var db = openContext();
        var now = clock.GetUtcNow();
        var jobs = db.Jobs.Where(job => job.Kind == kind);
        jobs = expiredExecutionOnly
            ? jobs.Where(job => job.Status == JobStatus.Claimed && job.LeaseUntil <= now)
            : jobs.Where(job => (job.Status == JobStatus.Pending && job.AvailableAt <= now)
                || (kind == JobKind.Reconcile && job.Status == JobStatus.Claimed && job.LeaseUntil <= now));
        return await jobs.OrderBy(job => job.AvailableAt).ThenBy(job => job.Id)
            .Select(job => job.Id).ToListAsync(cancellationToken);
    }

    public async Task RecoverExecutionAsync(Guid jobId, CancellationToken cancellationToken)
    {
        await using var db = openContext();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var job = await LockJobAsync(db, jobId, cancellationToken);
        if (job is not { Kind: JobKind.Execute, Status: JobStatus.Claimed, ClaimToken: Guid token, LeaseUntil: { } until })
        {
            return;
        }

        var payment = await db.Payments.SingleAsync(x => x.Id == job.PaymentId, cancellationToken);
        var now = clock.GetUtcNow();
        if (until > now || payment.Status != PaymentStatus.Processing)
        {
            return;
        }

        await ApplyOutcomeAsync(db, job, payment, token, ProviderResult.Unknown, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogOutcome(job, token, payment.Status);
    }

    public async Task<PaymentClaim?> TryClaimAsync(
        Guid jobId, JobKind kind, TimeSpan lease, CancellationToken cancellationToken)
    {
        await using var db = openContext();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var job = await LockJobAsync(db, jobId, cancellationToken);
        if (job is null || job.Kind != kind)
        {
            return null;
        }

        var payment = await db.Payments.SingleAsync(x => x.Id == job.PaymentId, cancellationToken);
        var now = clock.GetUtcNow();
        var pending = job.Status == JobStatus.Pending && job.AvailableAt <= now;
        var expiredReconciliation = kind == JobKind.Reconcile &&
            job.Status == JobStatus.Claimed && job.LeaseUntil <= now;
        var expectedStatus = kind == JobKind.Execute ? PaymentStatus.Authorized : PaymentStatus.Unknown;
        if ((!pending && !expiredReconciliation) || payment.Status != expectedStatus ||
            (kind == JobKind.Execute && payment.ScheduledAt > now))
        {
            return null;
        }

        var token = Guid.NewGuid();
        job.Status = JobStatus.Claimed;
        job.ClaimToken = token;
        job.LeaseUntil = now.Add(lease);
        job.Attempts++;
        if (kind == JobKind.Execute)
        {
            RecordTransition(db, payment, PaymentStatus.Processing, "PaymentProcessingStarted", token, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Claimed {JobKind} job {JobId} for payment {PaymentId}, correlation {CorrelationId}",
            kind, jobId, payment.Id, token);
        return new PaymentClaim(jobId, kind, token, payment.RowVersion,
            new PaymentInstruction(payment.Id, payment.InvoiceId, payment.IdempotencyKey, payment.Amount, payment.Currency));
    }

    public async Task<bool> IsCurrentAsync(PaymentClaim claim, CancellationToken cancellationToken)
    {
        await using var db = openContext();
        var current = await (from job in db.Jobs
                             join payment in db.Payments on job.PaymentId equals payment.Id
                             where job.Id == claim.JobId
                             select new { Job = job, Payment = payment }).SingleOrDefaultAsync(cancellationToken);
        return current is not null && OwnsClaim(current.Job, current.Payment, claim, clock.GetUtcNow());
    }

    public async Task<bool> TryCompleteAsync(
        PaymentClaim claim, ProviderResult result, TimeSpan retryInterval, CancellationToken cancellationToken)
    {
        if (result.Status is not (PaymentStatus.Executed or PaymentStatus.Failed or PaymentStatus.Unknown))
        {
            throw new ArgumentOutOfRangeException(nameof(result));
        }

        await using var db = openContext();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var job = await LockJobAsync(db, claim.JobId, cancellationToken);
        if (job is null)
        {
            return false;
        }

        var payment = await db.Payments.SingleAsync(x => x.Id == job.PaymentId, cancellationToken);
        var now = clock.GetUtcNow();
        if (!OwnsClaim(job, payment, claim, now))
        {
            logger.LogWarning("Discarded result for job {JobId} and claim {CorrelationId}", claim.JobId, claim.Token);
            return false;
        }

        if (job.Kind == JobKind.Reconcile && result.Status == PaymentStatus.Unknown)
        {
            Release(job, JobStatus.Pending);
            job.AvailableAt = now.Add(retryInterval);
            RecordTransition(db, payment, PaymentStatus.Unknown, "PaymentLookupInconclusive", claim.Token, now);
        }
        else
        {
            await ApplyOutcomeAsync(db, job, payment, claim.Token, result, now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogOutcome(job, claim.Token, payment.Status);
        return true;
    }

    private static Task<Job?> LockJobAsync(PaymentDbContext db, Guid id, CancellationToken cancellationToken) =>
        // The update lock serializes changes to this job until the surrounding transaction ends.
        db.Jobs.FromSqlInterpolated($"SELECT * FROM [jobs] WITH (UPDLOCK) WHERE [Id] = {id}")
            .SingleOrDefaultAsync(cancellationToken);

    private static bool OwnsClaim(Job job, Payment payment, PaymentClaim claim, DateTimeOffset now) =>
        job.Status == JobStatus.Claimed && job.ClaimToken == claim.Token && job.LeaseUntil > now &&
        job.Kind == claim.Kind && payment.Id == claim.Instruction.PaymentId &&
        payment.Status == (claim.Kind == JobKind.Execute ? PaymentStatus.Processing : PaymentStatus.Unknown) &&
        payment.RowVersion.AsSpan().SequenceEqual(claim.Version);

    private static async Task ApplyOutcomeAsync(PaymentDbContext db, Job job, Payment payment, Guid token,
        ProviderResult result, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Release(job, JobStatus.Completed);
        if (result.Status == PaymentStatus.Unknown)
        {
            db.Jobs.Add(new Job
            {
                Id = Guid.NewGuid(), PaymentId = payment.Id, Kind = JobKind.Reconcile,
                Status = JobStatus.Pending, AvailableAt = now,
            });
        }

        payment.ProviderReference = result.Reference;
        var eventType = result.Status switch
        {
            PaymentStatus.Executed => "PaymentExecuted",
            PaymentStatus.Failed => "PaymentFailed",
            _ => "PaymentOutcomeUnknown",
        };
        var paymentEvent = RecordTransition(db, payment, result.Status, eventType, token, now);
        var userId = await (from invoice in db.Invoices
                            join condo in db.Condos on invoice.CondoId equals condo.Id
                            where invoice.Id == payment.InvoiceId
                            select condo.UserId).SingleAsync(cancellationToken);
        db.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(), UserId = userId, PaymentEventId = paymentEvent.Id, CreatedAt = now,
            Message = result.Status switch
            {
                PaymentStatus.Executed => "Pagamento eseguito.",
                PaymentStatus.Failed => "Pagamento rifiutato.",
                _ => "Esito del pagamento da verificare.",
            },
        });
    }

    private static PaymentEvent RecordTransition(PaymentDbContext db, Payment payment, PaymentStatus status,
        string eventType, Guid token, DateTimeOffset now)
    {
        var paymentEvent = new PaymentEvent
        {
            Id = Guid.NewGuid(), PaymentId = payment.Id, PreviousStatus = payment.Status, NewStatus = status,
            EventType = eventType, CorrelationId = token, CreatedAt = now,
        };
        payment.Status = status;
        payment.UpdatedAt = now;
        db.PaymentEvents.Add(paymentEvent);
        return paymentEvent;
    }

    private static void Release(Job job, JobStatus status)
    {
        job.Status = status;
        job.ClaimToken = null;
        job.LeaseUntil = null;
    }

    private void LogOutcome(Job job, Guid token, PaymentStatus status) =>
        logger.LogInformation("Payment {PaymentId} is {PaymentStatus} after job {JobId}, correlation {CorrelationId}",
            job.PaymentId, status, job.Id, token);
}
