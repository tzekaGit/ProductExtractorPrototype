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

    /// <summary>
    /// All variants and associated products of the page in one batch: one query for their SKUs, one save for the new ones.
    /// A variant is a child of the parent (ParentGroupedProductId = parent.Id); an associated product is a standalone
    /// product (0) that is created once and reused. Returns the products by VariantInfo.Index, so the temporary page
    /// keys become real Ids here.
    /// </summary>
    public async Task<(Dictionary<int, Product> ByIndex, bool Changed, List<string> Warnings)> RunVariantsAsync(
        IReadOnlyList<VariantInfo> infos, Product parent, bool update, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var warnings = new List<string>();
        var skus = infos.Select(v => v.Sku).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        // Every SKU of the page, whatever its parent: shared products are found and reused.
        var products = await db.Products.Where(p => skus.Contains(p.Sku)).ToListAsync(ct);

        foreach (var info in infos)
        {
            var product = products.FirstOrDefault(p => Same(p.Sku, info.Sku));   // also finds one added a moment ago in this loop

            if (product == null)
            {
                product = NewVariant(info, now, info.IsAssociated ? 0 : parent.Id);
                db.Products.Add(product);
                products.Add(product);
            }
            else if (!info.IsAssociated && product.ParentGroupedProductId != parent.Id)
            {
                // The same SKU on another product (for example the umbrellas of a picnic table): reuse it, but say so.
                var message = $"SKU {info.Sku} already belongs to product {product.ParentGroupedProductId}; reused, not added to this parent.";
                if (!warnings.Contains(message)) warnings.Add(message);
            }
            else if (update && !info.IsAssociated)
            {
                ApplyValues(product, info);   // only the variants of this parent; a shared associated product is left alone
            }
        }

        db.ChangeTracker.DetectChanges();
        var entries = db.ChangeTracker.Entries<Product>().Where(e => e.Entity.Id != parent.Id).ToList();
        foreach (var entry in entries.Where(e => e.State == EntityState.Modified)) entry.Entity.UpdatedOnUtc = now;

        var changed = entries.Any(e => e.State is EntityState.Added or EntityState.Modified);
        if (changed) await db.SaveChangesAsync(ct);   // the database assigns the new Ids here

        var byIndex = infos.ToDictionary(i => i.Index, i => products.First(p => Same(p.Sku, i.Sku)));
        return (byIndex, changed, warnings);
    }

    /// <summary>Links each associated product to the variant it follows (RelatedProduct), skipping the links that exist.</summary>
    public async Task<bool> RunRelatedProductsAsync(IReadOnlyList<VariantInfo> infos, IReadOnlyDictionary<int, Product> byIndex, CancellationToken ct)
    {
        var links = infos.Where(i => i.ParentIndex != null)
            .Select(i => (From: byIndex[i.ParentIndex!.Value].Id, To: byIndex[i.Index].Id))   // temporary keys -> real Ids
            .Distinct()
            .ToList();
        if (links.Count == 0) return false;

        var fromIds = links.Select(l => l.From).Distinct().ToList();
        var existing = await db.RelatedProducts
            .Where(r => fromIds.Contains(r.ProductId1))
            .Select(r => new { r.ProductId1, r.ProductId2 })
            .ToListAsync(ct);

        var order = 0;
        foreach (var (fromId, toId) in links)
        {
            if (existing.Any(e => e.ProductId1 == fromId && e.ProductId2 == toId)) continue;
            db.RelatedProducts.Add(new RelatedProduct { ProductId1 = fromId, ProductId2 = toId, DisplayOrder = order++ });
        }

        return await db.SaveChangesAsync(ct) > 0;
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
    private Product NewVariant(VariantInfo info, DateTime now, int parentGroupedProductId)
    {
        var product = new Product
        {
            ParentGroupedProductId = parentGroupedProductId,
            ProductTypeId = config.GetNumber("ProductTypeId"),
            VisibleIndividually = info.IsAssociated,   // grouped children are shown through the parent; an associated product is standalone
            Published = true,
            Deleted = false,
            ShowOnHomepage = true,
            OrderMinimumQuantity = config.GetNumber("OrderMinimumQuantity"),
            OrderMaximumQuantity = config.GetNumber("OrderMaximumQuantity"),
            AvailableStartDateTimeUtc = now,
            CreatedOnUtc = now,
            UpdatedOnUtc = now,
            DisplayOrder = info.Index                  // the order on the page
        };
        ApplyValues(product, info);
        return product;
    }

    private static void ApplyValues(Product product, VariantInfo info)
    {
        product.Name = info.Name;
        product.Sku = info.Sku;
        product.Price = info.Price;
        product.OldPrice = info.OldPrice;
        product.Weight = info.Weight;
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
