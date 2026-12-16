using CondoPaymentManager.Core;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CondoPaymentManager.Infrastructure;

public sealed class EfPaymentManagementStore(PaymentDbContext db) : IPaymentManagementStore
{
    public async Task<IReadOnlyList<Condo>> ListCondosAsync(CancellationToken cancellationToken) =>
        await db.Condos.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Supplier>> ListSuppliersAsync(CancellationToken cancellationToken) =>
        await db.Suppliers.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public Task<PendingInvoice[]> PendingInvoicesAsync(Guid? id, CancellationToken cancellationToken) =>
        (from invoice in db.Invoices
         join condo in db.Condos on invoice.CondoId equals condo.Id
         join supplier in db.Suppliers on invoice.SupplierId equals supplier.Id
         where invoice.Document != null && invoice.Document.Status == "Valid" && (id == null || invoice.Id == id) && !db.Payments.Any(p => p.InvoiceId == invoice.Id)
         orderby invoice.DueDate, invoice.Id
         select new PendingInvoice(invoice.Id, invoice.InvoiceNumber, condo.Name, supplier.Name,
             invoice.Amount, invoice.DueDate, invoice.CreatedAt)).ToArrayAsync(cancellationToken);

    public Task<bool> IsApprovalRequestAsync(Guid paymentId, Guid correlationId, CancellationToken cancellationToken) =>
        db.PaymentEvents.AnyAsync(e => e.PaymentId == paymentId && e.CorrelationId == correlationId &&
            e.NewStatus == PaymentStatus.Authorized, cancellationToken);

    public async Task<IReadOnlyList<InvoiceSummary>> ListInvoicesAsync(CancellationToken cancellationToken) =>
        await db.Invoices.AsNoTracking().OrderBy(x => x.DueDate).ThenBy(x => x.Id)
            .Select(x => new InvoiceSummary(x, x.Document == null ? null : x.Document.Status,
                x.Document == null ? null : x.Document.ReasonCode)).ToListAsync(cancellationToken);

    public Task<Invoice?> FindInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        db.Invoices.Include(x => x.Document).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<bool> CondoExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Condos.AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> SupplierExistsAsync(Guid id, CancellationToken cancellationToken) =>
        db.Suppliers.AnyAsync(x => x.Id == id, cancellationToken);

    public async Task<bool> TryAddInvoiceAsync(Invoice invoice, CancellationToken cancellationToken)
    {
        db.Invoices.Add(invoice);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException error) when (IsUniqueViolation(error))
        {
            db.Entry(invoice.Document!).State = EntityState.Detached;
            db.Entry(invoice).State = EntityState.Detached;
            if (await db.Invoices.AnyAsync(x => x.CondoId == invoice.CondoId &&
                x.SupplierId == invoice.SupplierId && x.InvoiceNumber == invoice.InvoiceNumber, cancellationToken))
            {
                return false;
            }

            throw;
        }
    }

    public Task<InvoiceDocument?> DownloadAsync(Guid id, bool administrator, CancellationToken token) =>
        db.InvoiceDocuments.AsNoTracking().SingleOrDefaultAsync(d => d.InvoiceId == id &&
            (administrator || (d.Status == "Valid" && !db.Payments.Any(p => p.InvoiceId == id))), token);

    public async Task CompleteValidationAsync(Invoice invoice, DocumentResult result, CancellationToken token)
    {
        // EF checks the original Pending status and digest in the UPDATE and rolls back both writes on conflict.
        invoice.Document!.Complete(result);
        if (result.Status == "Valid")
        {
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(), UserId = DemoUser.ApproverId, InvoiceId = invoice.Id,
                CreatedAt = DateTimeOffset.UtcNow, Message = $"Nuova fattura da approvare: {invoice.InvoiceNumber}.",
            });
        }
        await db.SaveChangesAsync(token);
    }

    public async Task<IReadOnlyList<Payment>> ListPaymentsAsync(CancellationToken cancellationToken) =>
        await db.Payments.AsNoTracking().OrderBy(x => x.ScheduledAt).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public Task<Payment?> FindPaymentAsync(Guid id, CancellationToken cancellationToken) =>
        db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Payment?> FindPaymentByInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        db.Payments.AsNoTracking().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, cancellationToken);

    public async Task<IReadOnlyList<PaymentEvent>> ListPaymentEventsAsync(Guid paymentId, CancellationToken cancellationToken) =>
        await db.PaymentEvents.AsNoTracking().Where(x => x.PaymentId == paymentId)
            .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public async Task<Payment> SaveApprovalAsync(
        Payment payment,
        PaymentEvent paymentEvent,
        Job job,
        CancellationToken cancellationToken)
    {
        db.AddRange(payment, paymentEvent, job);
        Notification? notification = null;
        if (paymentEvent.ActorUserId is not null)
        {
            notification = new Notification
            {
                Id = Guid.NewGuid(), UserId = DemoUser.AdministratorId, PaymentEventId = paymentEvent.Id,
                CreatedAt = paymentEvent.CreatedAt, Message = "Pagamento autorizzato.",
            };
            db.Notifications.Add(notification);
        }

        try
        {
            // Approval and its notification become visible in the same transaction.
            await db.SaveChangesAsync(cancellationToken);
            return payment;
        }
        catch (DbUpdateException error) when (IsUniqueViolation(error))
        {
            if (notification is not null)
            {
                db.Entry(notification).State = EntityState.Detached;
            }

            db.Entry(job).State = EntityState.Detached;
            db.Entry(paymentEvent).State = EntityState.Detached;
            db.Entry(payment).State = EntityState.Detached;

            // The unique index arbitrates concurrent requests across API processes.
            var existing = await FindPaymentByInvoiceAsync(payment.InvoiceId, cancellationToken);
            if (existing is not null)
            {
                return existing;
            }

            throw;
        }
    }

    internal static bool IsUniqueViolation(DbUpdateException error) =>
        error.InnerException is SqlException { Number: 2601 or 2627 };
}
