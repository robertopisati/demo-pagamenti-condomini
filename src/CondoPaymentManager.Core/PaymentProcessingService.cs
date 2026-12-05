namespace CondoPaymentManager.Core;

public sealed record PaymentInstruction(Guid PaymentId, Guid InvoiceId, Guid IdempotencyKey, decimal Amount, string Currency);

public sealed record ProviderResult(PaymentStatus Status, string? Reference)
{
    public static ProviderResult Unknown { get; } = new(PaymentStatus.Unknown, null);
}

public interface IPaymentProvider
{
    Task<ProviderResult> ExecuteAsync(PaymentInstruction instruction, CancellationToken cancellationToken);
    Task<ProviderResult> LookupAsync(PaymentInstruction instruction, CancellationToken cancellationToken);
}

public sealed record PaymentClaim(Guid JobId, JobKind Kind, Guid Token, byte[] Version, PaymentInstruction Instruction);

public interface IPaymentProcessingStore
{
    Task<IReadOnlyList<Guid>> ListEligibleAsync(JobKind kind, bool expiredExecutionOnly, CancellationToken cancellationToken);
    Task RecoverExecutionAsync(Guid jobId, CancellationToken cancellationToken);
    Task<PaymentClaim?> TryClaimAsync(Guid jobId, JobKind kind, TimeSpan lease, CancellationToken cancellationToken);
    Task<bool> IsCurrentAsync(PaymentClaim claim, CancellationToken cancellationToken);
    Task<bool> TryCompleteAsync(PaymentClaim claim, ProviderResult result, TimeSpan retryInterval, CancellationToken cancellationToken);
}

public sealed class PaymentProcessingService(
    IPaymentProcessingStore store, IPaymentProvider provider, TimeSpan lease, TimeSpan retryInterval)
{
    public async Task RunAsync(JobKind kind, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lease, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(retryInterval, TimeSpan.Zero);

        foreach (var jobId in await store.ListEligibleAsync(JobKind.Execute, true, cancellationToken))
        {
            await store.RecoverExecutionAsync(jobId, cancellationToken);
        }

        // A batch considers each eligible job once, even if a retry becomes due during the batch.
        foreach (var jobId in await store.ListEligibleAsync(kind, false, cancellationToken))
        {
            var claim = await store.TryClaimAsync(jobId, kind, lease, cancellationToken);
            if (claim is null || !await store.IsCurrentAsync(claim, cancellationToken))
            {
                continue;
            }

            ProviderResult result;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                result = kind == JobKind.Execute
                    ? await provider.ExecuteAsync(claim.Instruction, cancellationToken)
                    : await provider.LookupAsync(claim.Instruction, cancellationToken);
            }
            catch (TimeoutException)
            {
                result = ProviderResult.Unknown;
            }

            // Cancellation or a persistence error leaves the claim available for lease recovery.
            await store.TryCompleteAsync(claim, result, retryInterval, cancellationToken);
        }
    }
}
