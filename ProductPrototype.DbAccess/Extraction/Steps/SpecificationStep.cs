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
}
