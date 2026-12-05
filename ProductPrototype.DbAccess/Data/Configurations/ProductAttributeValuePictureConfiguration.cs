using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class ProductAttributeValuePictureConfiguration : IEntityTypeConfiguration<ProductAttributeValuePicture>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValuePicture> builder)
    {
        builder.ToTable("ProductAttributeValuePicture");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ProductAttributeValueId)
            .HasDatabaseName("IX_ProductAttributeValuePicture_ProductAttributeValueId");

        // Keep the mapping independent of navigation properties. The current entity's
        // InverseProperty attribute refers to a collection that is not present on ProductAttributeValue.
        //builder.Ignore(x => x.ProductAttributeValue);

        builder.HasOne<ProductAttributeValue>()
            .WithMany()
            .HasForeignKey(x => x.ProductAttributeValueId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}