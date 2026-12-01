using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>Creates the parent (grouped) product, or updates it when asked. Later steps use ctx.Parent.Id.</summary>
public sealed class ProductStep(ProductDbContext db, ExtractionConfig config)
{
    public async Task<(Product? Product, bool IsNew, bool Changed)> RunAsync(ParentInfo info, bool update, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var parent = await db.Products
            .Where(p => p.Sku == info.Sku && p.ParentGroupedProductId == 0)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (parent != null && !update) return (null, false, false);

        var isNew = parent == null;
        parent ??= NewParent(now);

        // The values that come from the page. Add more here as they are extracted.
        parent.Name = info.Name;
        parent.Sku = info.Sku;
        parent.ShortDescription = info.ShortDescription;
        parent.FullDescription = info.FullDescription;

        if (isNew)
        {
            db.Products.Add(parent);
        }
        else
        {
            db.ChangeTracker.DetectChanges();
            if (db.Entry(parent).State != EntityState.Modified) return (parent, false, false);   // every value equals the stored one
            parent.UpdatedOnUtc = now;
        }

        await db.SaveChangesAsync(ct);   // the database assigns parent.Id here
        return (parent, isNew, true);
    }

    public async Task<(Product? Variant, bool IsNew, bool Changed)> RunVariantAsync(VariantInfo info, int parentGroupedProductId, bool update, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var variant = await db.Products
                             .Where(p => p.Sku == info.Sku && p.ParentGroupedProductId == 0)
                             .OrderBy(p => p.Id)
                             .FirstOrDefaultAsync(ct);

        if (variant != null && !update) return (null, false, false);

        var isNew = variant == null;
        variant ??= NewVariant(info, now, parentGroupedProductId);
        if (isNew)
        {
            db.Products.Add(variant);
        }
        else
        {
            db.ChangeTracker.DetectChanges();
            if (db.Entry(variant).State != EntityState.Modified) return (variant, false, false);   // every value equals the stored one
            variant.UpdatedOnUtc = now;
        }

        await db.SaveChangesAsync(ct);   // the database assigns parent.Id here
        return (variant, isNew, true);

    }

    private Product NewParent(DateTime now) => new()
    {
        ProductTypeId = config.GetNumber("ParentProductTypeId"),
        ProductTemplateId = config.GetNumber("ProductTemplateId"),   // stand-in until the template step exists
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
    private Product NewVariant(VariantInfo info, DateTime now, int parentGroupedProductId) => new()
    {
        ParentGroupedProductId = parentGroupedProductId,
        Sku = info.Sku,
        Name = info.Name,
        Published = true,
        Deleted = false,
        ProductTypeId = config.GetNumber("ProductTypeId"),
        CreatedOnUtc = DateTime.UtcNow,
        UpdatedOnUtc = DateTime.UtcNow,
        OrderMinimumQuantity = 1,
        OrderMaximumQuantity = 10,
        ShowOnHomepage = true,
        AvailableStartDateTimeUtc = DateTime.UtcNow,
        DisplayOrder = 0      // Optional: can set based on element order
    };
}
