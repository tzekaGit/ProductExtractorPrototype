using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class PredefinedProductAttributeValueConfiguration : IEntityTypeConfiguration<PredefinedProductAttributeValue>
{
    public void Configure(EntityTypeBuilder<PredefinedProductAttributeValue> builder)
    {
        builder.ToTable("PredefinedProductAttributeValue");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(400).IsRequired();
        builder.Property(x => x.PriceAdjustment).HasPrecision(18, 4);
        builder.Property(x => x.WeightAdjustment).HasPrecision(18, 4);
        builder.Property(x => x.Cost).HasPrecision(18, 4);

        builder.HasOne<ProductAttribute>()
            .WithMany()
            .HasForeignKey(x => x.ProductAttributeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}