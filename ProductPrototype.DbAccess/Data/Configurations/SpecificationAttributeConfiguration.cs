using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class SpecificationAttributeConfiguration : IEntityTypeConfiguration<SpecificationAttribute>
{
    public void Configure(EntityTypeBuilder<SpecificationAttribute> builder)
    {
        builder.ToTable("SpecificationAttribute");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired();

        builder.HasOne<SpecificationAttributeGroup>()
            .WithMany()
            .HasForeignKey(x => x.SpecificationAttributeGroupId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}