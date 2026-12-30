using System;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

// Test only. No PFX files, key containers or operating-system trust changes.
internal sealed class Fixture : IDisposable
{
    internal readonly X509Certificate2 Server;
    internal readonly X509Certificate2 Anchor;

    internal Fixture(bool expired = false, bool clientOnly = false)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        var usage = clientOnly ? "1.3.6.1.5.5.7.3.2" : "1.3.6.1.5.5.7.3.1";
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid(usage) }, true));
        var now = DateTimeOffset.UtcNow;
        Server = request.CreateSelfSigned(now.AddMinutes(-2), now.AddMinutes(expired ? -1 : 10));
        Anchor = new X509Certificate2(Server.RawData);
    }

    internal X509ChainPolicy Policy() => new X509ChainPolicy
    {
        TrustMode = X509ChainTrustMode.CustomRootTrust,
        CustomTrustStore = { Anchor },
        RevocationMode = X509RevocationMode.Offline,
        RevocationFlag = X509RevocationFlag.ExcludeRoot,
        DisableCertificateDownloads = true,
        ApplicationPolicy = { new Oid("1.3.6.1.5.5.7.3.1") }
    };

    public void Dispose() { Anchor.Dispose(); Server.Dispose(); }
}
