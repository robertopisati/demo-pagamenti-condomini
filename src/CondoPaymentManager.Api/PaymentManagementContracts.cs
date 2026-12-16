using CondoPaymentManager.Core;

namespace CondoPaymentManager.Api;

public sealed record RegisterInvoiceRequest(Guid CondoId, Guid SupplierId, string? InvoiceNumber, decimal Amount, DateOnly DueDate, string? FileName, byte[]? Pdf);

public sealed record CondoResponse(Guid Id, string Name)
{
    internal static CondoResponse From(Condo condo) => new(condo.Id, condo.Name);
}

public sealed record SupplierResponse(Guid Id, string Name, string ExternalCode)
{
    internal static SupplierResponse From(Supplier supplier) => new(supplier.Id, supplier.Name, supplier.ExternalCode);
}

public sealed record InvoiceResponse(
    Guid Id, Guid CondoId, Guid SupplierId, string InvoiceNumber, decimal Amount, DateOnly DueDate, DateTimeOffset CreatedAt, Guid? RegisteredByUserId,
    string? DocumentStatus, string? ReasonCode)
{
    internal static InvoiceResponse From(InvoiceSummary summary) =>
        From(summary.Invoice) with { DocumentStatus = summary.Status, ReasonCode = summary.ReasonCode };

    internal static InvoiceResponse From(Invoice invoice) =>
        new(invoice.Id, invoice.CondoId, invoice.SupplierId, invoice.InvoiceNumber, invoice.Amount, invoice.DueDate, invoice.CreatedAt, invoice.RegisteredByUserId,
            invoice.Document?.Status, invoice.Document?.ReasonCode);
}

public sealed record PaymentResponse(
    Guid Id, Guid InvoiceId, decimal Amount, string Currency, PaymentStatus Status, DateTimeOffset ScheduledAt,
    string? ProviderReference, DateTimeOffset UpdatedAt)
{
    internal static PaymentResponse From(Payment payment) =>
        new(payment.Id, payment.InvoiceId, payment.Amount, payment.Currency, payment.Status, payment.ScheduledAt,
            payment.ProviderReference, payment.UpdatedAt);
}

public sealed record PaymentEventResponse(
    Guid Id, PaymentStatus? PreviousStatus, PaymentStatus NewStatus, string EventType, Guid CorrelationId, DateTimeOffset CreatedAt, Guid? ActorUserId)
{
    internal static PaymentEventResponse From(PaymentEvent item) =>
        new(item.Id, item.PreviousStatus, item.NewStatus, item.EventType, item.CorrelationId, item.CreatedAt, item.ActorUserId);
}
