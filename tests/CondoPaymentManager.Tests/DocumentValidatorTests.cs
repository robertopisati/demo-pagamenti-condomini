extern alias simulator;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using CondoPaymentManager.Core;
using CondoPaymentManager.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace CondoPaymentManager.Tests;

public sealed class DocumentValidatorTests
{
    [Fact]
    public async Task SimulatorRequiresHttpsAndTechnicalToken()
    {
        using var factory = new WebApplicationFactory<simulator::Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("ValidationToken", "synthetic")
                .UseSetting("TrustDirectory", TestDocuments.Trust));
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        const string endpoint = "/api/v1/validations";
        using var content = new ByteArrayContent(TestDocuments.Signed);
        content.Headers.ContentType = new("application/pdf");
        client.DefaultRequestHeaders.Add("X-Correlation-ID", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(endpoint, content)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(endpoint, content)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "synthetic");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("http://localhost" + endpoint, content)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(endpoint, content)).StatusCode);
    }

    [Theory]
    [InlineData("timeout")]
    [InlineData("http")]
    [InlineData("hash")]
    [InlineData("unknown")]
    [InlineData("inconsistent")]
    [InlineData("malformed")]
    [InlineData("valid")]
    public async Task OnlyConsistentSuccessfulReplyCanEnableApproval(string scenario)
    {
        var document = TestDocuments.Valid(Guid.NewGuid());
        using var http = new HttpClient(new Handler(scenario, document));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Documents:Url"] = "https://validation:5444",
            ["Documents:Token"] = "test",
        }).Build();
        var validator = new DocumentValidator(http, config, NullLogger<DocumentValidator>.Instance);
        Assert.True(validator.IsReadable(document.Original));
        Assert.False(validator.IsReadable("%PDF-1.7\n%%EOF"u8.ToArray()));
        var result = await validator.ValidateAsync(document, default);
        Assert.Equal(scenario == "valid" ? "Valid" : "Unavailable", result.Status);
    }

    private sealed class Handler(string scenario, InvoiceDocument document) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal("https://validation:5444/api/v1/validations", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer test", request.Headers.Authorization!.ToString());
            Assert.True(Guid.TryParse(request.Headers.GetValues("X-Correlation-ID").Single(), out _));
            Assert.Equal("application/pdf", request.Content!.Headers.ContentType!.MediaType);
            Assert.Equal(document.Original, await request.Content.ReadAsByteArrayAsync(token));
            if (scenario == "timeout") throw new TaskCanceledException();
            if (scenario == "http") return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = scenario == "malformed" ? new StringContent("{", null, "application/json") : JsonContent.Create(new
                {
                    status = scenario == "unknown" ? "Unknown" : "Valid",
                    reasonCode = scenario == "inconsistent" ? "SignatureMissing" : "SignatureValid",
                    documentSha256 = scenario == "hash" ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(document.Original)),
                    validatedAtUtc = DateTimeOffset.UtcNow,
                }),
            };
        }
    }
}
