namespace Smaoin.Shared.Email;

/// <summary>
/// Masks an email address for log output so recipient PII never reaches the logs (estate rule: never
/// log PII). e.g. <c>jo@acme.co.uk</c> → <c>j***@acme.co.uk</c>.
/// </summary>
public static class EmailAddressMask
{
    public static string Mask(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return "(none)";
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : $"{email[0]}***{email[at..]}";
    }
}
