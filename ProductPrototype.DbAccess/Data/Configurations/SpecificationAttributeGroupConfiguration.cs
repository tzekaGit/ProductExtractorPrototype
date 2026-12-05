using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class SpecificationAttributeGroupConfiguration : IEntityTypeConfiguration<SpecificationAttributeGroup>
{
    public void Configure(EntityTypeBuilder<SpecificationAttributeGroup> builder)
    {
        builder.ToTable("SpecificationAttributeGroup");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired();
    }
}