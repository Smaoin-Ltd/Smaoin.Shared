using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.Passkeys;

/// <summary>
/// Configuration section <c>Passkeys</c>. A passkey belongs to a domain: one made for <see cref="ServerDomain"/> works
/// on that domain and its sub-domains and nowhere else, which is what stops a look-alike site asking for it.
/// </summary>
public sealed class PasskeysOptions
{
    public const string SectionName = "Passkeys";

    /// <summary>
    /// The domain passkeys are made for, with no scheme or port: <c>example.co.uk</c>. Use the registrable
    /// domain, so one passkey covers the site's own sub-domains (<c>tst.</c> hosts included, if that is wanted). Changing it
    /// strands every passkey already made, so choose once.
    /// </summary>
    [Required] public string ServerDomain { get; set; } = "";

    /// <summary>
    /// The web origins allowed to ask for a passkey, each <c>https://host</c> (plain <c>http://localhost</c> is the one
    /// exception, for development). Empty means <c>https://</c> plus <see cref="ServerDomain"/>.
    /// </summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>How long the phone waits for the person before giving up.</summary>
    [Range(1, 30)] public int TimeoutMinutes { get; set; } = 5;
}
