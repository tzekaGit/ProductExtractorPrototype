using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;
using System.Text.Json.Serialization;

namespace ProductPrototype.DbAccess.Extraction;

[JsonConverter(typeof(JsonStringEnumConverter))]   // shows "Created" in the JSON instead of 0
public enum ImportStatus { Created, Updated, Unchanged, AlreadyExists, Failed }

public sealed record ImportResult(string File, string? Name, string? Sku, ImportStatus Status, string? Error = null);

/// <summary>Imports one saved HTML productInfo as a parent product (create, or update when asked).</summary>
public sealed class ProductImporter(HtmlPageParser parser, ProductDbContext db, ExtractionConfig config)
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
        // Phase 1: read and parse the whole productInfo in memory. A parse error ends here, before the database is touched.
        var productInfo = parser.Parse(await File.ReadAllTextAsync(file, ct), Path.GetFileName(file));

        // Phase 2: write the productInfo in one transaction. Leaving without CommitAsync rolls everything back.
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var parent = await db.Products
            .Where(p => p.Sku == productInfo.Sku && p.ParentGroupedProductId == 0)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (parent != null && !update)
            return new ImportResult(productInfo.Source, productInfo.Name, productInfo.Sku, ImportStatus.AlreadyExists);

        var isNew = parent == null;
        var now = DateTime.UtcNow;
        parent ??= NewParent(now);

        // Only the values that come from the productInfo are set here; add more as they are extracted.
        parent.Name = productInfo.Name;
        parent.Sku = productInfo.Sku;

        if (isNew)
        {
            db.Products.Add(parent);
        }
        else
        {
            // A tracked product only counts as changed when a value really differs.
            if (!db.ChangeTracker.HasChanges())
                return new ImportResult(productInfo.Source, productInfo.Name, productInfo.Sku, ImportStatus.Unchanged);
            parent.UpdatedOnUtc = now;
        }

        await db.SaveChangesAsync(ct);   // the database assigns parent.Id here

        // Next levels go here, each one SaveChanges away from having its Ids:
        // variants (ParentGroupedProductId = parent.Id), attributes, specifications, mappings.

        await tx.CommitAsync(ct);
        return new ImportResult(productInfo.Source, productInfo.Name, productInfo.Sku, isNew ? ImportStatus.Created : ImportStatus.Updated);
    }

    private Product NewParent(DateTime now) => new()
    {
        ProductTypeId = config.GetNumber("ParentProductTypeId"),
        ProductTemplateId = config.GetNumber("ProductTemplateId"),
        ParentGroupedProductId = 0,
        VisibleIndividually = true,
        Published = true,
        Deleted = false,
        ShowOnHomepage = true,
        OrderMinimumQuantity = config.GetNumber("OrderMinimumQuantity"),
        OrderMaximumQuantity = config.GetNumber("OrderMaximumQuantity"),
        AvailableStartDateTimeUtc = now,
        CreatedOnUtc = now,
        UpdatedOnUtc = now
    };
}