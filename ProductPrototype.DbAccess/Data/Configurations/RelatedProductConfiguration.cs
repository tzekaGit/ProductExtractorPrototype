using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data.Configurations;

public sealed class RelatedProductConfiguration : IEntityTypeConfiguration<RelatedProduct>
{
    public void Configure(EntityTypeBuilder<RelatedProduct> builder)
    {
        builder.ToTable("RelatedProduct");
        builder.HasKey(x => x.Id);

        // nopCommerce's RelatedProductBuilder does not declare foreign-key constraints.
    }
}