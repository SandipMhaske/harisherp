namespace HarishERP.Domain.Services;

/// <summary>
/// Format and mod-36 checksum check for a 15-character GSTIN. Format alone misses typos,
/// so the check digit is mandatory before a GSTIN is stored on a client, profile or purchase.
/// </summary>
public static class GstinValidator
{
    private const string Alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    public static string Normalize(string? gstin) => (gstin ?? "").Trim().ToUpperInvariant();

    public static bool IsValid(string? gstin)
    {
        var s = Normalize(gstin);
        if (s.Length != 15) return false;
        if (!char.IsAsciiDigit(s[0]) || !char.IsAsciiDigit(s[1])) return false;
        for (var i = 2; i < 7; i++) if (!char.IsAsciiLetterUpper(s[i])) return false;
        for (var i = 7; i < 11; i++) if (!char.IsAsciiDigit(s[i])) return false;
        if (!char.IsAsciiLetterUpper(s[11])) return false;
        if (!char.IsAsciiLetterOrDigit(s[12])) return false;
        if (s[13] != 'Z') return false;
        return CheckDigit(s) == s[14];
    }

    private static char CheckDigit(string s)
    {
        var sum = 0;
        for (var i = 0; i < 14; i++)
        {
            var value = Value(s[i]);
            var product = value * (i % 2 == 0 ? 1 : 2);
            sum += product / 36 + product % 36;
        }
        return Alphabet[(36 - sum % 36) % 36];
    }

    private static int Value(char c) =>
        c is >= '0' and <= '9' ? c - '0' : c - 'A' + 10;
}
