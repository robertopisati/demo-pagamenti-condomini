using CondoPaymentManager.Core;
using Microsoft.EntityFrameworkCore;

namespace CondoPaymentManager.Infrastructure;

public enum SimulationMode
{
    Success,
    Reject,
    TimeoutAfterAcceptance,
    InconclusiveLookup,
}

public sealed class SimulatedPaymentProvider(
    Func<PaymentDbContext> openContext, TimeProvider clock, SimulationMode mode) : IPaymentProvider
{
    public async Task<ProviderResult> ExecuteAsync(PaymentInstruction instruction, CancellationToken cancellationToken)
    {
        await using var db = openContext();
        await ValidateInstructionAsync(db, instruction, cancellationToken);
        var existing = await FindAsync(db, instruction, cancellationToken);
        if (existing is not null)
        {
            return ToResult(existing);
        }

        var transaction = new MockTransaction
        {
            Id = Guid.NewGuid(), PaymentId = instruction.PaymentId, IdempotencyKey = instruction.IdempotencyKey,
            Amount = instruction.Amount, Outcome = mode == SimulationMode.Reject ? MockOutcome.Rejected : MockOutcome.Executed,
            ProviderReference = $"mock-{instruction.IdempotencyKey:N}", CreatedAt = clock.GetUtcNow(),
        };
        db.MockTransactions.Add(transaction);
        try
        {
            // This commit is independent of the worker's application-state transaction.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (EfPaymentManagementStore.IsUniqueViolation(error))
        {
            existing = await FindAsync(db, instruction, cancellationToken);
            return existing is null ? throw new InvalidOperationException("Conflicting provider transaction.", error)
                : ToResult(existing);
        }

        if (mode == SimulationMode.TimeoutAfterAcceptance)
        {
            throw new TimeoutException("Simulated loss of the provider response after acceptance.");
        }

        return ToResult(transaction);
    }

    public async Task<ProviderResult> LookupAsync(PaymentInstruction instruction, CancellationToken cancellationToken)
    {
        await using var db = openContext();
        await ValidateInstructionAsync(db, instruction, cancellationToken);
        var existing = await FindAsync(db, instruction, cancellationToken);
        return existing is null || mode == SimulationMode.InconclusiveLookup ? ProviderResult.Unknown : ToResult(existing);
    }

    private static async Task ValidateInstructionAsync(
        PaymentDbContext db, PaymentInstruction instruction, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == instruction.IdempotencyKey, cancellationToken);
        // The invoice, including its beneficiary, is immutable in Payment Management.
        if (payment is null || payment.Id != instruction.PaymentId || payment.InvoiceId != instruction.InvoiceId ||
            payment.Amount != instruction.Amount || payment.Currency != instruction.Currency)
        {
            throw new InvalidOperationException("The instruction does not match the payment associated with the idempotency key.");
        }
    }

    private static async Task<MockTransaction?> FindAsync(
        PaymentDbContext db, PaymentInstruction instruction, CancellationToken cancellationToken)
    {
        var existing = await db.MockTransactions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == instruction.IdempotencyKey, cancellationToken);
        if (existing is not null && (existing.PaymentId != instruction.PaymentId || existing.Amount != instruction.Amount))
        {
            throw new InvalidOperationException("The instruction does not match the recorded provider transaction.");
        }

        return existing;
    }

    private static ProviderResult ToResult(MockTransaction transaction) =>
        new(transaction.Outcome == MockOutcome.Executed ? PaymentStatus.Executed : PaymentStatus.Failed,
            transaction.ProviderReference);
}
