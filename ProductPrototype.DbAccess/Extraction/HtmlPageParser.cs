using HtmlAgilityPack;

namespace ProductPrototype.DbAccess.Extraction;

/// <summary>HTML text in, ParentInfo out. No database and no shared state, so it is safe to run in parallel.</summary>
public sealed class HtmlPageParser(ExtractionConfig config)
{
    public HtmlDoc Load(string html, string source) => new(html, source, config);
    public ParentInfo ParseParent(HtmlDoc doc)
    {
        // 1. Read everything first.
        var name = doc.Text("ProductTitle")
            ?? throw new InvalidDataException($"Product title not found ({config.GetXPath("ProductTitle")}).");
        if (name.Length == 0) throw new InvalidDataException("Product title is empty.");

        var shortDescription = doc.Text("ShortDescription");

        // 2. Then put placeholders into this call's own copy of the page, so FullDescription can be rendered by the store.
        SetHtml(doc.Node("ProductTitle"), "{product-header-title}");
        SetHtml(doc.Node("ShortDescription"), "{short-description}");
        ReplaceColorSwatches(doc);

        var fullDescription = doc.Html("FullDescription")
            ?? throw new InvalidDataException($"Product block not found ({config.GetXPath("FullDescription")}).");

        return new ParentInfo(doc.Source, name, name.Replace(' ', '_'), shortDescription, fullDescription);
    }

    public VariantInfo ParseVariant(HtmlDoc doc)
    {
        // 1. Get parent name and variant SKU from the page, then make a variant name that is unique for this variant.
        var name = doc.Text("ProductTitle")
            ?? throw new InvalidDataException($"Product title not found ({config.GetXPath("ProductTitle")}).");

        if (name.Length == 0) throw new InvalidDataException("Product title is empty.");

        // 2. The SKU is the only unique identifier for a variant, so it must be present.
        var skusPath = config.GetString("SKU");
        var skuNode = doc.Node(skusPath);
        var sku = skuNode?.GetAttributeValue("value", null) ?? skuNode?.InnerText;
        var variantName = name.Replace(' ', '_') + "-" + sku;

        // 3. return variant info.
        return new VariantInfo(doc.Source, variantName, sku);
    }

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
