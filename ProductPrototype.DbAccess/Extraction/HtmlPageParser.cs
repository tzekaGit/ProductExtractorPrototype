using HtmlAgilityPack;
using ProductPrototype.DbAccess.Data.Models;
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

        // 2. Then put placeholders into this call's own copy of the page, so FullDescription can be rendered by the store.
        SetHtml(doc.Node("ProductTitle"), "{product-header-title}");
        SetHtml(doc.Node("ShortDescription"), "{short-description}");
        ReplaceColorSwatches(doc);

        var fullDescription = doc.Html("FullDescription")
            ?? throw new InvalidDataException($"Product block not found ({config.GetXPath("FullDescription")}).");

        return new ParentInfo(doc.Source, name, name.Replace(' ', '_'), shortDescription, fullDescription);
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
            Specification: ReadSpecification(table));
    }

    // The second column: the cell right after the SKU cell. Empty means the row has no option.
    private string? ReadSpecification(HtmlNode table)
    {
        var text = Clean(table.SelectSingleNode(config.GetXPath("TableSpecification"))?.InnerText);
        return text.Length > 0 ? text : null;
    }


    // The third/fourth column: the cell right after the specifications cell. Empty means the row has no option.
    /// <summary>
    /// ReadAttributes(HtmlNode table)
    /// </summary>
    /// <param name="table"></param>
    /// <returns></returns>
    public List<ProductAttribute>? ReadAttributes(HtmlDoc doc)
    {
        var selects = doc.Nodes("TableAttributes")
                         ?? throw new InvalidDataException($"Attribute not found ({config.GetXPath("TableAttributes")}).");

        ProductAttribute productAttribute = default;
        List<ProductAttribute> productAttributes = default;
        List<ProductProductAttributeMapping> productProductAttributeMappings = default;

        //select product attributes nodes from the table


        if (selects != null)
        {
            //create new product attribute mappings for each select node
            productProductAttributeMappings = new List<ProductProductAttributeMapping>();
            for (var i = 0; i < selects.Count; i++)
            {
                var select = selects[i];
                productAttribute = new ProductAttribute();

                // Skip the first option if it is a placeholder (e.g., "Choose an option")
                var firstOption = select.SelectSingleNode("option[@selected]");
                if (firstOption == null) continue;

                string firstOptionValue = firstOption.GetAttributeValue("value", "").Trim();

                // Extract attribute name from the first option
                productAttribute.Name = firstOptionValue.IndexOf("Color", StringComparison.OrdinalIgnoreCase) >= 0 ? firstOptionValue.Replace("Choose", "", StringComparison.OrdinalIgnoreCase).Trim() : "Color";

                var productProductAttributeMapping = new ProductProductAttributeMapping { AttributeControlTypeId = 1, DisplayOrder = i };

                productProductAttributeMapping.ProductAttributeValues = ProcessAttributeOptions(productAttribute.Name, select);
                //Create attribute  mapping for each attribute
                productAttribute.ProductProductAttributeMappings.Add(productProductAttributeMapping);

                //Add attribute to the list of product attributes
                productAttributes.Add(productAttribute);
            }
        }

        if (selects == null || selects.Count == 1)
        {
            // CreateAttributeFromText(row, product);
        }

        return productAttributes;
    }

    private List<ProductAttributeValue> ProcessAttributeOptions(string attributeName, HtmlNode select)
    {
        List<ProductAttributeValue> productAttributeValues = new();
        // Extract valid <option> nodes (excluding disabled and the first "Choose" option)
        var optionNodes = select.SelectNodes("option[not(@selected) and not(@disabled)]");
        int displayOrder = 0;

        if (optionNodes != null && optionNodes.Count > 0)
        {
            for (var i = 0; i < optionNodes.Count; i++)
            {
                var opt = optionNodes[i];
                // Extract value attribute
                string valueAttr = opt.GetAttributeValue("value", "").Trim();
                string displayText = HtmlEntity.DeEntitize(opt.InnerText.Trim());
                productAttributeValues.Add(new ProductAttributeValue { Name = displayText, DisplayOrder = i });
            }
        }
        return productAttributeValues;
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
