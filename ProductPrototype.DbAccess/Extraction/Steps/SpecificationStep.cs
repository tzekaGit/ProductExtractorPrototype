using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>The specification group shared by every product: find it by name, or create it.</summary>
public sealed class SpecificationStep(ProductDbContext db, ExtractionConfig config)
{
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

    public async Task<(SpecificationAttribute SpecificationAttribute, bool Changed)> RunSpecsAsync(SpecificationAttributeGroup group, CancellationToken ct)
    {
        var name = config.GetString("SpecificationAttributeName");

        var specification = await db.SpecificationAttributes
            .Where(g => g.Name == name)
            .OrderBy(g => g.Id)
            .OrderBy(g => g.DisplayOrder)
            .FirstOrDefaultAsync(ct);

        if (specification != null) return (specification, false);   // shared definition: reuse it

        specification = new SpecificationAttribute { Name = name, DisplayOrder = 0, SpecificationAttributeGroupId = group.Id };
        db.SpecificationAttributes.Add(specification);
        await db.SaveChangesAsync(ct);               // the database assigns specification.Id here
        return (specification, true);
    }

    public async Task<(SpecificationAttributeOption SpecificationAttributeOptions, bool Changed)> RunSpecsOptionAsync(int specAttrId, CancellationToken ct)
    {
        var name = config.GetString("SpecificationAttributeName");

        var specOption = await db.SpecificationAttributeOptions
            .Where(g => g.Name == name)
            .OrderBy(g => g.Id)
            .OrderBy(g => g.DisplayOrder)
            .FirstOrDefaultAsync(ct);

        if (specOption != null) return (specOption, false);   // shared definition: reuse it

        specOption = new SpecificationAttributeOption
        {
            Name = name,
            SpecificationAttributeId = specAttrId,
            DisplayOrder = 0
        };
        db.SpecificationAttributeOptions.Add(specOption);
        await db.SaveChangesAsync(ct);               // the database assigns specOption.Id here
        return (specOption, true);
    }

    public async Task<(ProductSpecificationAttributeMapping ProdSpecAttrMapping, bool Changed)> RunSpecMappingsAsync(int productIdId, int specAttrOptionId, CancellationToken ct)
    {

        var prodSpecAttrMapping = await db.ProductSpecificationAttributeMappings
            .Where(g => g.ProductId == productIdId && g.SpecificationAttributeOptionId == specAttrOptionId)
            .OrderBy(g => g.Id)
            .OrderBy(g => g.DisplayOrder)
            .FirstOrDefaultAsync(ct);

        if (prodSpecAttrMapping != null) return (prodSpecAttrMapping, false);   // shared definition: reuse it

        prodSpecAttrMapping = new ProductSpecificationAttributeMapping
        {
            ProductId = productIdId,
            SpecificationAttributeOptionId = specAttrOptionId,
            ShowOnProductPage = config.GetBool("ShowOnProductPage"),
            AllowFiltering = config.GetBool("AllowFiltering"),
            DisplayOrder = 0

        };
        db.ProductSpecificationAttributeMappings.Add(prodSpecAttrMapping);
        await db.SaveChangesAsync(ct);               // the database assigns prodSpecAttrMapping.Id here
        return (prodSpecAttrMapping, true);
    }
}
