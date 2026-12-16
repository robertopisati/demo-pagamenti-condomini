namespace CondoPaymentManager.Core;

public sealed record RegisterInvoice(Guid CondoId, Guid SupplierId, string? InvoiceNumber, decimal Amount, DateOnly DueDate, string? FileName, byte[]? Pdf);

public sealed record InvoiceRegistration(Invoice? Invoice, IReadOnlyDictionary<string, string[]> Errors, bool IsDuplicate = false);

public sealed class PaymentManagementService(IPaymentManagementStore store, TimeProvider clock, IDocumentValidator validator)
{
    private static readonly TimeZoneInfo Rome = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    public static DateTimeOffset GetScheduledAt(DateOnly dueDate) =>
        TimeZoneInfo.ConvertTimeToUtc(dueDate.ToDateTime(TimeOnly.MinValue), Rome);

    public async Task<InvoiceRegistration> RegisterAsync(RegisterInvoice request, Guid actorUserId, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var number = request.InvoiceNumber?.Trim();
        if (string.IsNullOrEmpty(number) || number.Length > Invoice.NumberMaxLength)
        {
            errors["invoiceNumber"] = [$"Indicare un numero di fattura di massimo {Invoice.NumberMaxLength} caratteri."];
        }

        if (!PaymentAmount.IsValid(request.Amount))
        {
            errors["amount"] = ["Indicare un importo positivo rappresentabile con al massimo due decimali."];
        }

        // Midnight in Rome must have a representable UTC instant.
        if (request.DueDate == DateOnly.MinValue)
        {
            errors["dueDate"] = ["Indicare una data di scadenza valida."];
        }

        if (request.CondoId == Guid.Empty)
        {
            errors["condoId"] = ["Indicare il condominio."];
        }

        if (request.SupplierId == Guid.Empty)
        {
            errors["supplierId"] = ["Indicare il fornitore."];
        }

        if (errors.Count != 0)
        {
            return new InvoiceRegistration(null, errors);
        }

        if (!await store.CondoExistsAsync(request.CondoId, cancellationToken))
        {
            errors["condoId"] = ["Il condominio indicato non esiste."];
        }

        if (!await store.SupplierExistsAsync(request.SupplierId, cancellationToken))
        {
            errors["supplierId"] = ["Il fornitore indicato non esiste."];
        }

        if (errors.Count != 0)
        {
            return new InvoiceRegistration(null, errors);
        }

        var fileName = Path.GetFileName(request.FileName?.Replace('\\', '/'))?.Trim();
        if (fileName is not { Length: > 4 and <= 128 } || fileName.Any(char.IsControl) ||
            !fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
            request.Pdf is not { Length: > 0 and <= InvoiceDocument.MaxBytes } pdf || !validator.IsReadable(pdf))
        {
            errors["pdf"] = ["Allegare un PDF leggibile e non cifrato di massimo 5 MiB."];
            return new InvoiceRegistration(null, errors);
        }

        var id = Guid.NewGuid();
        var document = new InvoiceDocument
        {
            InvoiceId = id, FileName = fileName, Original = pdf,
            Sha256 = System.Security.Cryptography.SHA256.HashData(pdf),
        };
        var invoice = new Invoice
        {
            Id = id,
            Document = document,
            CondoId = request.CondoId,
            SupplierId = request.SupplierId,
            InvoiceNumber = number!,
            Amount = request.Amount,
            DueDate = request.DueDate,
            CreatedAt = clock.GetUtcNow(),
            RegisteredByUserId = actorUserId,
        };

        if (!await store.TryAddInvoiceAsync(invoice, cancellationToken))
            return new InvoiceRegistration(null, errors, IsDuplicate: true);

        var result = await validator.ValidateAsync(document, cancellationToken);
        await store.CompleteValidationAsync(invoice, result, cancellationToken);
        return new InvoiceRegistration(invoice, errors);
    }

    public async Task<Payment?> ApproveAsync(Guid invoiceId, Guid correlationId, Guid actorUserId, CancellationToken cancellationToken)
    {
        var existing = await store.FindPaymentByInvoiceAsync(invoiceId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var invoice = await store.FindInvoiceAsync(invoiceId, cancellationToken);
        if (invoice?.Document?.Status != "Valid")
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var scheduledUtc = GetScheduledAt(invoice.DueDate);
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            InvoiceId = invoice.Id,
            Amount = invoice.Amount,
            Status = PaymentStatus.Authorized,
            IdempotencyKey = invoice.Id,
            ScheduledAt = scheduledUtc,
            UpdatedAt = now,
        };
        var paymentEvent = new PaymentEvent
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            NewStatus = PaymentStatus.Authorized,
            EventType = nameof(PaymentStatus.Authorized),
            CorrelationId = correlationId,
            ActorUserId = actorUserId,
            CreatedAt = now,
        };
        var job = new Job
        {
            Id = Guid.NewGuid(),
            PaymentId = payment.Id,
            Kind = JobKind.Execute,
            Status = JobStatus.Pending,
            AvailableAt = scheduledUtc,
        };

        return await store.SaveApprovalAsync(payment, paymentEvent, job, cancellationToken);
    }
}
