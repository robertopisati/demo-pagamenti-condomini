using CondoPaymentManager.Core;

namespace CondoPaymentManager.Tests;

public sealed class PaymentProcessingServiceTests
{
    [Theory]
    [InlineData(JobKind.Execute, false, 0, 0)]
    [InlineData(JobKind.Reconcile, false, 0, 0)]
    [InlineData(JobKind.Execute, true, 1, 0)]
    [InlineData(JobKind.Reconcile, true, 0, 1)]
    public async Task RechecksClaimBeforeCallingTheProviderAndRecordsUncertainty(
        JobKind kind, bool current, int submissions, int lookups)
    {
        var claim = new PaymentClaim(Guid.NewGuid(), kind, Guid.NewGuid(), [],
            new PaymentInstruction(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, "EUR"));
        var store = new BatchStore(claim, current);
        var provider = new UncertainProvider();
        var service = new PaymentProcessingService(store, provider, TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(1));

        await service.RunAsync(kind, default);

        Assert.Equal(submissions, provider.Submissions);
        Assert.Equal(lookups, provider.Lookups);
        Assert.Equal(current ? ProviderResult.Unknown : null, store.Result);
        Assert.Equal(1, store.EligibilityReads);
    }

    private sealed class BatchStore(PaymentClaim claim, bool current) : IPaymentProcessingStore
    {
        public int EligibilityReads { get; private set; }
        public ProviderResult? Result { get; private set; }

        public Task<IReadOnlyList<Guid>> ListEligibleAsync(JobKind kind, bool expiredExecutionOnly, CancellationToken cancellationToken)
        {
            if (expiredExecutionOnly)
            {
                return Task.FromResult<IReadOnlyList<Guid>>([]);
            }

            EligibilityReads++;
            return Task.FromResult<IReadOnlyList<Guid>>(EligibilityReads == 1 ? [claim.JobId] : []);
        }

        public Task RecoverExecutionAsync(Guid jobId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Recovery was not expected.");

        public Task<PaymentClaim?> TryClaimAsync(Guid jobId, JobKind kind, TimeSpan lease, CancellationToken cancellationToken) =>
            Task.FromResult<PaymentClaim?>(claim);

        public Task<bool> IsCurrentAsync(PaymentClaim candidate, CancellationToken cancellationToken) =>
            Task.FromResult(candidate == claim && current);

        public Task<bool> TryCompleteAsync(PaymentClaim candidate, ProviderResult result, TimeSpan retryInterval, CancellationToken cancellationToken)
        {
            Assert.Equal(claim, candidate);
            Result = result;
            return Task.FromResult(true);
        }
    }

    private sealed class UncertainProvider : IPaymentProvider
    {
        public int Submissions { get; private set; }
        public int Lookups { get; private set; }

        public Task<ProviderResult> ExecuteAsync(PaymentInstruction instruction, CancellationToken cancellationToken)
        {
            Submissions++;
            throw new TimeoutException();
        }

        public Task<ProviderResult> LookupAsync(PaymentInstruction instruction, CancellationToken cancellationToken)
        {
            Lookups++;
            return Task.FromResult(ProviderResult.Unknown);
        }
    }
}
