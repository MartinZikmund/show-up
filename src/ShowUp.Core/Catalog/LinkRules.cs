namespace ShowUp.Core.Catalog;

/// <summary>What a catalog link may look like: absolute https, no affiliate or tracking parameters.</summary>
public static class LinkRules
{
    /// <returns>The address when it is a clean https URL, otherwise null.</returns>
    public static Uri? AsOpenable(string? url) => Problem(url) is null && Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri : null;

    /// <returns>What is wrong with the address, or null when it is fine.</returns>
    public static string? Problem(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return "must be an absolute https URL";
        }

        return HasTrackingParameter(uri) ? "has an affiliate or tracking parameter; use the plain URL" : null;
    }

    // ref, aff*, utm_* and tag: the usual affiliate and campaign markers.
    private static bool HasTrackingParameter(Uri uri) =>
        uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => Uri.UnescapeDataString(pair.Split('=')[0]))
            .Any(key => key.Equals("ref", StringComparison.OrdinalIgnoreCase)
                || key.Equals("tag", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("aff", StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase));
}
