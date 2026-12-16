using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CondoPaymentManager.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MiPdf;

namespace CondoPaymentManager.Infrastructure;

public sealed class DocumentValidator(HttpClient http, IConfiguration config, ILogger<DocumentValidator> logger) : IDocumentValidator
{
    public bool IsReadable(byte[] pdf)
    {
        if (!pdf.AsSpan().StartsWith("%PDF-"u8) || pdf.AsSpan().IndexOf("%%EOF"u8) < 0) return false;
        try
        {
            using var document = PdfDocument.Open(pdf);
            return !document.IsEncrypted && document.PageCount > 0;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            logger.LogDebug("PDF rejected ({ErrorType})", error.GetType().Name);
            return false;
        }
    }

    public async Task<DocumentResult> ValidateAsync(InvoiceDocument document, CancellationToken token)
    {
        var correlation = Guid.NewGuid();
        var start = Stopwatch.GetTimestamp();
        var unavailable = new DocumentResult("Unavailable", null, null);
        var outcome = unavailable;
        try
        {
            var secret = config["Documents:Token"];
            if (!Uri.TryCreate(config["Documents:Url"], UriKind.Absolute, out var url) ||
                url.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(secret)) return unavailable;

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(url, "/api/v1/validations"));
            request.Headers.Authorization = new("Bearer", secret);
            request.Headers.Add("X-Correlation-ID", correlation.ToString());
            request.Content = new ByteArrayContent(document.Original);
            request.Content.Headers.ContentType = new("application/pdf");
            using var response = await http.SendAsync(request, token);
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != "application/json")
                return unavailable;
            var reply = await response.Content.ReadFromJsonAsync<Reply>(token);
            if (reply is null || reply.ValidatedAtUtc == default || reply.ValidatedAtUtc.Offset != TimeSpan.Zero ||
                reply.ValidatedAtUtc > DateTimeOffset.UtcNow ||
                !string.Equals(reply.DocumentSha256, Convert.ToHexString(document.Sha256), StringComparison.OrdinalIgnoreCase))
                return unavailable;
            if ((reply.Status, reply.ReasonCode) is ("Valid", "SignatureValid") or
                ("Invalid", "SignatureMissing" or "SignatureInvalid" or "CertificateNotTrusted"))
                outcome = new(reply.Status, reply.ReasonCode, reply.ValidatedAtUtc);
            return outcome;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or IOException or FormatException or InvalidOperationException ||
            error is OperationCanceledException && !token.IsCancellationRequested)
        {
            return unavailable;
        }
        finally
        {
            logger.LogInformation("Validation {Correlation} took {Duration} ms: {Outcome}",
                correlation, Stopwatch.GetElapsedTime(start).TotalMilliseconds, outcome.Status);
        }
    }

    private sealed record Reply(string Status, string ReasonCode, string DocumentSha256, DateTimeOffset ValidatedAtUtc);
}
