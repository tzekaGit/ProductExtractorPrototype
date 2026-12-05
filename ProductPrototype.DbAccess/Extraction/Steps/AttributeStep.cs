using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>
/// The colour attributes of the variants, one table per method, in the order their Ids are needed:
/// attributes (shared) -> product attribute mappings (one per variant and attribute) -> values and predefined values.
/// </summary>
public sealed class AttributeStep(ProductDbContext db, ExtractionConfig config)
{
    /// <summary>The attributes of the page, shared by every product: found by name (one query), the missing ones created.</summary>
    public async Task<(Dictionary<string, ProductAttribute> ByName, bool Changed)> RunAttributesAsync(
        IReadOnlyList<VariantInfo> infos, CancellationToken ct)
    {
        var byName = new Dictionary<string, ProductAttribute>(StringComparer.OrdinalIgnoreCase);
        var names = infos.SelectMany(i => i.Attributes ?? Array.Empty<AttributeInfo>())
            .Select(a => a.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (names.Count == 0) return (byName, false);

        var existing = await db.ProductAttributes.Where(a => names.Contains(a.Name)).OrderBy(a => a.Id).ToListAsync(ct);
        foreach (var attribute in existing) byName.TryAdd(attribute.Name, attribute);   // the first one wins if the database holds duplicates

        var changed = false;
        foreach (var name in names.Where(n => !byName.ContainsKey(n)))
        {
            var attribute = new ProductAttribute { Name = name, Description = name };
            db.ProductAttributes.Add(attribute);
            byName[name] = attribute;
            changed = true;
        }
        if (changed) await db.SaveChangesAsync(ct);   // new attributes get their Ids here

        return (byName, changed);
    }

    /// <summary>One mapping per variant and attribute (Product_ProductAttribute_Mapping), keyed by (product Id, attribute Id).</summary>
    public async Task<(Dictionary<(int ProductId, int AttributeId), ProductAttributeMapping> Mappings, bool Changed)> RunMappingsAsync(
        IReadOnlyList<VariantInfo> infos, IReadOnlyDictionary<int, Product> byIndex,
        IReadOnlyDictionary<string, ProductAttribute> attributes, CancellationToken ct)
    {
        var mappings = new Dictionary<(int ProductId, int AttributeId), ProductAttributeMapping>();

        var wanted = new List<(int ProductId, int AttributeId, int Order)>();
        foreach (var info in infos.Where(i => !i.IsAssociated && i.Attributes is { Count: > 0 }))
        {
            var productId = byIndex[info.Index].Id;   // temporary page key -> real Id
            for (var i = 0; i < info.Attributes!.Count; i++)
                wanted.Add((productId, attributes[info.Attributes[i].Name].Id, i));
        }
        if (wanted.Count == 0) return (mappings, false);

        var productIds = wanted.Select(w => w.ProductId).Distinct().ToList();
        var existing = await db.ProductAttributeMappings.Where(m => productIds.Contains(m.ProductId)).OrderBy(m => m.Id).ToListAsync(ct);
        foreach (var mapping in existing) mappings.TryAdd((mapping.ProductId, mapping.ProductAttributeId), mapping);

        var changed = false;
        foreach (var (productId, attributeId, order) in wanted.Where(w => mappings.ContainsKey((w.ProductId, w.AttributeId))))
        {
            var mapping = mappings[(productId, attributeId)];
            if (mapping.DisplayOrder == order) continue;
            mapping.DisplayOrder = order;   // an earlier import may have stored another order (Color must be first)
            changed = true;
        }
        foreach (var (productId, attributeId, order) in wanted.Where(w => !mappings.ContainsKey((w.ProductId, w.AttributeId))))
        {
            var mapping = new ProductAttributeMapping
            {
                ProductId = productId,
                ProductAttributeId = attributeId,
                AttributeControlTypeId = config.GetNumber("ProductAttributeControlTypeId"),
                DisplayOrder = order
            };
            db.ProductAttributeMappings.Add(mapping);
            mappings[(productId, attributeId)] = mapping;
            changed = true;
        }
        if (changed) await db.SaveChangesAsync(ct);   // new mappings get their Ids here

        return (mappings, changed);
    }

    /// <summary>The values of each mapping (the dropdown options) and the predefined values of each attribute. Existing ones are skipped.</summary>
    public async Task<bool> RunValuesAsync(
        IReadOnlyList<VariantInfo> infos, IReadOnlyDictionary<int, Product> byIndex,
        IReadOnlyDictionary<string, ProductAttribute> attributes,
        IReadOnlyDictionary<(int ProductId, int AttributeId), ProductAttributeMapping> mappings, CancellationToken ct)
    {
        var rows = infos.Where(i => !i.IsAssociated && i.Attributes is { Count: > 0 })
            .SelectMany(info => info.Attributes!.Select(a => (ProductId: byIndex[info.Index].Id, Attribute: attributes[a.Name], a.Options)))
            .ToList();
        if (rows.Count == 0) return false;

        // Values of the mappings: one query for all the mappings of the page.
        var mappingIds = rows.Select(r => mappings[(r.ProductId, r.Attribute.Id)].Id).Distinct().ToList();
        var values = await db.ProductAttributeValues
            .Where(v => mappingIds.Contains(v.ProductAttributeMappingId))
            .Select(v => new { v.ProductAttributeMappingId, v.Name })
            .ToListAsync(ct);
        var haveValues = values.Select(v => $"{v.ProductAttributeMappingId}|{v.Name.ToLowerInvariant()}").ToHashSet();

        foreach (var row in rows)
        {
            var mappingId = mappings[(row.ProductId, row.Attribute.Id)].Id;
            for (var j = 0; j < row.Options.Count; j++)
            {
                if (!haveValues.Add($"{mappingId}|{row.Options[j].ToLowerInvariant()}")) continue;
                db.ProductAttributeValues.Add(new ProductAttributeValue
                {
                    ProductAttributeMappingId = mappingId,
                    Name = row.Options[j],
                    AttributeValueTypeId = 0,
                    DisplayOrder = j + 1
                });
            }
        }

        // Predefined values are shared by attribute.
        var attributeIds = rows.Select(r => r.Attribute.Id).Distinct().ToList();
        var predefined = await db.PredefinedProductAttributeValues
            .Where(v => attributeIds.Contains(v.ProductAttributeId))
            .Select(v => new { v.ProductAttributeId, v.Name })
            .ToListAsync(ct);
        var havePredefined = predefined.Select(v => $"{v.ProductAttributeId}|{v.Name.ToLowerInvariant()}").ToHashSet();

        foreach (var row in rows)
        {
            foreach (var option in row.Options)
            {
                if (!havePredefined.Add($"{row.Attribute.Id}|{option.ToLowerInvariant()}")) continue;
                db.PredefinedProductAttributeValues.Add(new PredefinedProductAttributeValue
                {
                    ProductAttributeId = row.Attribute.Id,
                    Name = option,
                    IsPreSelected = false,
                    DisplayOrder = 0
                });
            }
        }

        return await db.SaveChangesAsync(ct) > 0;
    }
}
