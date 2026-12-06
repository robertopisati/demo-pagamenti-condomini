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

    public async Task<IReadOnlyList<Invoice>> ListInvoicesAsync(CancellationToken cancellationToken) =>
        await db.Invoices.AsNoTracking().OrderBy(x => x.DueDate).ThenBy(x => x.Id).ToListAsync(cancellationToken);

    public Task<Invoice?> FindInvoiceAsync(Guid id, CancellationToken cancellationToken) =>
        db.Invoices.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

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
            db.Entry(invoice).State = EntityState.Detached;
            if (await db.Invoices.AnyAsync(x => x.CondoId == invoice.CondoId &&
                x.SupplierId == invoice.SupplierId && x.InvoiceNumber == invoice.InvoiceNumber, cancellationToken))
            {
                return false;
            }

            throw;
        }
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
        if (paymentEvent.ActorUserId is Guid recipient)
        {
            notification = new Notification
            {
                Id = Guid.NewGuid(), UserId = recipient, PaymentEventId = paymentEvent.Id,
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
