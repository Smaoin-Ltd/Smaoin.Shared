namespace Smaoin.Shared.Encryption;

/// <summary>
/// Produces a deterministic HMAC-SHA256 hex string for a given input.
/// Use for searchable encrypted fields — store the hash for lookups,
/// store the AES-encrypted value for retrieval.
/// </summary>
public interface IHmacService
{
    /// <summary>Returns a lowercase hex HMAC-SHA256 of <paramref name="value"/>.</summary>
    string Hash(string value);
}
