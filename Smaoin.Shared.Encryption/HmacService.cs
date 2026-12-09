using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.Encryption;

public sealed class HmacService : IHmacService
{
    private readonly byte[]? _key;

    public HmacService(IOptions<HmacOptions> options)
    {
        var raw = options.Value.Key;
        _key = string.IsNullOrEmpty(raw) ? null : Encoding.UTF8.GetBytes(raw);
    }

    /// <summary>
    /// Returns a lowercase hex HMAC-SHA256 of <paramref name="value"/>,
    /// or an empty string if no key is configured.
    /// </summary>
    public string Hash(string value)
    {
        if (_key is null)
            return string.Empty;

        return Convert.ToHexString(
            HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(value)))
            .ToLowerInvariant();
    }
}
