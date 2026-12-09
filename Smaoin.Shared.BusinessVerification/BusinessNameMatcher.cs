using System.Text;

namespace Smaoin.Shared.BusinessVerification;

/// <summary>
/// Normalises and compares business names so a supplied trading name can be matched against a
/// registry's registered name despite case, punctuation, and legal-form suffix differences
/// (e.g. "Acme Vans Ltd" matches "ACME VANS LIMITED"). Deliberately strict — after normalisation
/// the names must be equal — so a "Verified" badge stays trustworthy; near-misses are reported as a
/// mismatch, leaving the caller to surface the registered name for reconciliation.
/// </summary>
internal static class BusinessNameMatcher
{
    private static readonly HashSet<string> LegalFormSuffixes = new(StringComparer.Ordinal)
    {
        "LIMITED", "LTD", "LLP", "PLC", "LP", "CIC", "CO", "COMPANY"
    };

    public static bool IsMatch(string? left, string? right)
    {
        var normalisedLeft = Normalise(left);
        return normalisedLeft.Length > 0 && normalisedLeft == Normalise(right);
    }

    public static string Normalise(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        var builder = new StringBuilder(value.Length);
        foreach (var ch in value.ToUpperInvariant())
        {
            if (ch == '&') builder.Append(" AND ");
            else if (ch is '\'' or '’') { } // elide apostrophes so "Bob's" == "Bobs"
            else builder.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }

        var tokens = builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var length = tokens.Length;
        while (length > 1 && LegalFormSuffixes.Contains(tokens[length - 1])) length--;

        return string.Join(' ', tokens[..length]);
    }
}
