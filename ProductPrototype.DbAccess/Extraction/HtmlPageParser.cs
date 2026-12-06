using HtmlAgilityPack;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ProductPrototype.DbAccess.Extraction;

/// <summary>HTML text in, ParentInfo out. No database and no shared state, so it is safe to run in parallel.</summary>
public sealed class HtmlPageParser(ExtractionConfig config)
{
    public HtmlDoc Load(string html, string source) => new(html, source, config);
    /// <summary>
    /// Parse the page's HTML and return the parent product info.
    /// </summary>
    /// <param name="doc"></param>
    /// <returns></returns>
    /// <exception cref="InvalidDataException"></exception>
    public ParentInfo ParseParent(HtmlDoc doc)
    {
        // 1. Read everything first.
        var name = doc.Text("ProductTitle")
            ?? throw new InvalidDataException($"Product title not found ({config.GetXPath("ProductTitle")}).");
        if (name.Length == 0) throw new InvalidDataException("Product title is empty.");

        var shortDescription = doc.Text("ShortDescription");
        var imagePath = doc.Node("ProductImage")?.GetAttributeValue("src", null);   // read before the swatches are replaced

        // 2. Then put placeholders into this call's own copy of the page, so FullDescription can be rendered by the store.
        SetHtml(doc.Node("ProductTitle"), "{product-header-title}");
        SetHtml(doc.Node("ShortDescription"), "{short-description}");
        ReplaceColorSwatches(doc);

        var fullDescription = doc.Html("FullDescription")
            ?? throw new InvalidDataException($"Product block not found ({config.GetXPath("FullDescription")}).");

        return new ParentInfo(doc.Source, name, name.Replace(' ', '_'), shortDescription, fullDescription, string.IsNullOrWhiteSpace(imagePath) ? null : imagePath.Trim());
    }
    /// <summary>
    /// Parse the page's HTML and return the variant info.
    /// </summary>
    /// <param name="doc"></param>
    /// <returns></returns>
    /// <exception cref="InvalidDataException"></exception>
    /// <summary>
    /// Walks the pricing tables once, in page order. A header table starts a group, a row with MinVariantColumns cells or more
    /// is a variant, a row with MaxAssociatedColumns cells or fewer is an associated product of the variant before it.
    /// </summary>
    public List<VariantInfo> ParseVariants(HtmlDoc doc, string parentName)
    {
        var tables = doc.Nodes("VariantTables")
            ?? throw new InvalidDataException($"Pricing tables not found ({config.GetXPath("VariantTables")}).");

        var headerXPath = config.GetXPath("GroupHeaderTable");
        var groupTextXPath = config.GetXPath("GroupHeaderText");
        var rowXPath = config.GetXPath("VariantRow");
        var cellsXPath = config.GetXPath("TableColumnCounter");
        var minVariantColumns = config.GetNumber("MinVariantColumns");
        var maxAssociatedColumns = config.GetNumber("MaxAssociatedColumns");
        var associatedPrice = new Regex(config.GetString("AssociatedPricePattern"));

        var variants = new List<VariantInfo>();
        string? group = null;         // text of the current group header
        int? lastVariantIndex = null; // the variant an associated table belongs to

        foreach (var table in tables)
        {
            if (table.SelectSingleNode(headerXPath) != null)
            {
                var header = Clean(table.SelectSingleNode(groupTextXPath)?.InnerText);
                group = header.Length > 0 ? header : null;
                continue;
            }
            if (table.SelectSingleNode(rowXPath) == null) continue;   // quick-ship terms, bulk inquiry and similar tables

            var columns = table.SelectNodes(cellsXPath)?.Count ?? 0;
            if (columns >= minVariantColumns)
            {
                var variant = ParseVariant(table, doc.Source, variants.Count, group, parentName);
                variants.Add(variant);
                lastVariantIndex = variant.Index;
            }
            else if (columns <= maxAssociatedColumns)
            {
                if (lastVariantIndex == null)
                    throw new InvalidDataException($"An associated product comes before any variant (row {variants.Count}).");
                variants.Add(ParseAssociated(table, doc.Source, variants.Count, lastVariantIndex.Value, associatedPrice));
            }
        }

        return variants;
    }

    private VariantInfo ParseVariant(HtmlNode table, string source, int index, string? group, string parentName)
    {
        var sku = ReadSku(table, index);

        // One price cell: the price. Two: the first is the old price and the last is the price.
        var prices = table.SelectNodes(config.GetXPath("VariantPrice"))?.Select(n => ToNumber(n.InnerText)).Where(p => p > 0).ToList()
                     ?? new List<decimal>();

        return new VariantInfo(source, index, group, null,
            Name: $"{parentName.Replace(' ', '_')}-{sku}",          // made unique by appending the SKU
            Sku: sku,
            Weight: ToNumber(table.SelectSingleNode(config.GetXPath("VariantWeight"))?.InnerText),
            Price: prices.Count > 0 ? prices[^1] : 0,
            OldPrice: prices.Count > 1 ? prices[0] : 0,
            IsAssociated: false,
            Specification: ReadSpecification(table),
            Attributes: ReadAttributes(table));
    }

