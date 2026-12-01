using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Extraction.Steps;
using System.Text.Json.Serialization;

namespace ProductPrototype.DbAccess.Extraction;

[JsonConverter(typeof(JsonStringEnumConverter))]   // shows "Created" in the JSON instead of 0
public enum ImportStatus { Created, Updated, Unchanged, AlreadyExists, Failed }

public sealed record ImportResult(string File, string? Name, string? Sku, ImportStatus Status, string? Error = null);

/// <summary>Imports one saved HTML page: parse it, then run the import steps in one transaction.</summary>
public sealed class ProductImporter(HtmlPageParser parser, ProductDbContext db, ParentStep parentStep, SpecificationStep specificationStep)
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
        // Read before the database is touched: a view-source file or a missing title fails here.
        var parent = parser.ParseParent(doc);
        await using var tx = await db.Database.BeginTransactionAsync(ct);   // no CommitAsync = rollback

        // 1. Parent: everything else hangs off its Id.
        var (product, isNew, changed) = await parentStep.RunAsync(parent, update, ct);
        if (product == null) return Result(parent, ImportStatus.AlreadyExists);

        // 2. The specification group is shared by every product: find it, or create it.
        var (specGroup, groupChanged) = await specificationStep.RunAsync(ct);
        changed |= groupChanged;

        // 2. The specification attribute is shared by many product: find it, or create it.
        var (specAttribute, specChanged) = await specificationStep.RunSpecsAsync(specGroup, ct);
        changed |= specChanged;

        // 2. Create  specification attribute option: find it, or create it.
        var (specAttributeoption, specOptionChanged) = await specificationStep.RunSpecsOptionAsync(specAttribute.Id, ct);
        changed |= specOptionChanged;

        // 2. Create  specification attribute mapping: find it, or create it.
        var (specAttributemapping, specMappingChanged) = await specificationStep.RunSpecMappingsAsync(product.Id, specAttributeoption.Id, ct);
        changed |= specMappingChanged;


        // // 3. Pictures belong to the parent.
        // changed |= await pictureStep.RunAsync(product, parent.ImageUrls, ct);

        //// 4. Image files, only when CheckImages is on.
        // changed |= await imageFileStep.RunAsync(parent.ImageUrls.Concat(parent.DescriptionImages), ct);

        //// 5. The variant groups. One pass over the pricing tables will also give the variants, attributes and associated rows.
        //  var groups = parser.ParseGroups(doc);
        //  changed |= await groupingStep.RunAsync(product, groups, ct);
        // changed |= await variantStep.RunAsync(product, groups, ct);   // next

        await tx.CommitAsync(ct);
        return Result(parent, isNew ? ImportStatus.Created : changed ? ImportStatus.Updated : ImportStatus.Unchanged);
    }

    private static ImportResult Result(ParentInfo info, ImportStatus status) => new(info.Source, info.Name, info.Sku, status);
}
