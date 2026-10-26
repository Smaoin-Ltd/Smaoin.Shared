namespace Smaoin.Shared.SafeBrowsing;

public interface ISafeBrowsingService
{
    /// <summary>
    /// Returns true if the URL is safe (not flagged as malware, phishing, or unwanted software).
    /// </summary>
    Task<bool> IsUrlSafeAsync(string url, CancellationToken cancellationToken = default);
}
