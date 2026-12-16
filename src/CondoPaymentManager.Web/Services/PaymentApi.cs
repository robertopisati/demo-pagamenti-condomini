using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CondoPaymentManager.Web.Services;

public sealed record Enrollment(string Key, string Ticket);
public sealed record Recovery(string[] RecoveryCodes);

public sealed class PaymentApi(HttpClient http, DemoSession session)
{
    public Task<Enrollment> StartAsync(string email, string password, string enrollmentCode) =>
        SendAsync<Enrollment>(HttpMethod.Post, "auth/enrollment/start", new { email, password, enrollmentCode }, false);

    public Task<Recovery> ConfirmAsync(string email, string ticket, string totp) =>
        SendAsync<Recovery>(HttpMethod.Post, "auth/enrollment/confirm", new { email, ticket, totp }, false);

    public async Task LoginAsync(string email, string password, string? totp, string? recoveryCode)
    {
        var response = await SendAsync<LoginResponse>(HttpMethod.Post, "auth/login", new { email, password, totp, recoveryCode }, authenticate: false);
        if (string.IsNullOrWhiteSpace(response.AccessToken) || response.ExpiresIn <= 0 ||
            !string.Equals(response.TokenType, "Bearer", StringComparison.OrdinalIgnoreCase))
        {
            throw new ApiException("La risposta di accesso non è valida.");
        }

        session.Start(email, response);
    }

    public Task<InvoiceView[]> PendingAsync() => SendAsync<InvoiceView[]>(HttpMethod.Get, "invoice-approvals");
    public Task<InvoiceView> PendingAsync(Guid id) => SendAsync<InvoiceView>(HttpMethod.Get, $"invoice-approvals/{id}");
    public Task<ApprovalReceipt> ApprovePendingAsync(Guid id) =>
        SendAsync<ApprovalReceipt>(HttpMethod.Post, $"invoice-approvals/{id}/approve");

    public Task<CondoItem[]> CondosAsync() => SendAsync<CondoItem[]>(HttpMethod.Get, "condos");
    public Task<SupplierItem[]> SuppliersAsync() => SendAsync<SupplierItem[]>(HttpMethod.Get, "suppliers");
    public Task<InvoiceItem[]> InvoicesAsync() => SendAsync<InvoiceItem[]>(HttpMethod.Get, "invoices");
    public Task<InvoiceItem> InvoiceAsync(Guid id) => SendAsync<InvoiceItem>(HttpMethod.Get, $"invoices/{id}");
    public Task<InvoiceItem> RegisterAsync(NewInvoice invoice) => SendAsync<InvoiceItem>(HttpMethod.Post, "invoices", invoice);
    public Task<PaymentItem> ApproveAsync(Guid id) => SendAsync<PaymentItem>(HttpMethod.Post, $"invoices/{id}/approve");
    public Task<PaymentItem[]> PaymentsAsync() => SendAsync<PaymentItem[]>(HttpMethod.Get, "payments");
    public Task<PaymentItem> PaymentAsync(Guid id) => SendAsync<PaymentItem>(HttpMethod.Get, $"payments/{id}");
    public Task<PaymentHistoryItem[]> HistoryAsync(Guid id) => SendAsync<PaymentHistoryItem[]>(HttpMethod.Get, $"payments/{id}/events");
    public Task<NotificationPage> NotificationsAsync(Guid? after, CancellationToken cancellationToken) =>
        SendAsync<NotificationPage>(HttpMethod.Get, after is Guid cursor ? $"notifications?after={cursor:D}" : "notifications",
            cancellationToken: cancellationToken);
    public Task<NoticeRead> ReadNotificationAsync(Guid id, CancellationToken cancellationToken) =>
        SendAsync<NoticeRead>(HttpMethod.Put, $"notifications/{id}/read", cancellationToken: cancellationToken);

    public Task<byte[]> DocumentAsync(Guid id) => SendAsync<byte[]>(HttpMethod.Get, $"invoice-approvals/{id}/document");

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null, bool authenticate = true,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(method, $"api/{path}");
        var token = authenticate ? session.GetToken() : null;
        if (authenticate && token is null)
        {
            throw new ApiException("Accedi per continuare.");
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == HttpStatusCode.Unauthorized && token is not null)
                {
                    session.Reject(token);
                    throw new ApiException("La sessione è scaduta. Accedi di nuovo.");
                }

                var problem = response.Content.Headers.ContentType?.MediaType == "application/problem+json"
                    ? await response.Content.ReadFromJsonAsync<ApiProblem>(cancellationToken)
                    : null;
                var message = response.StatusCode switch
                {
                    HttpStatusCode.Forbidden => "Non hai i permessi per questa operazione.",
                    HttpStatusCode.Unauthorized => "Accesso non riuscito. Verifica i dati e usa un codice nuovo. Se il problema persiste, attendi cinque minuti.",
                    HttpStatusCode.TooManyRequests => "Troppi tentativi. Attendi prima di riprovare.",
                    >= HttpStatusCode.InternalServerError => "Il servizio non è disponibile. Riprova più tardi.",
                    _ => problem?.Title ?? "Non è stato possibile completare l’operazione.",
                };
                throw new ApiException(message, problem?.Errors);
            }

            if (typeof(T) == typeof(byte[])) return (T)(object)await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return await response.Content.ReadFromJsonAsync<T>(cancellationToken) ??
                throw new ApiException("Il servizio ha restituito una risposta vuota.");
        }
        catch (HttpRequestException)
        {
            throw new ApiException("Connessione al servizio non disponibile.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new ApiException("Il servizio non ha risposto in tempo.");
        }
        catch (JsonException)
        {
            throw new ApiException("Il servizio ha restituito una risposta non leggibile.");
        }
    }
}

public sealed class ApiException(string message, Dictionary<string, string[]>? errors = null) : Exception(message)
{
    public Dictionary<string, string[]>? Errors { get; } = errors;
}
