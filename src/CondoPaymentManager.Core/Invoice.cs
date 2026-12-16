namespace CondoPaymentManager.Core;

public sealed class Invoice
{
    public InvoiceDocument? Document { get; init; }
    public const int NumberMaxLength = 64;

    public Guid Id { get; init; }
    public Guid CondoId { get; init; }
    public Guid SupplierId { get; init; }
    public required string InvoiceNumber { get; init; }
    public decimal Amount { get; init; }
    public DateOnly DueDate { get; init; }
    public Guid? RegisteredByUserId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
