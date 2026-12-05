namespace CondoPaymentManager.Core;

public sealed class MockTransaction
{
    public Guid Id { get; init; }
    public Guid PaymentId { get; init; }
    public Guid IdempotencyKey { get; init; }
    public decimal Amount { get; init; }
    public MockOutcome Outcome { get; init; }
    public required string ProviderReference { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
