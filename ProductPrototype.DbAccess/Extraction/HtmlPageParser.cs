using HtmlAgilityPack;
using System.Text.RegularExpressions;

namespace ProductPrototype.DbAccess.Extraction;

/// <summary>HTML text in, ParsedPage out. No database and no shared state, so it is safe to run in parallel.</summary>
public sealed class HtmlPageParser(ExtractionConfig config)
{
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    public ParsedPage Parse(string html, string source)
    {
        if (html.Contains("class=\"start-tag\"", StringComparison.Ordinal))
            throw new InvalidDataException("File looks like a browser 'view-source' save. Save the page as 'Webpage, HTML only'.");

        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        var xpath = config.GetXPath("ProductTitle");
        var title = doc.DocumentNode.SelectSingleNode(xpath)
            ?? throw new InvalidDataException($"Product title not found ({xpath}).");

        var name = Spaces.Replace(HtmlEntity.DeEntitize(title.InnerText), " ").Trim();
        if (name.Length == 0) throw new InvalidDataException("Product title is empty.");

        return new ParsedPage(source, name, Sku: name.Replace(' ', '_'));
    }
}
