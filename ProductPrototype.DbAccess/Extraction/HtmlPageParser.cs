using HtmlAgilityPack;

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
    public List<VariantInfo> ParseVariants(HtmlDoc doc)
    {
        // 1. Get parent name and variant SKU from the page, then make a variant name that is unique for this variant.
        var name = doc.Text("ProductTitle")
            ?? throw new InvalidDataException($"Product title not found ({config.GetXPath("ProductTitle")}).");
        if (name.Length == 0) throw new InvalidDataException("Product title is empty.");

        // 2. Get variant tables.
        var xpath = config.GetXPath("VariantTables");
        var allTables = doc.Node(xpath)
                         ?? throw new InvalidDataException($"variant tables not found ({xpath}).");
        var skuNode = null as HtmlNode;
        string sku = string.Empty;
        string variantName = string.Empty;
        List<VariantInfo> variantInfos = new List<VariantInfo>();
        VariantInfo? variantInfo = default;

        //loop through all child nodes of the parent node to find the table with id starting with "pricingTable_"
        for (var i = 0; i < allTables.ChildNodes.Count; i++)
        {
            var table = allTables.ChildNodes[i];
            var tableColumnCountXpath = config.GetXPath("VariantTableColumnCount");
            var columnCount = table.SelectNodes(tableColumnCountXpath)?.Count ?? 0;
            variantInfo = ParseVariantInfo(table, i, isAssociated: columnCount <= 5);
            variantInfos.Add(variantInfo);
        }

        // 3. return variant info.
        return variantInfos;
    }
    public VariantInfo ParseVariantInfo(HtmlNode table, int i, bool isAssociated = false)
    {
        var variantXpath = config.GetXPath("VariantRow");
        var weightNode = table.SelectSingleNode(".//td[contains(@class,'lbs')]");
        VariantInfo variantInfo = default;


        if (table.SelectSingleNode(variantXpath) != null && table.Name == "table")
        {
            string sku = string.Empty;
            var skuNode = table.SelectSingleNode(".//input[@name='sku']");
            string variantName = string.Empty;
            decimal weight = 0;
            decimal price = 0;
            decimal oldPrice = 0;

            // 3. Get the SKU from the input field if it exists, otherwise from the table cell.
            if (skuNode != null)
            {
                sku = skuNode.GetAttributeValue("value", null) ?? skuNode.InnerText;
                variantName = variantName.Replace(' ', '_') + "-" + sku;


            }
            // 4. Get the weight from the table if it exists.
            if (weightNode != null)
            {
                var weightText = weightNode.InnerText.Replace("&nbsp;", "")
                                                     .Replace("(", "")
                                                     .Replace(")", "")
                                                     .Replace("lbs", "").Trim();

                if (decimal.TryParse(weightText, out decimal w))
                    weight = w;
            }

            // Price
            var priceXpath = config.GetXPath("VariantPrice");
            var priceNodes = table.SelectNodes(priceXpath);


            foreach (var priceNode in priceNodes)
            {
                if (priceNode != null)
                {
                    var priceText = priceNode.InnerText.Replace("$", "").Trim();
                    if (decimal.TryParse(priceText, out decimal p))
                    {
                        if (price == 0)
                            price = p;
                        else
                        {
                            oldPrice = price;
                            price = p;
                        }
                    }
                }
            }

            variantInfo = new VariantInfo(HtmlNode.HtmlNodeTypeNameText, variantName, sku, weight, price, oldPrice, isAssociated);
        }
        return variantInfo;
    }


    public List<SpecificationAttributeOptionsInfo> ParseVariantSpecifications(HtmlDoc doc)
    {
        var variantSpecificationInfos = new List<SpecificationAttributeOptionsInfo>();
        // Get the variant specification tables
        var xpath = config.GetXPath("VariantSpecificationTables");
        var allTables = doc.Node(xpath)
                         ?? throw new InvalidDataException($"variant specification tables not found ({xpath}).");
        // Loop through all child nodes of the parent node to find the table with id starting with "specificationTable_"
        for (var i = 0; i < allTables.ChildNodes.Count; i++)
        {
            var table = allTables.ChildNodes[i];
            var variantSpecXpath = config.GetXPath("VariantSpecificationRow");
            if (table.SelectSingleNode(variantSpecXpath) != null && table.Name == "table" && table.Attributes["id"] != null && table.Attributes["id"].Value.StartsWith("specificationTable_"))
            {
                var specNameNode = table.SelectSingleNode(".//td[@class='spec-name']");
                var specValueNode = table.SelectSingleNode(".//td[@class='spec-value']");
                if (specNameNode != null && specValueNode != null)
                {
                    var specName = specNameNode.InnerText.Trim();
                    var specValue = specValueNode.InnerText.Trim();
                    var variantSpecInfo = new SpecificationAttributeOptionsInfo(doc.Source, specName, specValue, i);
                    variantSpecificationInfos.Add(variantSpecInfo);
                }
            }
        }
        return variantSpecificationInfos;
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
