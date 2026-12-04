using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>
/// Everything about specifications, one table per method, in the order their Ids are needed:
/// group -> specAttr -> options -> product mappings. The first three are shared definitions (find or create);
/// the mappings belong to one product.
/// </summary>
public sealed class AttributeStep(ProductDbContext db, ExtractionConfig config)
{
    /// <summary>The specification group shared by every product: find it by name, or create it.</summary>
    public async Task<(List<ProductAttribute> variantAtrributes, bool Changed)> RunAsync(List<ProductAttribute> variantAtrributes, CancellationToken ct)
    {
        foreach (var attr in variantAtrributes)
        {
            var attribute = await db.ProductAttributes
                 .Where(g => g.Name == attr.Name)
                 .OrderBy(g => g.Id)
                 .FirstOrDefaultAsync(ct);

            if (attribute != null) continue;

            db.ProductAttributes.Add(attribute);
            await db.SaveChangesAsync(ct);               // the database assigns group.Id here

        }
        return (variantAtrributes, true);
    }
}
