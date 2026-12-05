using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class ProductAttributeValueConfiguration : IEntityTypeConfiguration<ProductAttributeValue>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValue> builder)
    {
        builder.ToTable("ProductAttributeValue");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(400).IsRequired();
        builder.Property(x => x.ColorSquaresRgb).HasMaxLength(100).IsRequired(false);
        builder.Property(x => x.PriceAdjustment).HasPrecision(18, 4);
        builder.Property(x => x.WeightAdjustment).HasPrecision(18, 4);
        builder.Property(x => x.Cost).HasPrecision(18, 4);

        // Convenience enum wrapper over AttributeValueTypeId; it is not a database column.
        builder.Ignore(x => x.AttributeValueType);

        builder.HasOne<ProductAttributeMapping>()
            .WithMany()
            .HasForeignKey(x => x.ProductAttributeMappingId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}