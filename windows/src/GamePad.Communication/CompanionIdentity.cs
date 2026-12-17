using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace GamePad.Communication;

/// <summary>
/// The PC's persistent identity: id, name and the self-signed TLS certificate. The certificate (with its
/// private key) is stored encrypted with DPAPI for the current Windows user.
/// </summary>
public sealed class CompanionIdentity : IDisposable
{
    private const string CertificateFile = "certificate.bin";
    private const string IdentityFile = "pc.json";
    private static readonly byte[] DpapiEntropy = "GamePad.Companion.Certificate.v1"u8.ToArray();

    private CompanionIdentity(string pcId, string pcName, X509Certificate2 certificate)
    {
        PcId = pcId;
        PcName = pcName;
        Certificate = certificate;
        FingerprintBytes = SHA256.HashData(certificate.RawData);
        Fingerprint = Convert.ToHexStringLower(FingerprintBytes);
    }

    public string PcId { get; }

    public string PcName { get; }

    public X509Certificate2 Certificate { get; }

    /// <summary>SHA-256 of the certificate DER, lowercase hex.</summary>
    public string Fingerprint { get; }

    public byte[] FingerprintBytes { get; }

    public static CompanionIdentity LoadOrCreate(string dataDirectory, string? pcName = null)
    {
        Directory.CreateDirectory(dataDirectory);
        var pcId = LoadOrCreatePcId(Path.Combine(dataDirectory, IdentityFile));
        var certificate = LoadOrCreateCertificate(Path.Combine(dataDirectory, CertificateFile));
        return new CompanionIdentity(pcId, pcName ?? Environment.MachineName, certificate);
    }

    public void Dispose() => Certificate.Dispose();

    private static string LoadOrCreatePcId(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.GetProperty("pcId").GetString() is { Length: > 0 } existing)
            {
                return existing;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // missing or unreadable: create a new identity
        }

        var id = Guid.NewGuid().ToString();
        File.WriteAllText(path, JsonSerializer.Serialize(new { pcId = id }));
        return id;
    }

    private static X509Certificate2 LoadOrCreateCertificate(string path)
    {
        if (File.Exists(path))
        {
            try
            {
                var pfx = ProtectedData.Unprotect(File.ReadAllBytes(path), DpapiEntropy, DataProtectionScope.CurrentUser);
                return X509CertificateLoader.LoadPkcs12(pfx, null, X509KeyStorageFlags.UserKeySet);
            }
            catch (CryptographicException)
            {
                // unreadable (other user, corrupted): replace it; paired phones will have to pair again
            }
        }

        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=GamePad Companion", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(20));

        // Export/import: Schannel cannot use an ephemeral key for a TLS server.
        var bytes = created.Export(X509ContentType.Pfx);
        File.WriteAllBytes(path, ProtectedData.Protect(bytes, DpapiEntropy, DataProtectionScope.CurrentUser));
        return X509CertificateLoader.LoadPkcs12(bytes, null, X509KeyStorageFlags.UserKeySet);
    }
}
