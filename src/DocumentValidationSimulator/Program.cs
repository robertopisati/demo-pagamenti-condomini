using System.Security.Cryptography;
using System.Text;
using DocumentValidationSimulator;

if (args is ["generate", var directory])
{
    DemoDocuments.Generate(Path.GetFullPath(directory));
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 5 * 1024 * 1024);
var app = builder.Build();
var secret = app.Configuration["ValidationToken"];
if (string.IsNullOrWhiteSpace(secret)) throw new InvalidOperationException("Missing ValidationToken.");
var trust = app.Configuration["TrustDirectory"] ?? "trust";

app.MapPost("/api/v1/validations", async (HttpRequest request, CancellationToken token) =>
{
    if (!request.IsHttps || !CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(request.Headers.Authorization.ToString()), Encoding.UTF8.GetBytes($"Bearer {secret}")))
        return Results.Unauthorized();
    if (request.ContentType != "application/pdf" || !Guid.TryParse(request.Headers["X-Correlation-ID"], out _))
        return Results.BadRequest();

    using var stream = new MemoryStream();
    await request.Body.CopyToAsync(stream, token);
    var pdf = stream.ToArray();
    try
    {
        var reason = Verification.Check(pdf, trust);
        return Results.Ok(new
        {
            status = reason == "SignatureValid" ? "Valid" : "Invalid",
            reasonCode = reason,
            documentSha256 = Convert.ToHexString(SHA256.HashData(pdf)),
            validatedAtUtc = DateTimeOffset.UtcNow,
        });
    }
    catch (Exception error) when (error is not OutOfMemoryException)
    {
        app.Logger.LogWarning("Verification unavailable ({ErrorType})", error.GetType().Name);
        return Results.StatusCode(503);
    }
});
app.Run();

public partial class Program;
