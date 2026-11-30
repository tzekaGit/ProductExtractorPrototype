using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Extraction.Steps;

/// <summary>Creates the parent (grouped) product, or updates it when asked. Later steps use ctx.Parent.Id.</summary>
public sealed class SpecificationStep(ProductDbContext db, ExtractionConfig config)
{
    public async Task<(SpecificationAttributeGroup? SpecificationAttributeInfo, bool IsNew, bool Changed)> RunAsync(SpecificationAttributeGroupInfo info, bool update, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var specificationAttributeGroup = await db.SpecificationAttributeGroups
            .Where(p => p.Name == info.Name)
            .OrderBy(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (specificationAttributeGroup != null && !update) return (null, false, false);
        var name = config.GetString("SpecificationAttributeGroupName").ToString();
        var isNew = specificationAttributeGroup == null;
        specificationAttributeGroup = new SpecificationAttributeGroup()
        {
            Name = info.Name,
            DisplayOrder = 0
        };

        if (isNew)
        {
            db.SpecificationAttributeGroups.Add(specificationAttributeGroup);
        }
        else
        {
            db.ChangeTracker.DetectChanges();
            if (db.Entry(specificationAttributeGroup).State != EntityState.Modified) return (specificationAttributeGroup, false, false);   // every value equals the stored one
        }

        await db.SaveChangesAsync(ct);   // the database assigns SpecificationAttributeGroupInfo.Id here
        return (specificationAttributeGroup, isNew, true);
    }


}
