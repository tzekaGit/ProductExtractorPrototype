using HtmlAgilityPack;
using System.Text.RegularExpressions;

namespace ProductPrototype.DbAccess.Extraction;

public sealed class HtmlDoc
{
    private readonly HtmlNode _root;
    private readonly ExtractionConfig _config;

    public HtmlDoc(string html, string source, ExtractionConfig config)
    {
        // the 'view-source' check moves here; then load the document
        var doc = new HtmlDocument();
        doc.LoadHtml(html);
        (_root, _config, Source) = (doc.DocumentNode, config, source);
    }

    public string Source { get; }

    public HtmlNode? Node(string xpathName, HtmlNode? within = null) =>
        (within ?? _root).SelectSingleNode(_config.GetXPath(xpathName));

    public HtmlNodeCollection? Nodes(string xpathName, HtmlNode? within = null) =>
        (within ?? _root).SelectNodes(_config.GetXPath(xpathName));

    public string? Text(string xpathName, HtmlNode? within = null) =>
        Node(xpathName, within) is { } n ? Regex.Replace(HtmlEntity.DeEntitize(n.InnerText), @"\s+", " ").Trim() : null;
}