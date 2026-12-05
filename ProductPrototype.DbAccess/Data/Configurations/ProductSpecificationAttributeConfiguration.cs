using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class ProductSpecificationAttributeConfiguration : IEntityTypeConfiguration<ProductSpecificationAttribute>
{
    public void Configure(EntityTypeBuilder<ProductSpecificationAttribute> builder)
    {
        builder.ToTable("Product_SpecificationAttribute_Mapping");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CustomValue).HasMaxLength(4000).IsRequired(false);

        // Convenience enum wrapper over AttributeTypeId; it is not a database column.
        builder.Ignore(x => x.AttributeType);

        builder.HasOne<Product>()
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<SpecificationAttributeOption>()
            .WithMany()
            .HasForeignKey(x => x.SpecificationAttributeOptionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}