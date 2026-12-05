namespace CondoPaymentManager.Core;

public sealed class Payment
{
    public Guid Id { get; init; }
    public Guid InvoiceId { get; init; }
    public decimal Amount { get; init; }
    public string Currency { get; init; } = PaymentAmount.Currency;
    public PaymentStatus Status { get; set; }
    public DateTimeOffset ScheduledAt { get; init; }
    public Guid IdempotencyKey { get; init; }
    public string? ProviderReference { get; set; }
    public byte[] RowVersion { get; init; } = [];
    public DateTimeOffset UpdatedAt { get; set; }
}
