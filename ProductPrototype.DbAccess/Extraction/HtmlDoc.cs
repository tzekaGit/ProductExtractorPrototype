
using HtmlAgilityPack;
using System.Text.RegularExpressions;

namespace ProductPrototype.DbAccess.Extraction;

/// <summary>The page's HTML plus lookups by XPath name from extraction.json.</summary>
public sealed class HtmlDoc
{
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    private readonly HtmlNode _root;
    private readonly ExtractionConfig _config;

    public HtmlDoc(string html, string source, ExtractionConfig config)
    {
        if (html.Contains("class=\"start-tag\"", StringComparison.Ordinal))
            throw new InvalidDataException("File looks like a browser 'view-source' save. Save the page as 'Webpage, HTML only'.");

        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        (_root, _config, Source) = (doc.DocumentNode, config, source);
    }

    public string Source { get; }

    public HtmlNode? Node(string xpathName, HtmlNode? within = null) =>
        (within ?? _root).SelectSingleNode(_config.GetXPath(xpathName));

    public HtmlNodeCollection? Nodes(string xpathName, HtmlNode? within = null) =>
        (within ?? _root).SelectNodes(_config.GetXPath(xpathName));

    /// <summary>Visible text: entities decoded, whitespace collapsed.</summary>
    public string? Text(string xpathName, HtmlNode? within = null) =>
        Node(xpathName, within) is { } n ? Spaces.Replace(HtmlEntity.DeEntitize(n.InnerText), " ").Trim() : null;

    /// <summary>Text of every match: whitespace collapsed, empty ones skipped, duplicates removed, page order kept.</summary>
    public List<string> Texts(string xpathName, HtmlNode? within = null)
    {
        var nodes = (within ?? _root).SelectNodes(_config.GetXPath(xpathName));
        if (nodes == null) return [];
        return nodes.Select(n => Spaces.Replace(HtmlEntity.DeEntitize(n.InnerText), " ").Trim())
                    .Where(t => t.Length > 0).Distinct().ToList();
    }

    /// <summary>Inner HTML with whitespace collapsed.</summary>
    public string? Html(string xpathName, HtmlNode? within = null) =>
        Node(xpathName, within) is { } n ? Spaces.Replace(n.InnerHtml.ReplaceLineEndings(), " ").Trim() : null;
}
