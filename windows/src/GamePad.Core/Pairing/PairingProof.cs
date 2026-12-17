using System.Security.Cryptography;
using System.Text;

namespace GamePad.Core.Pairing;

public enum PairingRole
{
    Phone,
    Pc,
}

/// <summary>Pairing key derivation and proofs (PROTOCOL.md §4.1).</summary>
public static class PairingProof
{
    public const int Iterations = 100_000;
    public const int NonceSize = 16;
    public const int TokenSize = 32;

    private static readonly byte[] SaltPrefix = "gamepad-pair-v1"u8.ToArray();

    public static byte[] DeriveKey(string normalizedCode, ReadOnlySpan<byte> pcNonce)
    {
        ArgumentNullException.ThrowIfNull(normalizedCode);
        var salt = new byte[SaltPrefix.Length + pcNonce.Length];
        SaltPrefix.CopyTo(salt, 0);
        pcNonce.CopyTo(salt.AsSpan(SaltPrefix.Length));
        return Rfc2898DeriveBytes.Pbkdf2(Encoding.ASCII.GetBytes(normalizedCode), salt, Iterations, HashAlgorithmName.SHA256, 32);
    }

    public static byte[] Compute(
        ReadOnlySpan<byte> key,
        PairingRole role,
        ReadOnlySpan<byte> fingerprint,
        ReadOnlySpan<byte> phoneNonce,
        ReadOnlySpan<byte> pcNonce,
        string deviceId)
    {
        ArgumentNullException.ThrowIfNull(deviceId);
        var label = role == PairingRole.Phone ? "phone"u8 : "pc"u8;
        var id = Encoding.UTF8.GetBytes(deviceId);
        var message = new byte[label.Length + fingerprint.Length + phoneNonce.Length + pcNonce.Length + id.Length];
        var offset = 0;
        foreach (var part in new[] { label.ToArray(), fingerprint.ToArray(), phoneNonce.ToArray(), pcNonce.ToArray(), id })
        {
            part.CopyTo(message, offset);
            offset += part.Length;
        }

        return HMACSHA256.HashData(key, message);
    }

    public static bool Verify(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual) =>
        CryptographicOperations.FixedTimeEquals(expected, actual);
}
