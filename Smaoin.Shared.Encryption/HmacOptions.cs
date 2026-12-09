namespace Smaoin.Shared.Encryption;

public sealed class HmacOptions
{
    public const string SectionName = "Hmac";

    /// <summary>
    /// Secret key used to sign HMAC hashes. Should be at least 32 characters.
    /// Store in Key Vault / user secrets — never in appsettings.
    /// When empty the HmacService returns an empty string from Hash() — feature degrades gracefully.
    /// </summary>
    public string Key { get; set; } = string.Empty;
}
