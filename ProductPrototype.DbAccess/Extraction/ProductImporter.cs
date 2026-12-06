using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;
using ProductPrototype.DbAccess.Extraction.Steps;
using System.Text.Json.Serialization;

namespace ProductPrototype.DbAccess.Extraction;

[JsonConverter(typeof(JsonStringEnumConverter))]   // shows "Created" in the JSON instead of 0
public enum ImportStatus { Created, Updated, Unchanged, AlreadyExists, Failed }

public sealed record ImportResult(string File, string? Name, string? Sku, ImportStatus Status, string? Error = null, IReadOnlyList<string>? Warnings = null);

/// <summary>Imports one saved HTML page: parse it, then run the import steps in one transaction.</summary>
public sealed class ProductImporter(HtmlPageParser parser, ProductDbContext db, ProductStep productStep, SpecificationStep specificationStep, AttributeStep attributeStep, PictureStep pictureStep, PageLoader loader, PageStructureCheck structureCheck)
{
    public async Task<ImportResult> ImportAsync(string folder, string page, bool update = false, CancellationToken ct = default)
    {
        var isUrl = PageLoader.IsUrl(page);
        var name = isUrl ? page : Path.GetFileName(page);   // drops any folder part, so the query string can't leave the folder
        try
        {
            if (isUrl)
            {
                var (html, source) = await loader.LoadUrlAsync(page, ct);   // only hosts of AllowedPageHosts
                return await ImportHtmlAsync(html, source, update, ct);
            }

            var candidates = name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                ? new[] { name }
                : new[] { name + ".htm", name + ".html" };

            var file = candidates.Select(c => Path.Combine(folder, c)).FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException($"{name} not found in {folder}");

            return await ImportHtmlAsync(await File.ReadAllTextAsync(file, ct), Path.GetFileName(file), update, ct);
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            return new ImportResult(name, null, null, ImportStatus.Failed, ex.Message);
        }
    }

    private async Task<ImportResult> ImportHtmlAsync(string html, string source, bool update, CancellationToken ct)
    {
        var doc = parser.Load(html, source);

        // 0. Is the page built the way the XPaths expect? Checked on the untouched page: the parser edits its copy of it.
        var report = structureCheck.Check(doc);
        if (!report.IsValid) throw new InvalidDataException(report.Describe());

        // 1. Read before the database is touched: a view-source file or a missing title fails here.
        var parent = parser.ParseParent(doc);

        // 2. One option per variants group header on this page (e.g. "Flat Park Bench | 6' Length"); the parent is linked to all of them.
        var groups = parser.ParseGroups(doc);

        // 3. The variants and associated products from the pricing tables. Index is a temporary key; it becomes a real Id after the save.
        var variantInfos = parser.ParseVariants(doc, parent.Name);

        //================================================
        // Begin transaction: if any step fails, the database is rolled back and the next file can be imported.
        // ================================================
        await using var tx = await db.Database.BeginTransactionAsync(ct);   // no CommitAsync = rollback

        // 1. Parent: everything else hangs off its Id

        var (product, isNew, changed) = await productStep.RunAsync(parent, update, ct);
        if (product == null) return Result(parent, ImportStatus.AlreadyExists);


        // 2. The specification group and attribute are shared by every product: find them, or create them.
        var (specGroup, groupChanged) = await specificationStep.RunAsync("SpecificationAttributeGroupName", ct);
        var (specAttribute, attributeChanged) = await specificationStep.RunSpecsAsync(specGroup, "SpecificationAttributeName", ct);

        //3. The specification options are the variant group headers of this page, and the mappings link them to this product.
        var (options, optionsChanged) = await specificationStep.RunSpecsOptionAsync(specAttribute, groups.Select(g => g.Header).ToList(), ct);
        var mappingsChanged = await specificationStep.RunSpecMappingsAsync(product, options, ct);
        changed |= groupChanged | attributeChanged | optionsChanged | mappingsChanged;

        // 4. Variants and associated products in one batch; ByIndex turns the temporary page keys into the saved products.
        var (variants, variantsChanged, warnings) = await productStep.RunVariantsAsync(variantInfos, product, update, ct);
        warnings.AddRange(report.Warnings.Select(w => $"Optional tag not found: {w.Name} ({w.XPath})"));

        // 5. Each associated product is linked to the variant it follows.
        var relatedChanged = await productStep.RunRelatedProductsAsync(variantInfos, variants, ct);
        changed |= variantsChanged | relatedChanged;

        // 5b. Picture records (database only): the parent is named after the product, each variant after the product and its SKU.
        // The image files are copied and renamed by another part of the app.
        if (parent.ImagePath != null)
        {
            var targets = new List<(Product Product, string SeoFilename)> { (product, PictureStep.SeoFilename(parent.Name)) };
            targets.AddRange(variantInfos.Where(v => !v.IsAssociated).Select(v => (variants[v.Index], PictureStep.SeoFilename(parent.Name, v.Sku))));
            var (picturesChanged, pictureWarning) = await pictureStep.RunAsync(targets, parent.ImagePath, ct);
            changed |= picturesChanged;
            if (pictureWarning != null) warnings.Add(pictureWarning);
        }
        else warnings.Add("No main product image found on the page; no picture records created.");

        // 6. The second column of each variant (e.g. "Wall Mount") is an option of the TableColumn1 attribute, mapped back to the variant.
        var tableTexts = variantInfos.Where(v => v.Specification != null && !v.IsAssociated).Select(v => v.Specification!).ToList();
        if (tableTexts.Count > 0)
        {
            var (tableGroup, tableGroupChanged) = await specificationStep.RunAsync("TableSpecificationAttributeGroupName", ct);
            var (tableAttribute, tableAttributeChanged) = await specificationStep.RunSpecsAsync(tableGroup, "TableSpecificationAttributeName", ct);
            var (tableOptions, tableOptionsChanged) = await specificationStep.RunSpecsOptionAsync(tableAttribute, tableTexts, ct);
            var tableMappingsChanged = await specificationStep.RunVariantMappingsAsync(variantInfos, variants, tableOptions, v => v.Specification, ct);
            changed |= tableGroupChanged | tableAttributeChanged | tableOptionsChanged | tableMappingsChanged;
        }

        // 7. Each variant is mapped to the option of its group header (ProductGrouping1), e.g. "Flat Park Bench | 6' Length".
        var groupMappingsChanged = await specificationStep.RunVariantMappingsAsync(variantInfos, variants, options, v => v.Group, ct);
        changed |= groupMappingsChanged;

        // 8. The colour attributes of each variant: shared attributes, one mapping per variant and attribute, and the values (the options).
        var (attributes, attributesChanged) = await attributeStep.RunAttributesAsync(variantInfos, ct);
        var (attributeMappings, attributeMappingsChanged) = await attributeStep.RunMappingsAsync(variantInfos, variants, attributes, ct);
        var attributeValuesChanged = await attributeStep.RunValuesAsync(variantInfos, variants, attributes, attributeMappings, ct);
        changed |= attributesChanged | attributeMappingsChanged | attributeValuesChanged;

        await tx.CommitAsync(ct);
        return Result(parent, isNew ? ImportStatus.Created : changed ? ImportStatus.Updated : ImportStatus.Unchanged, warnings);
    }

    private static ImportResult Result(ParentInfo info, ImportStatus status, IReadOnlyList<string>? warnings = null) =>
        new(info.Source, info.Name, info.Sku, status, Warnings: warnings is { Count: > 0 } ? warnings : null);
}
