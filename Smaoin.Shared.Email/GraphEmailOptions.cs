using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.Email;

/// <summary>
/// Bound to the "GraphEmail" configuration section.
/// In Azure Key Vault the secrets use '--' as the hierarchy separator:
///   GraphEmail--TenantId, GraphEmail--ClientId, GraphEmail--ClientSecret,
///   GraphEmail--SenderPrincipal
/// </summary>
public sealed class GraphEmailOptions
{
    public const string SectionName = "GraphEmail";

    [Required] public string TenantId        { get; set; } = string.Empty;
    [Required] public string ClientId        { get; set; } = string.Empty;
    [Required] public string ClientSecret    { get; set; } = string.Empty;

    /// <summary>
    /// UPN or object ID of the mailbox that sends mail
    /// (requires Mail.Send application permission with admin consent).
    /// </summary>
    [Required] public string SenderPrincipal { get; set; } = string.Empty;
}
