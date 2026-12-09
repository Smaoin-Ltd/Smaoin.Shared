using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.Encryption;

public sealed class EncryptionOptions
{
    public const string SectionName = "Encryption";

    [Required, MinLength(16)] public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Optional Base64-encoded 16-byte IV for fixed-IV mode (legacy).
    /// When set the raw Base64-decoded Key is used directly as the AES key and this IV
    /// is used for every operation — matches an earlier fixed-IV scheme.
    /// When absent (default) the Key is SHA256-derived and a random IV is generated
    /// per-encrypt and prepended to the ciphertext.
    /// </summary>
    public string? IV { get; set; }
}
