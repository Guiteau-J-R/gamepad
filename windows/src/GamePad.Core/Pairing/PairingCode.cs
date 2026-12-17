using System.Security.Cryptography;
using System.Text;

namespace GamePad.Core.Pairing;

/// <summary>8-character Crockford base32 pairing code, shown as XXXX-XXXX (PROTOCOL.md §4.1).</summary>
public static class PairingCode
{
    public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    public const int Length = 8;

    public static string Generate()
    {
        Span<char> chars = stackalloc char[Length];
        for (var i = 0; i < Length; i++)
        {
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(chars);
    }

    /// <summary>Uppercase, without '-' and spaces, O→0, I/L→1. Returns null if the result is not a valid code.</summary>
    public static string? Normalize(string? input)
    {
        if (input is null)
        {
            return null;
        }

        var sb = new StringBuilder(Length);
        foreach (var raw in input)
        {
            var c = char.ToUpperInvariant(raw);
            switch (c)
            {
                case '-' or ' ':
                    continue;
                case 'O':
                    c = '0';
                    break;
                case 'I' or 'L':
                    c = '1';
                    break;
            }

            if (!Alphabet.Contains(c, StringComparison.Ordinal))
            {
                return null;
            }

            sb.Append(c);
        }

        return sb.Length == Length ? sb.ToString() : null;
    }

    public static string Format(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return code.Length == Length ? $"{code[..4]}-{code[4..]}" : code;
    }
}
