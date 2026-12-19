using System.Security.Cryptography;

namespace HarishERP.AuthServer.Services;

// RFC 6238 TOTP check shared by OIDC/admin login so every credential path enforces the same second factor.
public static class TotpGuard
{
    public static bool TryVerify(string base32Secret, string? code, out long counter)
    {
        counter = 0;
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(code)) return false;
        try
        {
            var secret = Base32Decode(base32Secret);
            var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
            for (var offset = 0; offset <= 1; offset++)
            {
                var candidate = step - offset;
                if (GenerateOtp(secret, candidate) == code.Trim())
                {
                    counter = candidate;
                    return true;
                }
            }
            return false;
        }
        catch
        {
            return false;
        }
    }

    private static string GenerateOtp(byte[] secret, long counter)
    {
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);
        using var hmac = new HMACSHA1(secret);
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | ((hash[offset + 1] & 0xFF) << 16) |
                     ((hash[offset + 2] & 0xFF) << 8) | (hash[offset + 3] & 0xFF);
        return (binary % 1_000_000).ToString("000000");
    }

    private static byte[] Base32Decode(string base32)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var data = new List<byte>();
        int bits = 0, value = 0;
        foreach (var c in base32.ToUpperInvariant())
        {
            var idx = alphabet.IndexOf(c);
            if (idx < 0) continue;
            value = (value << 5) | idx;
            bits += 5;
            if (bits >= 8)
            {
                data.Add((byte)((value >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }
        return data.ToArray();
    }
}
