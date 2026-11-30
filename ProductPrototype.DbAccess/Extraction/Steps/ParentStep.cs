using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>Creates the parent (grouped) product, or updates it when asked. Later steps use ctx.Parent.Id.</summary>
public sealed class ParentStep(ProductDbContext db, ExtractionConfig config)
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
}
