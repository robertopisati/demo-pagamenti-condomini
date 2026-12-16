extern alias simulator;

using CondoPaymentManager.Core;
using simulator::DocumentValidationSimulator;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace CondoPaymentManager.Tests;

internal sealed class TestDocuments : IDocumentValidator
{
    private static readonly Lazy<string> DirectoryPath = new(() =>
    {
        var path = Directory.CreateTempSubdirectory("invoice-tests-").FullName;
        DemoDocuments.Generate(path);
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(path, true);
        return path;
    });

    internal static string Trust => Path.Combine(DirectoryPath.Value, "trust");
    internal static byte[] Signed => File.ReadAllBytes(Path.Combine(DirectoryPath.Value, "invoice-signed.pdf"));
    internal static byte[] Unsigned => File.ReadAllBytes(Path.Combine(DirectoryPath.Value, "invoice-unsigned.pdf"));

    public bool IsReadable(byte[] pdf) => pdf.AsSpan().StartsWith("%PDF-"u8);

    public Task<DocumentResult> ValidateAsync(InvoiceDocument document, CancellationToken token)
    {
        var reason = Verification.Check(document.Original, Trust);
        return Task.FromResult(new DocumentResult(reason == "SignatureValid" ? "Valid" : "Invalid", reason, DateTimeOffset.UtcNow));
    }

    internal static InvoiceDocument Valid(Guid id)
    {
        var pdf = Signed;
        var document = new InvoiceDocument { InvoiceId = id, Original = pdf, Sha256 = SHA256.HashData(pdf), FileName = "demo.pdf" };
        document.Complete(new("Valid", "SignatureValid", DateTimeOffset.UtcNow));
        return document;
    }
}

public class SignatureTests
{
    [Fact]
    public void OnlyIntactTrustedSignatureCoversEntireFile()
    {
        var signed = TestDocuments.Signed;
        Assert.Equal("SignatureValid", Verification.Check(signed, TestDocuments.Trust));
        Assert.Equal("SignatureMissing", Verification.Check(TestDocuments.Unsigned, TestDocuments.Trust));
        Assert.Equal("SignatureInvalid", Verification.Check([.. signed, 32], TestDocuments.Trust));
        var other = Directory.CreateTempSubdirectory();
        try
        {
            DemoDocuments.Generate(other.FullName);
            var trust = Path.Combine(other.FullName, "trust");
            Assert.Equal("CertificateNotTrusted", Verification.Check(signed, trust));
            var password = File.ReadLines(Path.Combine(other.FullName, "documents.env")).First().Split('=')[1];
            using var ca = X509CertificateLoader.LoadPkcs12FromFile(Path.Combine(other.FullName, "root.pfx"),
                password, X509KeyStorageFlags.EphemeralKeySet);
            var expired = new CertificateRevocationListBuilder().Build(ca, 2, DateTimeOffset.UtcNow.AddDays(-1),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, DateTimeOffset.UtcNow.AddDays(-2));
            File.WriteAllBytes(Path.Combine(trust, "demo.crl"), expired);
            Assert.Throws<CryptographicException>(() => Verification.Check(signed, trust));
            File.Delete(Path.Combine(trust, "demo.crl"));
            Assert.Throws<FileNotFoundException>(() => Verification.Check(signed, trust));
        }
        finally { other.Delete(true); }
        signed[7] = signed[7] == 55 ? (byte)54 : (byte)55;
        Assert.Equal("SignatureInvalid", Verification.Check(signed, TestDocuments.Trust));
    }
}
