namespace CondoPaymentManager.Web.Services;

public sealed record LoginResponse(string AccessToken, string TokenType, int ExpiresIn, string Role);
public sealed record InvoiceView(Guid Id, string InvoiceNumber, string Condo, string Supplier,
    decimal Amount, DateOnly DueDate, DateTimeOffset CreatedAt, string? DocumentStatus = null, string? ReasonCode = null);
public sealed record ApprovalReceipt(Guid InvoiceId);
public sealed record CondoItem(Guid Id, string Name);
public sealed record SupplierItem(Guid Id, string Name, string ExternalCode);
public sealed record InvoiceItem(Guid Id, Guid CondoId, Guid SupplierId, string InvoiceNumber,
    decimal Amount, DateOnly DueDate, DateTimeOffset CreatedAt, string? DocumentStatus = null, string? ReasonCode = null);
public sealed record NewInvoice(Guid CondoId, Guid SupplierId, string InvoiceNumber, decimal Amount, DateOnly DueDate, string FileName, byte[] Pdf);
public sealed record PaymentItem(Guid Id, Guid InvoiceId, decimal Amount, string Currency, string Status,
    DateTimeOffset ScheduledAt, string? ProviderReference, DateTimeOffset UpdatedAt);
public sealed record PaymentHistoryItem(string? PreviousStatus, string NewStatus, string EventType,
    Guid CorrelationId, DateTimeOffset CreatedAt, Guid? ActorUserId);
public sealed record ApiProblem(string? Title, Dictionary<string, string[]>? Errors);
