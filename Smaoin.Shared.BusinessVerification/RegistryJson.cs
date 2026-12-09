using System.Text.Json;

namespace Smaoin.Shared.BusinessVerification;

/// <summary>Small JSON reading helpers shared by the registry HTTP clients.</summary>
internal static class RegistryJson
{
    public static string? GetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Joins the named string fields of an address object into a single comma-separated line, skipping blanks.</summary>
    public static string? JoinAddress(JsonElement address, params string[] fields)
    {
        var parts = fields
            .Select(field => GetString(address, field))
            .Where(part => !string.IsNullOrWhiteSpace(part));

        var joined = string.Join(", ", parts);
        return joined.Length == 0 ? null : joined;
    }
}
