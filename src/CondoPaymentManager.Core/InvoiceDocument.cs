namespace CondoPaymentManager.Core;

public sealed class InvoiceDocument
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public Guid InvoiceId { get; init; }
    public required string FileName { get; init; }
    public required byte[] Original { get; init; }
    public required byte[] Sha256 { get; init; }
    public string Status { get; private set; } = "Pending";
    public string? ReasonCode { get; private set; }
    public DateTimeOffset? ValidatedAtUtc { get; private set; }

    public void Complete(DocumentResult result)
    {
        if (Status != "Pending") throw new InvalidOperationException();
        Status = result.Status;
        ReasonCode = result.ReasonCode;
        ValidatedAtUtc = result.ValidatedAtUtc;
    }
}

public sealed record InvoiceSummary(Invoice Invoice, string? Status, string? ReasonCode);

public sealed record DocumentResult(string Status, string? ReasonCode, DateTimeOffset? ValidatedAtUtc);

public interface IDocumentValidator
{
    bool IsReadable(byte[] pdf);
    Task<DocumentResult> ValidateAsync(InvoiceDocument document, CancellationToken token);
}
