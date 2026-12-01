using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>
/// Everything about specifications, one table per method, in the order their Ids are needed:
/// group -> specAttr -> options -> product mappings. The first three are shared definitions (find or create);
/// the mappings belong to one product.
/// </summary>
public sealed class SpecificationStep(ProductDbContext db, ExtractionConfig config)
{
    /// <summary>The specification group shared by every product: find it by name, or create it.</summary>
    public async Task<(SpecificationAttributeGroup Group, bool Changed)> RunAsync(CancellationToken ct)
    {
        var name = config.GetString("SpecificationAttributeGroupName");

        var group = await db.SpecificationAttributeGroups
            .Where(g => g.Name == name)
            .OrderBy(g => g.Id)
            .FirstOrDefaultAsync(ct);

        if (group != null) return (group, false);   // shared definition: reuse it

        group = new SpecificationAttributeGroup { Name = name, DisplayOrder = 0 };
        db.SpecificationAttributeGroups.Add(group);
        await db.SaveChangesAsync(ct);               // the database assigns group.Id here
        return (group, true);
    }

    /// <summary>The specification specAttr shared by every product: find it by name, or create it in the group.</summary>
    public async Task<(SpecificationAttribute SpecificationAttribute, bool Changed)> RunSpecsAsync(SpecificationAttributeGroup group, CancellationToken ct)
    {
        var name = config.GetString("SpecificationAttributeName");

        var specification = await db.SpecificationAttributes
            .Where(a => a.Name == name)
            .OrderBy(a => a.Id)
            .FirstOrDefaultAsync(ct);

        if (specification != null) return (specification, false);   // shared definition: reuse it

        specification = new SpecificationAttribute { Name = name, DisplayOrder = 0, SpecificationAttributeGroupId = group.Id };
        db.SpecificationAttributes.Add(specification);
        await db.SaveChangesAsync(ct);               // the database assigns specification.Id here
        return (specification, true);
    }

    /// <summary>
    /// One option per name (the variant group headers of the page). The ones that exist for this specAttr are reused
    /// (one query), the missing ones are created. Returns the options in the order of the names.
    /// </summary>
    public async Task<(List<SpecificationAttributeOption> Options, bool Changed)> RunSpecsOptionAsync(SpecificationAttribute attribute, IReadOnlyList<string> names, CancellationToken ct)
    {
        var wanted = names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (wanted.Count == 0) return (new List<SpecificationAttributeOption>(), false);

        var options = await db.SpecificationAttributeOptions
            .Where(o => o.SpecificationAttributeId == attribute.Id && wanted.Contains(o.Name))
            .ToListAsync(ct);

        var missing = wanted.Where(n => !options.Any(o => Same(o.Name, n))).ToList();
        if (missing.Count > 0)
        {
            var order = await db.SpecificationAttributeOptions
                .Where(o => o.SpecificationAttributeId == attribute.Id)
                .MaxAsync(o => (int?)o.DisplayOrder, ct) ?? 0;

            foreach (var name in missing)
            {
                var option = new SpecificationAttributeOption { SpecificationAttributeId = attribute.Id, Name = name, DisplayOrder = ++order };
                db.SpecificationAttributeOptions.Add(option);
                options.Add(option);
            }
            await db.SaveChangesAsync(ct);           // the database assigns the new options' Ids here
        }

        return (wanted.Select(n => options.First(o => Same(o.Name, n))).ToList(), missing.Count > 0);
    }

    /// <summary>Links the product to each option (Product_SpecificationAttribute_Mapping), skipping the links that exist.</summary>
    public async Task<bool> RunSpecMappingsAsync(Product product, IReadOnlyList<SpecificationAttributeOption> options, CancellationToken ct)
    {
        var productId = product.Id;
        var optionIds = options.Select(o => o.Id).ToList();

        var linked = await db.ProductSpecificationAttributeMappings
            .Where(m => m.ProductId == productId && optionIds.Contains(m.SpecificationAttributeOptionId))
            .Select(m => m.SpecificationAttributeOptionId)
            .ToListAsync(ct);

        for (var i = 0; i < options.Count; i++)
        {
            if (linked.Contains(options[i].Id)) continue;

            db.ProductSpecificationAttributeMappings.Add(new ProductSpecificationAttributeMapping
            {
                ProductId = productId,
                SpecificationAttributeOptionId = options[i].Id,
                AttributeTypeId = config.GetNumber("AttributeTypeId"),
                ShowOnProductPage = config.GetBool("ShowOnProductPage"),
                AllowFiltering = config.GetBool("AllowFiltering"),
                DisplayOrder = i + 1
            });
        }

        return await db.SaveChangesAsync(ct) > 0;
    }

    /// <summary>
    /// One option per name (the variant group headers of the page). The ones that exist for this specAttr are reused
    /// (one query), the missing ones are created. Returns the options in the order of the names.
    /// </summary>
    public async Task<(List<SpecificationAttributeOption> Options, bool Changed)> RunVariantSpecsOptionAsync(List<SpecificationAttributeOptionsInfo> specAttrs, IReadOnlyList<string> names, CancellationToken ct)
    {
        List<SpecificationAttributeOption> options = default;
        foreach (var specAttr in specAttrs)
        {
            var wanted = names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (wanted.Count == 0) return (new List<SpecificationAttributeOption>(), false);

            options = await db.SpecificationAttributeOptions
                         .Where(o => wanted.Contains(o.Name))
                         .ToListAsync(ct);

            var missing = wanted.Where(n => !options.Any(o => Same(o.Name, n))).ToList();
            if (missing.Count > 0)
            {
                var order = await db.SpecificationAttributeOptions
                                    .Where(o => o.Name == specAttr.Name)
                                    .MaxAsync(o => (int?)o.DisplayOrder, ct) ?? 0;

                foreach (var name in missing)
                {
                    var option = new SpecificationAttributeOption { Name = name, DisplayOrder = ++order };
                    db.SpecificationAttributeOptions.Add(option);
                    options.Add(option);
                }
                await db.SaveChangesAsync(ct);           // the database assigns the new options' Ids here
            }
        }
        return (options, true);
    }


    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
