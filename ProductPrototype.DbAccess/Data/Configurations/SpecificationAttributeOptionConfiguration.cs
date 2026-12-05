using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class SpecificationAttributeOptionConfiguration : IEntityTypeConfiguration<SpecificationAttributeOption>
{
    public void Configure(EntityTypeBuilder<SpecificationAttributeOption> builder)
    {
        builder.ToTable("SpecificationAttributeOption");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired();
        builder.Property(x => x.ColorSquaresRgb).HasMaxLength(100).IsRequired(false);

        builder.HasOne<SpecificationAttribute>()
            .WithMany()
            .HasForeignKey(x => x.SpecificationAttributeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}