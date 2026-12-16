using System.Security.Claims;
using CondoPaymentManager.Core;
using Microsoft.AspNetCore.Http.HttpResults;

namespace CondoPaymentManager.Api;

internal static class PaymentManagementEndpoints
{
    internal static void MapPaymentManagement(this WebApplication app)
    {
        var approvals = app.MapGroup("/api/invoice-approvals").RequireAuthorization(ApiAuthentication.ApprovalPolicy)
            .WithTags("Approvazione fatture").ProducesProblem(401).ProducesProblem(403);
        approvals.MapGet("/{id:guid}/document", async (Guid id, IPaymentManagementStore store,
            ClaimsPrincipal user, HttpResponse response, CancellationToken token) =>
        {
            var document = await store.DownloadAsync(id, user.IsInRole(DemoUser.Administrator), token);
            response.Headers.CacheControl = "no-store";
            response.Headers.XContentTypeOptions = "nosniff";
            return document is null ? Unavailable() : Results.File(document.Original, "application/pdf", document.FileName);
        }).Produces(200, contentType: "application/pdf").ProducesProblem(404);
        approvals.MapGet("", (IPaymentManagementStore store, CancellationToken token) =>
            store.PendingInvoicesAsync(null, token));
        approvals.MapGet("/{id:guid}", async (Guid id, IPaymentManagementStore store, CancellationToken token) =>
            (await store.PendingInvoicesAsync(id, token)).SingleOrDefault() is { } invoice
                ? Results.Ok(invoice) : Unavailable()).Produces<PendingInvoice>().ProducesProblem(404);
        approvals.MapPost("/{id:guid}/approve", ApprovePendingAsync).Produces<ApprovalReceipt>().ProducesProblem(404);

        var api = app.MapGroup("/api").RequireAuthorization(ApiAuthentication.AdministratorPolicy)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);
        api.MapGet("/condos", async (IPaymentManagementStore store, CancellationToken token) =>
            TypedResults.Ok((await store.ListCondosAsync(token)).Select(CondoResponse.From)))
            .WithTags("Anagrafiche").WithSummary("Elenca i condomini");
        api.MapGet("/suppliers", async (IPaymentManagementStore store, CancellationToken token) =>
            TypedResults.Ok((await store.ListSuppliersAsync(token)).Select(SupplierResponse.From)))
            .WithTags("Anagrafiche").WithSummary("Elenca i fornitori");

        var invoices = api.MapGroup("/invoices").WithTags("Fatture");
        invoices.MapGet("", async (IPaymentManagementStore store, CancellationToken token) =>
            TypedResults.Ok((await store.ListInvoicesAsync(token)).Select(InvoiceResponse.From)))
            .WithSummary("Elenca le fatture");
        invoices.MapGet("/{id:guid}", GetInvoiceAsync).WithSummary("Consulta una fattura")
            .ProducesProblem(StatusCodes.Status404NotFound);
        invoices.MapPost("", RegisterAsync).WithSummary("Registra una fattura")
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(8 * 1024 * 1024))
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict);
        invoices.MapPost("/{id:guid}/approve", ApproveAsync).WithSummary("Approva una fattura")
            .ProducesProblem(StatusCodes.Status404NotFound);

        var payments = api.MapGroup("/payments").WithTags("Disposizioni");
        payments.MapGet("", async (IPaymentManagementStore store, CancellationToken token) =>
            TypedResults.Ok((await store.ListPaymentsAsync(token)).Select(PaymentResponse.From)))
            .WithSummary("Elenca le disposizioni di pagamento");
        payments.MapGet("/{id:guid}", GetPaymentAsync).WithSummary("Consulta una disposizione")
            .ProducesProblem(StatusCodes.Status404NotFound);
        payments.MapGet("/{id:guid}/events", GetPaymentEventsAsync).WithSummary("Consulta lo storico della disposizione")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Ok<InvoiceResponse>, ProblemHttpResult>> GetInvoiceAsync(
        Guid id, IPaymentManagementStore store, CancellationToken token)
    {
        var invoice = await store.FindInvoiceAsync(id, token);
        return invoice is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Fattura non trovata.")
            : TypedResults.Ok(InvoiceResponse.From(invoice));
    }

    private static async Task<Results<Created<InvoiceResponse>, ValidationProblem, ProblemHttpResult>> RegisterAsync(
        RegisterInvoiceRequest request, PaymentManagementService service, ClaimsPrincipal user, ILogger<Program> logger, CancellationToken token)
    {
        var actorId = ApiAuthentication.GetSubject(user);
        var result = await service.RegisterAsync(
            new RegisterInvoice(request.CondoId, request.SupplierId, request.InvoiceNumber, request.Amount, request.DueDate, request.FileName, request.Pdf), actorId, token);

        if (result.IsDuplicate)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Fattura già registrata.");
        }

        if (result.Invoice is not { } invoice)
        {
            return TypedResults.ValidationProblem(result.Errors.ToDictionary());
        }

        logger.LogInformation("Invoice {InvoiceId} registered by {ActorId}", invoice.Id, actorId);
        return TypedResults.Created($"/api/invoices/{invoice.Id}", InvoiceResponse.From(invoice));
    }

    private sealed record ApprovalReceipt(Guid InvoiceId);

    private static IResult Unavailable() =>
        Results.Problem(statusCode: 404, title: "Fattura non disponibile o non più in attesa di approvazione.");

    private static async Task<IResult> ApprovePendingAsync(Guid id, PaymentManagementService service,
        IPaymentManagementStore store, ClaimsPrincipal user, CancellationToken token)
    {
        var correlationId = Guid.NewGuid();
        var payment = await service.ApproveAsync(id, correlationId, ApiAuthentication.GetSubject(user), token);
        // A concurrent winner or a replay returns the existing payment. Only acknowledge our own commit.
        return payment is not null && await store.IsApprovalRequestAsync(payment.Id, correlationId, token)
            ? Results.Ok(new ApprovalReceipt(id)) : Unavailable();
    }

    private static async Task<Results<Ok<PaymentResponse>, ProblemHttpResult>> ApproveAsync(
        Guid id, PaymentManagementService service, ClaimsPrincipal user, ILogger<Program> logger, CancellationToken token)
    {
        var correlationId = Guid.NewGuid();
        var actorId = ApiAuthentication.GetSubject(user);
        var payment = await service.ApproveAsync(id, correlationId, actorId, token);
        if (payment is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Fattura non trovata.");
        }

        logger.LogInformation(
            "Invoice approval resolved for invoice {InvoiceId}, payment {PaymentId}, request {CorrelationId}, actor {ActorId}",
            id, payment.Id, correlationId, actorId);
        return TypedResults.Ok(PaymentResponse.From(payment));
    }

    private static async Task<Results<Ok<PaymentResponse>, ProblemHttpResult>> GetPaymentAsync(
        Guid id, IPaymentManagementStore store, CancellationToken token)
    {
        var payment = await store.FindPaymentAsync(id, token);
        return payment is null
            ? TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Disposizione non trovata.")
            : TypedResults.Ok(PaymentResponse.From(payment));
    }

    private static async Task<Results<Ok<IEnumerable<PaymentEventResponse>>, ProblemHttpResult>> GetPaymentEventsAsync(
        Guid id, IPaymentManagementStore store, CancellationToken token)
    {
        if (await store.FindPaymentAsync(id, token) is null)
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: "Disposizione non trovata.");
        }

        return TypedResults.Ok((await store.ListPaymentEventsAsync(id, token)).Select(PaymentEventResponse.From));
    }
}
