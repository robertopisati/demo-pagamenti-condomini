namespace CondoPaymentManager.Core;

public interface IPaymentManagementStore
{
    Task<IReadOnlyList<Condo>> ListCondosAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<Supplier>> ListSuppliersAsync(CancellationToken cancellationToken);
    Task<PendingInvoice[]> PendingInvoicesAsync(Guid? id, CancellationToken cancellationToken);
    Task<bool> IsApprovalRequestAsync(Guid paymentId, Guid correlationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InvoiceSummary>> ListInvoicesAsync(CancellationToken cancellationToken);
    Task<Invoice?> FindInvoiceAsync(Guid id, CancellationToken cancellationToken);
    Task CompleteValidationAsync(Invoice invoice, DocumentResult result, CancellationToken token);
    Task<InvoiceDocument?> DownloadAsync(Guid id, bool administrator, CancellationToken token);
    Task<bool> CondoExistsAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> SupplierExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Returns false when an invoice with the same business key already exists.</summary>
    Task<bool> TryAddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken);

    Task<IReadOnlyList<Payment>> ListPaymentsAsync(CancellationToken cancellationToken);
    Task<Payment?> FindPaymentAsync(Guid id, CancellationToken cancellationToken);
    Task<Payment?> FindPaymentByInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentEvent>> ListPaymentEventsAsync(Guid paymentId, CancellationToken cancellationToken);

    /// <summary>Saves the approval atomically, or returns the existing payment if a concurrent approval won.</summary>
    Task<Payment> SaveApprovalAsync(Payment payment, PaymentEvent paymentEvent, Job job, CancellationToken cancellationToken);
}

public sealed record PendingInvoice(Guid Id, string InvoiceNumber, string Condo, string Supplier,
    decimal Amount, DateOnly DueDate, DateTimeOffset CreatedAt);
