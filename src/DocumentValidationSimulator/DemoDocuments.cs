using MiPdf;
using MiPdf.Fonts;
using MiPdf.Signatures;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DocumentValidationSimulator;

public static class DemoDocuments
{
    public static void Generate(string directory)
    {
        Directory.CreateDirectory(directory);
        var trust = Directory.CreateDirectory(Path.Combine(directory, "trust")).FullName;
        var settings = Path.Combine(directory, "documents.env");
        if (!File.Exists(settings))
            File.WriteAllLines(settings, [$"DOCUMENT_PASSWORD={RandomNumberGenerator.GetHexString(64)}",
                $"DOCUMENT_TOKEN={RandomNumberGenerator.GetHexString(64)}"]);
        var password = File.ReadLines(settings).Single(line => line.StartsWith("DOCUMENT_PASSWORD=")).Split('=')[1];
        var token = File.ReadLines(settings).Single(line => line.StartsWith("DOCUMENT_TOKEN=")).Split('=')[1];
        File.WriteAllText(Path.Combine(directory, "client.env"), $"Documents__Token={token}\n");
        File.WriteAllText(Path.Combine(directory, "server.env"),
            $"ValidationToken={token}\nKestrel__Endpoints__Simulator__Certificate__Password={password}\n");
        var now = DateTimeOffset.UtcNow;
        var renewedRoot = false;
        using var root = Certificate("root", "Condo Demo Root CA");
        using var signer = Certificate("signer", "Demo Invoice Signer", root);
        using var tls = Certificate("https", "validation");
        File.WriteAllBytes(Path.Combine(directory, "https.cer"), tls.RawData);
        File.WriteAllBytes(Path.Combine(trust, "root.cer"), root.RawData);
        var crl = new CertificateRevocationListBuilder().Build(root, now.ToUnixTimeSeconds(), now.AddDays(30),
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1, now.AddMinutes(-1));
        File.WriteAllBytes(Path.Combine(trust, "demo.crl"), crl);

        using var doc = PdfDocument.Create();
        using (var canvas = doc.AddPage().GetCanvas())
        {
            string[] lines = ["FATTURA DEMO   /   001", "Servizi Demo   -   Condominio Esempio",
                "Manutenzione ordinaria", "Totale   EUR 125,00", "Documento sintetico senza valore fiscale"];
            for (int i = 0; i < lines.Length; i++)
                canvas.DrawText(lines[i], PdfStandardFont.Helvetica, i == 0 ? 22 : 14, 60, 740 - 50 * i);
        }
        using var stream = new MemoryStream();
        doc.Save(stream);
        var pdf = stream.ToArray();
        var signed = PdfSigner.Sign(pdf, signer, new PdfSignatureOptions
        {
            PageNumber = 1, Rectangle = new PdfRectangle(60, 55, 360, 145), SigningTime = now,
            Appearance = new PdfSignatureAppearance
            {
                Text = $"Firmato digitalmente\nDemo Invoice Signer\nCondo Demo Root CA\n{now:yyyy-MM-dd HH:mm:ss} UTC",
            },
        });
        if (Verification.Check(signed, trust) != "SignatureValid" || Verification.Check(pdf, trust) != "SignatureMissing")
            throw new CryptographicException("Document verification failed.");
        File.WriteAllBytes(Path.Combine(directory, "invoice-signed.pdf"), signed);
        File.WriteAllBytes(Path.Combine(directory, "invoice-unsigned.pdf"), pdf);

        X509Certificate2 Certificate(string name, string subject, X509Certificate2? issuer = null)
        {
            var path = Path.Combine(directory, name + ".pfx");
            if (File.Exists(path) && !(renewedRoot && issuer != null))
            {
                var existing = X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.EphemeralKeySet);
                if (existing.HasPrivateKey && existing.NotBefore.ToUniversalTime() <= now &&
                    existing.NotAfter.ToUniversalTime() > now.AddDays(name == "root" ? 32 : 1)) return existing;
                existing.Dispose();
            }
            using var key = RSA.Create(2048);
            var request = new CertificateRequest("CN=" + subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            var ca = name == "root";
            if (ca) renewedRoot = true;
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(ca, false, 0, true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(ca ?
                X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign : X509KeyUsageFlags.DigitalSignature, true));
            if (name == "https")
            {
                var names = new SubjectAlternativeNameBuilder();
                names.AddDnsName("validation");
                names.AddDnsName("localhost");
                request.CertificateExtensions.Add(names.Build());
            }
            using var cert = issuer == null ? request.CreateSelfSigned(now.AddDays(-1), now.AddYears(2)) :
                request.Create(issuer, now.AddHours(-1), new[] { now.AddYears(1), issuer.NotAfter.ToUniversalTime() }.Min(),
                    RandomNumberGenerator.GetBytes(16)).CopyWithPrivateKey(key);
            File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx, password));
            return X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.EphemeralKeySet);
        }
    }
}
