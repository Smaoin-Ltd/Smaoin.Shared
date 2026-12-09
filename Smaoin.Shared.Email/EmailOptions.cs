using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    [Required] public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    [Required] public string Username { get; set; } = string.Empty;
    [Required] public string Password { get; set; } = string.Empty;
    [Required] public string FromAddress { get; set; } = string.Empty;

    /// <summary>Alias for <see cref="FromAddress"/> — accepted for backward compatibility with Mail:From config keys.</summary>
    public string? From { get => FromAddress; set { if (!string.IsNullOrEmpty(value)) FromAddress = value; } }

    [Required] public string FromName { get; set; } = string.Empty;

    /// <summary>
    /// When <see langword="true"/>, the SMTP client accepts <b>any</b> server TLS certificate without
    /// validation. <b>Warning:</b> this DISABLES TLS certificate validation and exposes the connection
    /// to man-in-the-middle attacks. Only enable it for a known-broken shared-hosting relay whose
    /// certificate is issued to the provider domain rather than the configured mail hostname. Leave it
    /// <see langword="false"/> (the default) everywhere else so certificates are validated normally.
    /// </summary>
    public bool AcceptAllServerCertificates { get; set; }
}
