using System.ComponentModel.DataAnnotations;

namespace Smaoin.Shared.SafeBrowsing;

public sealed class SafeBrowsingOptions
{
    public const string SectionName = "GoogleSafeBrowsing";

    [Required] public string ApiKey  { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://safebrowsing.googleapis.com/v4/";

    /// <summary>
    /// How long one lookup may take, start to finish, before it throws (default 5). Callers fail open on a lookup that
    /// throws, so this is how long a hung Google call can hold a user's save; it was HttpClient's default 100 s.
    /// </summary>
    [Range(1, 30)] public int TimeoutSeconds { get; set; } = 5;
}
