# Smaoin.Shared.SafeBrowsing

Google Safe Browsing v4 `threatMatches:find` for one URL: `ISafeBrowsingService.IsUrlSafeAsync(url, ct)`.

```csharp
builder.Services.AddSmaoinSafeBrowsing();   // binds "GoogleSafeBrowsing"
```

| Key | Default | |
|---|---|---|
| `ApiKey` | *(required)* | Sent in the `X-Goog-Api-Key` header, never in the URL |
| `BaseUrl` | `https://safebrowsing.googleapis.com/v4/` | |
| `TimeoutSeconds` | `5` (1-30) | The whole lookup. It was HttpClient's default 100 s, so a hung Google call held a user's save that long |

A lookup that fails - an error status, a body that is not JSON, a timeout - throws, and the caller decides what
failing open or closed means for it (ERR-004 lists Safe Browsing on timeout as fail-open). A timeout is an ordinary
failure, not the caller's cancellation, so `catch (Exception ex) when (!ex.IsCancellationOf(ct))` catches it. The
standard resilience handler is on with retries off: the lookup is a POST (PERF-003).

## Caution for owners: Google's terms

- **The Safe Browsing API is for non-commercial use only.** Google's v4 documentation says so, and points anyone
  detecting malicious URLs "for commercial purposes" - for sale or revenue-generating purposes - to the paid
  [Web Risk API](https://cloud.google.com/web-risk). A paid product that checks its users' links for commercial
  purposes is likely commercial use. Whether a site may use this package is the owner's call;
  check the terms before relying on it, and consider Web Risk where the use is commercial.
- **v4 is marked deprecated** in Google's documentation, with a migration guide to v5
  (`developers.google.com/safe-browsing/reference/Migration.From.V4`). No shutdown date was given when this was
  checked (2026-10-17).

The package's API is unchanged by either point. Moving to Web Risk (its `uris:search` lookup is a GET with the same
yes/no answer) would be a new client behind the same `ISafeBrowsingService`.
