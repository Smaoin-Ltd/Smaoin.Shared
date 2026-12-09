using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Smaoin.Shared.Encryption;

/// <summary>
/// SEC-11: authenticated encryption. NEW data is AES-256-GCM (AEAD — confidentiality +
/// tamper detection) with a per-message random salt + nonce and a PBKDF2-derived key.
/// Ciphertext is versioned with a 4-byte magic so the DECRYPT path stays backward-compatible
/// with the two legacy AES-CBC formats (unauthenticated): random-IV (key = SHA256(Key)) and
/// fixed-IV (raw Base64 Key + Base64 IV). Fixed-IV is deprecated for new writes.
/// </summary>
public sealed class AesEncryptionService : IEncryptionService
{
    private static readonly byte[] Magic = "SGE1"u8.ToArray();
    private const int SaltLen = 16, NonceLen = 12, TagLen = 16, Pbkdf2Iterations = 100_000;

    private readonly string _keyString;
    private readonly byte[] _legacyCbcKey;    // used ONLY to decrypt pre-existing CBC ciphertext
    private readonly byte[]? _legacyFixedIv;

    public AesEncryptionService(IOptions<EncryptionOptions> options)
    {
        var opts = options.Value;
        _keyString = opts.Key;

        if (string.IsNullOrEmpty(opts.IV))
        {
            _legacyFixedIv = null;
            _legacyCbcKey = SHA256.HashData(Encoding.UTF8.GetBytes(opts.Key)); // legacy random-IV mode
        }
        else
        {
            _legacyFixedIv = Convert.FromBase64String(opts.IV);
            _legacyCbcKey = Convert.FromBase64String(opts.Key);               // legacy fixed-IV mode
        }
    }

    public string Encrypt(string plainText)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltLen);
        var nonce = RandomNumberGenerator.GetBytes(NonceLen);
        var key = DeriveGcmKey(_keyString, salt);

        var plain = Encoding.UTF8.GetBytes(plainText);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagLen];
        using (var gcm = new AesGcm(key, TagLen))
            gcm.Encrypt(nonce, plain, cipher, tag);

        // magic | salt | nonce | tag | ciphertext
        var buf = new byte[Magic.Length + SaltLen + NonceLen + TagLen + cipher.Length];
        var o = 0;
        Magic.CopyTo(buf, o); o += Magic.Length;
        salt.CopyTo(buf, o); o += SaltLen;
        nonce.CopyTo(buf, o); o += NonceLen;
        tag.CopyTo(buf, o); o += TagLen;
        cipher.CopyTo(buf, o);
        return Convert.ToBase64String(buf);
    }

    public string Decrypt(string cipherText)
    {
        var data = Convert.FromBase64String(cipherText);
        return data.Length >= Magic.Length && data.AsSpan(0, Magic.Length).SequenceEqual(Magic)
            ? DecryptGcm(data)
            : DecryptLegacyCbc(data);
    }

    private string DecryptGcm(byte[] data)
    {
        var o = Magic.Length;
        var salt = data.AsSpan(o, SaltLen).ToArray(); o += SaltLen;
        var nonce = data.AsSpan(o, NonceLen); o += NonceLen;
        var tag = data.AsSpan(o, TagLen); o += TagLen;
        var cipher = data.AsSpan(o);

        var key = DeriveGcmKey(_keyString, salt);
        var plain = new byte[cipher.Length];
        using (var gcm = new AesGcm(key, TagLen))
            gcm.Decrypt(nonce, cipher, tag, plain); // throws CryptographicException if tampered
        return Encoding.UTF8.GetString(plain);
    }

    private string DecryptLegacyCbc(byte[] data)
    {
        using var aes = Aes.Create();
        aes.Key = _legacyCbcKey;

        if (_legacyFixedIv is not null)
        {
            aes.IV = _legacyFixedIv;
            using var dec = aes.CreateDecryptor();
            return Encoding.UTF8.GetString(dec.TransformFinalBlock(data, 0, data.Length));
        }

        aes.IV = data[..16];
        using var decryptor = aes.CreateDecryptor();
        return Encoding.UTF8.GetString(decryptor.TransformFinalBlock(data, 16, data.Length - 16));
    }

    private static byte[] DeriveGcmKey(string keyString, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(keyString), salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, 32);
}
