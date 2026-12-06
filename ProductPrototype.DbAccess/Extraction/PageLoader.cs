namespace ProductPrototype.DbAccess.Extraction;

/// <summary>
/// Downloads a product page from a public URL. Only hosts listed in AllowedPageHosts are fetched, redirects are not
/// followed (a redirect could leave the allowed host) and the answer must be an HTML page.
/// </summary>
public sealed class PageLoader(ExtractionConfig config, HttpClient http)
{
    public static bool IsUrl(string page) =>
        Uri.TryCreate(page, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    /// <summary>The page's HTML and a short source name (the last part of the path) for the import result.</summary>
    public async Task<(string Html, string Source)> LoadUrlAsync(string url, CancellationToken ct)
    {
        if (!IsUrl(url)) throw new ArgumentException($"'{url}' is not an http(s) URL.", nameof(url));
        var uri = new Uri(url);

        if (!config.AllowedPageHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Host '{uri.Host}' is not in AllowedPageHosts of extraction.json.");

        using var response = await http.GetAsync(uri, ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidDataException($"{url} answered {(int)response.StatusCode} {response.ReasonPhrase}" +
                (((int)response.StatusCode is >= 300 and < 400) ? " (redirects are not followed; use the final URL)." : "."));

        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (mediaType is not ("text/html" or "application/xhtml+xml"))
            throw new InvalidDataException($"{url} is {mediaType ?? "of unknown type"}, not an HTML page.");

        var source = Path.GetFileName(uri.AbsolutePath.TrimEnd('/'));
        return (await response.Content.ReadAsStringAsync(ct), source.Length > 0 ? source : uri.Host);
    }
}
