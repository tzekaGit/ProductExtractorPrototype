namespace ProductPrototype.DbAccess.Extraction;

/// <summary>One XPath of extraction.json looked up on a page: how many nodes it matched.</summary>
public sealed record PageCheckItem(string Name, string XPath, int Matches, bool Required)
{
    public bool Found => Matches > 0;
}

/// <summary>The result of checking one page against the tags and class names the extractor looks for.</summary>
public sealed record PageCheckReport(string Source, IReadOnlyList<PageCheckItem> Items)
{
    public IReadOnlyList<PageCheckItem> Missing => Items.Where(i => i.Required && !i.Found).ToList();
    public IReadOnlyList<PageCheckItem> Warnings => Items.Where(i => !i.Required && !i.Found).ToList();
    public bool IsValid => Missing.Count == 0;

    /// <summary>One line per problem, with the XPath that found nothing, so the page or extraction.json can be fixed.</summary>
    public string Describe()
    {
        if (IsValid && Warnings.Count == 0) return $"{Source}: every expected tag was found.";
        var lines = Missing.Select(i => $"missing {i.Name}: {i.XPath}").Concat(Warnings.Select(i => $"not found (optional) {i.Name}: {i.XPath}"));
        return $"{Source} does not match extraction.json: " + string.Join("; ", lines);
    }
}

/// <summary>
/// Checks that a page uses the tags and class names the XPaths of extraction.json expect, before any data is parsed.
/// It only counts matches, so it works on the untouched page (the parser edits its copy of the page).
/// </summary>
public sealed class PageStructureCheck(ExtractionConfig config)
{
    private const string VariantRowScope = "VariantTables";

    public PageCheckReport Check(HtmlDoc doc)
    {
        var items = new List<PageCheckItem>();

        items.AddRange(config.RequiredXPaths.Select(name => Count(doc, name, required: true)));
        items.AddRange(config.OptionalXPaths.Select(name => Count(doc, name, required: false)));

        // The variant table's own cells (SKU, ...) are searched inside the tables, not in the whole page.
        if (config.VariantRowRequiredXPaths.Count > 0)
        {
            var tables = doc.Nodes(VariantRowScope);
            foreach (var name in config.VariantRowRequiredXPaths)
            {
                var matches = tables?.Sum(t => doc.Nodes(name, t)?.Count ?? 0) ?? 0;
                items.Add(new PageCheckItem($"{VariantRowScope} > {name}", config.GetXPath(name), matches, Required: true));
            }
        }

        return new PageCheckReport(doc.Source, items);
    }

    private PageCheckItem Count(HtmlDoc doc, string name, bool required) =>
        new(name, config.GetXPath(name), doc.Nodes(name)?.Count ?? 0, required);
}
