using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Product");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).HasMaxLength(400).IsRequired();
        builder.Property(x => x.MetaKeywords).HasMaxLength(400);
        builder.Property(x => x.MetaTitle).HasMaxLength(400);
        builder.Property(x => x.Sku).HasMaxLength(400);
        builder.Property(x => x.ManufacturerPartNumber).HasMaxLength(400);
        builder.Property(x => x.Gtin).HasMaxLength(400);
        builder.Property(x => x.RequiredProductIds).HasMaxLength(1000);
        builder.Property(x => x.AllowedQuantities).HasMaxLength(1000);

        builder.Property(x => x.OverriddenGiftCardAmount).HasPrecision(18, 4);
        builder.Property(x => x.AdditionalShippingCharge).HasPrecision(18, 4);
        builder.Property(x => x.Price).HasPrecision(18, 4);
        builder.Property(x => x.OldPrice).HasPrecision(18, 4);
        builder.Property(x => x.ProductCost).HasPrecision(18, 4);
        builder.Property(x => x.MinimumCustomerEnteredPrice).HasPrecision(18, 4);
        builder.Property(x => x.MaximumCustomerEnteredPrice).HasPrecision(18, 4);
        builder.Property(x => x.BasepriceAmount).HasPrecision(18, 4);
        builder.Property(x => x.BasepriceBaseAmount).HasPrecision(18, 4);
        builder.Property(x => x.Weight).HasPrecision(18, 4);
        builder.Property(x => x.Length).HasPrecision(18, 4);
        builder.Property(x => x.Width).HasPrecision(18, 4);
        builder.Property(x => x.Height).HasPrecision(18, 4);

        builder.Property(x => x.PreOrderAvailabilityStartDateTimeUtc).HasPrecision(6);
        builder.Property(x => x.MarkAsNewStartDateTimeUtc).HasPrecision(6);
        builder.Property(x => x.MarkAsNewEndDateTimeUtc).HasPrecision(6);
        builder.Property(x => x.AvailableStartDateTimeUtc).HasPrecision(6);
        builder.Property(x => x.AvailableEndDateTimeUtc).HasPrecision(6);
        builder.Property(x => x.CreatedOnUtc).HasPrecision(6);
        builder.Property(x => x.UpdatedOnUtc).HasPrecision(6);
    }
}