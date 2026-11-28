using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;
using ProductPrototype.DbAccess.Interfaces;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>Creates the parent (grouped) product, or updates it when asked. Later steps use ctx.Parent.Id.</summary>
public sealed class ParentStep(ProductDbContext db, ExtractionConfig config) : IImportStep
{
    public async Task RunAsync(ImportContext ctx, CancellationToken ct)
    {
        var info = ctx.Info;
        var now = DateTime.UtcNow;

        var parent = await db.Products
            .Where(p => p.Sku == info.Sku && p.ParentGroupedProductId == 0)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (parent != null && !ctx.Update)
        {
            ctx.Result = ImportStatus.AlreadyExists;
            return;
        }

        var isNew = parent == null;
        parent ??= NewParent(now);

        // The values that come from the page. Add more here as they are extracted.
        parent.Name = info.Name;
        parent.Sku = info.Sku;
        parent.ShortDescription = info.ShortDescription;
        parent.FullDescription = info.FullDescription;

        ctx.Parent = parent;
        ctx.IsNew = isNew;

        if (isNew)
        {
            db.Products.Add(parent);
        }
        else
        {
            db.ChangeTracker.DetectChanges();
            if (db.Entry(parent).State != EntityState.Modified) return;   // every value equals the stored one
            parent.UpdatedOnUtc = now;
        }

        await db.SaveChangesAsync(ct);   // the database assigns parent.Id here
        ctx.Changed = true;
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
