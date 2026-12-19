using System.Text;

namespace HarishERP.Infrastructure.Identity;

public static class TotpHelper
{
    public static string GenerateSecret(int bytes = 20)
    {
        var data = new byte[bytes];
        System.Security.Cryptography.RandomNumberGenerator.Fill(data);
        return Base32Encode(data);
    }

    public static string CurrentCode(string secret) => Compute(Base32Decode(secret), CurrentCounter());

    public static bool Verify(string secret, string code, int window = 1) =>
        TryVerify(secret, code, window, out _);

    public static bool TryVerify(string secret, string code, int window, out long matchedCounter)
    {
        matchedCounter = 0;
        byte[] key;
        try { key = Base32Decode(secret); } catch { return false; }
        var counter = CurrentCounter();
        var presented = Encoding.UTF8.GetBytes(code);
        var matched = false;
        for (var c = counter - window; c <= counter + window; c++)
        {
            var expected = Encoding.UTF8.GetBytes(Compute(key, c));
            if (System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(expected, presented))
            {
                matched = true;
                matchedCounter = c;
            }
        }
        return matched;
    }

    private static long CurrentCounter() =>
        (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds / 30;

    private static string Compute(byte[] key, long counter)
    {
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);
        using var hmac = new System.Security.Cryptography.HMACSHA1(key);
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static string Base32Encode(byte[] data)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var result = new StringBuilder();
        int buffer = 0, bitsLeft = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                result.Append(alphabet[(buffer >> (bitsLeft - 5)) & 0x1F]);
                bitsLeft -= 5;
            }
        }
        if (bitsLeft > 0) result.Append(alphabet[(buffer << (5 - bitsLeft)) & 0x1F]);
        return result.ToString();
    }

    private static byte[] Base32Decode(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        input = input.TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>();
        int buffer = 0, bitsLeft = 0;
        foreach (var ch in input)
        {
            var idx = alphabet.IndexOf(ch);
            if (idx < 0) continue;
            buffer = (buffer << 5) | idx;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output.Add((byte)(buffer >> (bitsLeft - 8)));
                bitsLeft -= 8;
            }
        }
        return output.ToArray();
    }
}