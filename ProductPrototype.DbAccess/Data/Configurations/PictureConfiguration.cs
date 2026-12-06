using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class PictureConfiguration : IEntityTypeConfiguration<Picture>
{
    public void Configure(EntityTypeBuilder<Picture> builder)
    {
        builder.ToTable("Picture");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MimeType).IsRequired();
    }
}

public sealed class ProductPictureConfiguration : IEntityTypeConfiguration<ProductPicture>
{
    public void Configure(EntityTypeBuilder<ProductPicture> builder)
    {
        builder.ToTable("Product_Picture_Mapping");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.ProductId);
        builder.HasIndex(x => x.PictureId);

        // nopCommerce declares both foreign keys; the picture is saved first, so the order of the inserts is safe.
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Picture>().WithMany().HasForeignKey(x => x.PictureId).OnDelete(DeleteBehavior.Cascade);
    }
}
