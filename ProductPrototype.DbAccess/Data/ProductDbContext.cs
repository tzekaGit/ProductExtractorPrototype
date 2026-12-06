using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data.Configurations;
using ProductPrototype.DbAccess.Data.Models;

namespace ProductPrototype.DbAccess.Data;

/// <summary>Only the tables this app writes. Add a DbSet here when a new step needs one.</summary>
public sealed class ProductDbContext(DbContextOptions<ProductDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<RelatedProduct> RelatedProducts => Set<RelatedProduct>();
    public DbSet<SpecificationAttributeGroup> SpecificationAttributeGroups => Set<SpecificationAttributeGroup>();
    public DbSet<SpecificationAttribute> SpecificationAttributes => Set<SpecificationAttribute>();
    public DbSet<SpecificationAttributeOption> SpecificationAttributeOptions => Set<SpecificationAttributeOption>();
    public DbSet<ProductSpecificationAttribute> ProductSpecificationAttributes => Set<ProductSpecificationAttribute>();

    public DbSet<Picture> Pictures => Set<Picture>();
    public DbSet<ProductPicture> ProductPictures => Set<ProductPicture>();

    public DbSet<ProductAttribute> ProductAttributes => Set<ProductAttribute>();
    public DbSet<ProductAttributeMapping> ProductAttributeMappings => Set<ProductAttributeMapping>();
    public DbSet<ProductAttributeValue> ProductAttributeValues => Set<ProductAttributeValue>();
    public DbSet<ProductAttributeValuePicture> ProductAttributeValuePictures => Set<ProductAttributeValuePicture>();
    public DbSet<PredefinedProductAttributeValue> PredefinedProductAttributeValues => Set<PredefinedProductAttributeValue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProductDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
