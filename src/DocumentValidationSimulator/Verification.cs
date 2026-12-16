using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MiPdf.Signatures;

namespace DocumentValidationSimulator;

public static class Verification
{
    public static string Check(byte[] pdf, string trust)
    {
        using var root = X509CertificateLoader.LoadCertificateFromFile(Path.Combine(trust, "root.cer"));
        var crl = File.ReadAllBytes(Path.Combine(trust, "demo.crl"));
        CheckDemoCrl(crl, root);
        var options = new SignatureValidationOptions
        {
            CheckCertificateChain = true,
            RevocationMode = X509RevocationMode.Online,
            RevocationSource = new LocalSource(crl),
        };
        options.TrustedRoots.Add(root);
        var signatures = PdfSignatureValidator.Validate(pdf, options).ToArray();
        if (signatures.Length == 0) return "SignatureMissing";
        if (signatures.Length != 1) return "SignatureInvalid";
        var signature = signatures[0];
        if (signature.IsIntegrityValid != true || !signature.CoversWholeDocument ||
            signature.SignedRevisionLength != pdf.Length || signature.Level != PadesLevel.BB)
            return "SignatureInvalid";
        if (signature.IsCertificateTrusted != true) return "CertificateNotTrusted";
        return signature.Verdict == SignatureVerdict.Passed ? "SignatureValid" : "SignatureInvalid";
    }

    // The local generator emits a v2 RSA/SHA-256 CRL. Enforce freshness at request time,
    // independently of the signing time declared in the PDF.
    private static void CheckDemoCrl(byte[] crl, X509Certificate2 root)
    {
        CertificateRevocationListBuilder.Load(crl, out _);
        var list = new AsnReader(crl, AsnEncodingRules.DER).ReadSequence();
        var body = list.ReadEncodedValue();
        list.ReadSequence(); // AlgorithmIdentifier
        using var key = root.GetRSAPublicKey();
        if (key == null || !key.VerifyData(body.Span, list.ReadBitString(out _), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new CryptographicException("Invalid CRL signature.");

        var fields = new AsnReader(body, AsnEncodingRules.DER).ReadSequence();
        fields.ReadInteger();
        fields.ReadSequence(); // AlgorithmIdentifier
        fields.ReadSequence(); // Issuer
        var now = DateTimeOffset.UtcNow;
        if (fields.ReadUtcTime() > now || fields.ReadUtcTime() <= now)
            throw new CryptographicException("CRL outside its validity interval.");
    }

    private sealed class LocalSource(byte[] crl) : IRevocationSource
    {
        public IReadOnlyList<byte[]> GetCrls(X509Certificate2 certificate) => [crl];
        public byte[]? GetOcspResponse(X509Certificate2 certificate, X509Certificate2 issuer) => null;
        public IReadOnlyList<X509Certificate2> GetIssuers(X509Certificate2 certificate) => [];
    }
}