    // The attributes of a variant row: colour dropdowns (the selected placeholder, e.g. "Choose Seat Color", names the attribute
    // and the other options are its values) and text cells such as "Black Frame" (one value: the text itself).
    private List<AttributeInfo> ReadAttributes(HtmlNode table)
    {
        var attributes = new List<AttributeInfo>();
        var colorWord = config.GetString("AttributeColorWord");
        var defaultName = config.GetString("TextAttributeName");   // "Color"

        foreach (var select in table.SelectNodes(config.GetXPath("TableAttributes"))?.ToList() ?? new List<HtmlNode>())
        {
            var label = select.SelectSingleNode(config.GetXPath("AttributePlaceholder"))?.GetAttributeValue("value", "").Trim() ?? "";
            // A generic placeholder ("Choose One") carries no name: the attribute is the default one, "Color".
            var isDefault = Regex.IsMatch(label, config.GetString("AttributeDefaultLabelPattern"));
            if (!isDefault && !label.Contains(colorWord, StringComparison.OrdinalIgnoreCase)) continue;   // only colour dropdowns, as before

            var name = isDefault ? defaultName : label.Replace("Choose", "", StringComparison.OrdinalIgnoreCase).Trim();
            var options = select.SelectNodes(config.GetXPath("AttributeOptions"))?
                              .Where(o => o.GetAttributeValue("value", "").Trim().Length > 0)
                              .Select(o => Clean(o.InnerText))
                              .Where(text => text.Length > 0)
                              .Distinct(StringComparer.OrdinalIgnoreCase)
                              .ToList() ?? new List<string>();

            if (name.Length > 0 && options.Count > 0) attributes.Add(new AttributeInfo(name, options));
        }

        foreach (var cell in table.SelectNodes(config.GetXPath("TextAttributeCells"))?.ToList() ?? new List<HtmlNode>())
        {
            var text = Clean(cell.InnerText);
            if (text.Length == 0 || Regex.IsMatch(text, config.GetString("QuantityRangePattern"))) continue;   // the quantity tier

            var name = Regex.IsMatch(text, config.GetString("FrameTextPattern")) ? config.GetString("FrameAttributeName") : config.GetString("TextAttributeName");
            attributes.Add(new AttributeInfo(name, new[] { text }));
        }

        // The same name twice in one row: keep one attribute with all its values.
        // The default attribute ("Color") goes first; OrderBy is stable, so the others keep their page order.
        return attributes.GroupBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AttributeInfo(g.First().Name, g.SelectMany(a => a.Options).Distinct(StringComparer.OrdinalIgnoreCase).ToList()))
            .OrderBy(a => a.Name.Equals(defaultName, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ToList();
    }

    // The second column: the cell right after the SKU cell. Empty means the row has no option.
    private string? ReadSpecification(HtmlNode table)
    {
        var text = Clean(table.SelectSingleNode(config.GetXPath("TableSpecification"))?.InnerText);
        return text.Length > 0 ? text : null;
    }


    private VariantInfo ParseAssociated(HtmlNode table, string source, int index, int variantIndex, Regex pricePattern)
    {
        var sku = ReadSku(table, index);
        var name = Clean(table.SelectSingleNode(config.GetXPath("AssociatedName"))?.InnerText);   // shared by many pages, so no parent name in it
        var detail = Clean(table.SelectSingleNode(config.GetXPath("AssociatedDetail"))?.InnerText);
        var price = pricePattern.Match(detail) is { Success: true } m ? ToNumber(m.Groups[1].Value) : 0;

        return new VariantInfo(source, index, null, variantIndex,
            Name: name.Length > 0 ? name : sku, Sku: sku, Weight: 0, Price: price, OldPrice: 0, IsAssociated: true);
    }

    private string ReadSku(HtmlNode table, int index)
    {
        var sku = Clean(table.SelectSingleNode(config.GetXPath("VariantSku"))?.InnerText);
        return sku.Length > 0 ? sku : throw new InvalidDataException($"The pricing table {index} has no SKU ({config.GetXPath("VariantSku")}).");
    }

    private static string Clean(string? text) => Regex.Replace(HtmlEntity.DeEntitize(text ?? ""), @"\s+", " ").Trim();

    // "$1,234.50" -> 1234.50, "(49 lbs)" -> 49, nothing -> 0
    private static decimal ToNumber(string? text) =>
        decimal.TryParse(Regex.Replace(HtmlEntity.DeEntitize(text ?? ""), @"[^0-9.]", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) ? n : 0;

    /// <summary>The variant groups, one per group header, in page order. The variants will be added to each group next.</summary>
    public List<GroupInfo> ParseGroups(HtmlDoc doc) =>
        doc.Texts("GroupHeaders").Select(header => new GroupInfo(header)).ToList();

    private static void SetHtml(HtmlNode? node, string html)
    {
        if (node != null) node.InnerHtml = html;
    }

    // The first colour chart image becomes the colour picker container and the others are removed (as the old extractor did).
    private static void ReplaceColorSwatches(HtmlDoc doc)
    {
        var swatches = doc.Nodes("ColorSwatchImages");
        if (swatches == null || swatches.Count == 0) return;

        var container = HtmlNode.CreateNode("<div class=\"colorContainer\"><div id=\"spheresContainer\"></div></div>");
        swatches[0].ParentNode.ReplaceChild(container, swatches[0]);
        foreach (var img in swatches.Skip(1)) img.ParentNode.RemoveChild(img);
    }
}
