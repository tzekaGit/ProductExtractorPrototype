using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Extraction.Steps;
using System.Text.Json.Serialization;

namespace ProductPrototype.DbAccess.Extraction;

[JsonConverter(typeof(JsonStringEnumConverter))]   // shows "Created" in the JSON instead of 0
public enum ImportStatus { Created, Updated, Unchanged, AlreadyExists, Failed }

public sealed record ImportResult(string File, string? Name, string? Sku, ImportStatus Status, string? Error = null);

/// <summary>Imports one saved HTML page: parse it, then run the import steps in one transaction.</summary>
public sealed class ProductImporter(HtmlPageParser parser, ProductDbContext db, ProductStep parentStep, SpecificationStep specificationStep)
{
    public async Task<ImportResult> ImportAsync(string folder, string page, bool update = false, CancellationToken ct = default)
    {
        var name = Path.GetFileName(page);   // drops any folder part, so the query string can't leave the folder
        try
        {
            var candidates = name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
                ? new[] { name }
                : new[] { name + ".htm", name + ".html" };

            var file = candidates.Select(c => Path.Combine(folder, c)).FirstOrDefault(File.Exists)
                ?? throw new FileNotFoundException($"{name} not found in {folder}");

            return await ImportFileAsync(file, update, ct);
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            return new ImportResult(name, null, null, ImportStatus.Failed, ex.Message);
        }
    }

    private async Task<ImportResult> ImportFileAsync(string file, bool update, CancellationToken ct)
    {
        var doc = parser.Load(await File.ReadAllTextAsync(file, ct), Path.GetFileName(file));
        // 1. Read before the database is touched: a view-source file or a missing title fails here.
        var parent = parser.ParseParent(doc);

        // 2. One option per variants group header on this page (e.g. "Flat Park Bench | 6' Length"); the parent is linked to all of them.
        var groups = parser.ParseGroups(doc);

        // 3. Get the variants info from the product tables.
        var variantInfos = parser.ParseVariants(doc);

        // 4. Get the variants info from the product tables.
        var variantSpecificationInfos = parser.ParseVariantSpecifications(doc);

        //================================================
        // Begin transaction: if any step fails, the database is rolled back and the next file can be imported.
        // ================================================
        await using var tx = await db.Database.BeginTransactionAsync(ct);   // no CommitAsync = rollback

        // 1. Parent: everything else hangs off its Id

        var (product, isNew, changed) = await parentStep.RunAsync(parent, update, ct);
        if (product == null) return Result(parent, ImportStatus.AlreadyExists);


        // 2. The specification group and attribute are shared by every product: find them, or create them.
        var (specGroup, groupChanged) = await specificationStep.RunAsync(ct);
        var (specAttribute, attributeChanged) = await specificationStep.RunSpecsAsync(specGroup, ct);

        //3. The specification options are the variant group headers of this page, and the mappings link them to this product.
        var (options, optionsChanged) = await specificationStep.RunSpecsOptionAsync(specAttribute, groups.Select(g => g.Header).ToList(), ct);
        var mappingsChanged = await specificationStep.RunSpecMappingsAsync(product, options, ct);
        changed |= groupChanged | attributeChanged | optionsChanged | mappingsChanged;

        // 4. Save each variant to product table, linked to the parent. The variant's name is made unique by appending the SKU.
        foreach (var variantInfo in variantInfos)
        {
            var (variant, isNewVariant, variantChanged) = await parentStep.RunVariantAsync(variantInfo, product.Id, update, ct);
            if (variant == null) return VariantResult(variantInfo, ImportStatus.AlreadyExists);
            changed |= variantChanged;

            var (variantOptions, VariantOptionsChanged) = await specificationStep.RunVariantSpecsOptionAsync(variantSpecificationInfos, groups.Select(g => g.Header).ToList(), ct);
            var variantMappingsChanged = await specificationStep.RunSpecMappingsAsync(product, options, ct);
            changed |= optionsChanged | mappingsChanged;


        }

        // // 3. Pictures belong to the parent.
        // changed |= await pictureStep.RunAsync(product, parent.ImageUrls, ct);

        //// 4. Image files, only when CheckImages is on.
        // changed |= await imageFileStep.RunAsync(parent.ImageUrls.Concat(parent.DescriptionImages), ct);

        //// 5. The variants of each group (next): the pricing walk will fill each GroupInfo with its variants rows.
        // changed |= await variantStep.RunAsync(product, groups, ct);

        await tx.CommitAsync(ct);
        return Result(parent, isNew ? ImportStatus.Created : changed ? ImportStatus.Updated : ImportStatus.Unchanged);
    }

    private static ImportResult Result(ParentInfo info, ImportStatus status) => new(info.Source, info.Name, info.Sku, status);
    private static ImportResult VariantResult(VariantInfo info, ImportStatus status) => new(info.Source, info.Name, info.Sku, status);
}
