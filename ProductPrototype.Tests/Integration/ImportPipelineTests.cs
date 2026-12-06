using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Extraction;
using ProductPrototype.DbAccess.Extraction.Steps;

namespace ProductPrototype.Tests.Integration;

/// <summary>
/// The whole import of one saved page against a real SQL Server database, with no transaction around the test
/// (the importer commits its own). The data of the page is deleted before and after every test.
///
/// Run:  set PRODUCT_TEST_CONNECTION=Server=.;Database=Belson4.91_Test;Trusted_Connection=True;TrustServerCertificate=True
///       dotnet test
/// Skip: dotnet test --filter "Category!=Integration"
/// </summary>
[Trait("Category", "Integration")]
public sealed class ImportPipelineTests : IAsyncLifetime
{
    private const string Page = "Classic-Style-Park-Bench-with-Perforated-Pattern-Steel.htm";

    private readonly string _folder = Path.Combine(AppContext.BaseDirectory, "TestData");
    private ServiceProvider? _services;
    private ParentInfo _parent = null!;
    private List<VariantInfo> _variants = null!;

    // ---- setup and cleanup ----

    public async Task InitializeAsync()
    {
        var connection = Environment.GetEnvironmentVariable(IntegrationFactAttribute.ConnectionVariable);
        if (string.IsNullOrWhiteSpace(connection)) return;   // the tests are skipped

        // The cleanup deletes rows, so refuse to run on anything that is not named as a test database.
        var database = new SqlConnectionStringBuilder(connection).InitialCatalog;
        if (!database.Contains("test", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Database '{database}' does not look like a test database (its name must contain 'Test').");

        var configPath = Path.Combine(AppContext.BaseDirectory, "Config", "extraction.json");
        _services = new ServiceCollection().AddProductExtraction(connection, configPath).BuildServiceProvider();

        // What the page holds, read the same way the importer reads it.
        var parser = _services.GetRequiredService<HtmlPageParser>();
        var doc = parser.Load(TestPaths.ReadPage(Page), Page);
        _parent = parser.ParseParent(doc);
        _variants = parser.ParseVariants(doc, _parent.Name);

        await CleanAsync();
    }

    public async Task DisposeAsync()
    {
        if (_services == null) return;
        await CleanAsync();
        await _services.DisposeAsync();
    }

    /// <summary>Deletes everything the page created, children first. Shared rows (attributes, specification options) stay: they are find-or-create.</summary>
    private async Task CleanAsync()
    {
        using var scope = _services!.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();

        var skus = _variants.Select(v => v.Sku).Append(_parent.Sku).Distinct().ToList();
        var productIds = await db.Products.Where(p => skus.Contains(p.Sku!)).Select(p => p.Id).ToListAsync();
        var pictureIds = await db.ProductPictures.Where(m => productIds.Contains(m.ProductId)).Select(m => m.PictureId).ToListAsync();

        var mappingIds = db.ProductAttributeMappings.Where(m => productIds.Contains(m.ProductId)).Select(m => m.Id);
        var valueIds = db.ProductAttributeValues.Where(v => mappingIds.Contains(v.ProductAttributeMappingId)).Select(v => v.Id);

        await db.ProductAttributeValuePictures.Where(x => valueIds.Contains(x.ProductAttributeValueId)).ExecuteDeleteAsync();
        await db.ProductAttributeValues.Where(v => mappingIds.Contains(v.ProductAttributeMappingId)).ExecuteDeleteAsync();
        await db.ProductAttributeMappings.Where(m => productIds.Contains(m.ProductId)).ExecuteDeleteAsync();
        await db.ProductSpecificationAttributes.Where(x => productIds.Contains(x.ProductId)).ExecuteDeleteAsync();
        await db.RelatedProducts.Where(r => productIds.Contains(r.ProductId1) || productIds.Contains(r.ProductId2)).ExecuteDeleteAsync();
        await db.ProductPictures.Where(m => productIds.Contains(m.ProductId)).ExecuteDeleteAsync();
        await db.Pictures.Where(p => pictureIds.Contains(p.Id)).ExecuteDeleteAsync();
        await db.Products.Where(p => productIds.Contains(p.Id)).ExecuteDeleteAsync();
    }

    // ---- tests ----

    [IntegrationFact]
    public async Task Import_WritesTheRecordsOfEveryStep()
    {
        using var scope = _services!.CreateScope();
        var importer = scope.ServiceProvider.GetRequiredService<ProductImporter>();
        var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();

        var result = await importer.ImportAsync(_folder, Page);
        Assert.True(result.Status == ImportStatus.Created, result.Error ?? result.Status.ToString());

        // 1. The parent
        var parent = await db.Products.SingleAsync(p => p.Sku == _parent.Sku && p.ParentGroupedProductId == 0);
        Assert.Equal(_parent.Name, parent.Name);

        // 2. Variants are children of the parent; associated products (the covers) are standalone.
        var variantSkus = _variants.Where(v => !v.IsAssociated).Select(v => v.Sku).Distinct().ToList();
        var associatedSkus = _variants.Where(v => v.IsAssociated).Select(v => v.Sku).Distinct().ToList();
        Assert.Equal(variantSkus.Count, await db.Products.CountAsync(p => p.ParentGroupedProductId == parent.Id));
        Assert.Equal(associatedSkus.Count, await db.Products.CountAsync(p => associatedSkus.Contains(p.Sku!) && p.ParentGroupedProductId == 0));

        var products = await db.Products.Where(p => variantSkus.Contains(p.Sku!) || associatedSkus.Contains(p.Sku!)).ToListAsync();
        var bySku = products.ToDictionary(p => p.Sku!, StringComparer.OrdinalIgnoreCase);

        // 3. Each associated product is linked to a variant.
        var variantIds = variantSkus.Select(s => bySku[s].Id).ToList();
        Assert.True(await db.RelatedProducts.AnyAsync(r => variantIds.Contains(r.ProductId1)), "No related product links were created.");

        // 4. Specifications: the parent is linked to every group header, and every variant to at least its own.
        var groupCount = _variants.Where(v => !v.IsAssociated).Select(v => v.Group).Distinct().Count();
        Assert.Equal(groupCount, await db.ProductSpecificationAttributes.CountAsync(s => s.ProductId == parent.Id));
        foreach (var id in variantIds)
            Assert.True(await db.ProductSpecificationAttributes.AnyAsync(s => s.ProductId == id), $"Variant {id} has no specification option.");

        // 5. Attributes: per variant the mappings follow the parsed order, and the values are the parsed options.
        foreach (var info in _variants.Where(v => !v.IsAssociated && v.Attributes is { Count: > 0 }))
        {
            var productId = bySku[info.Sku].Id;
            var mappings = await db.ProductAttributeMappings.Where(m => m.ProductId == productId).OrderBy(m => m.DisplayOrder).ToListAsync();
            Assert.Equal(info.Attributes!.Count, mappings.Count);

            for (var i = 0; i < mappings.Count; i++)
            {
                var attribute = await db.ProductAttributes.SingleAsync(a => a.Id == mappings[i].ProductAttributeId);
                Assert.Equal(info.Attributes[i].Name, attribute.Name, ignoreCase: true);

                var mappingId = mappings[i].Id;
                var values = await db.ProductAttributeValues.Where(v => v.ProductAttributeMappingId == mappingId)
                    .OrderBy(v => v.DisplayOrder).Select(v => v.Name).ToListAsync();
                Assert.Equal(info.Attributes[i].Options, values);
            }
        }

        // 6. Pictures: the parent is named after the product, a variant after the product and its SKU.
        var parentPicture = await db.ProductPictures.Where(m => m.ProductId == parent.Id).Join(db.Pictures, m => m.PictureId, p => p.Id, (m, p) => p).SingleAsync();
        Assert.Equal(PictureStep.SeoFilename(_parent.Name), parentPicture.SeoFilename);
        Assert.Equal(_parent.ImagePath, parentPicture.VirtualPath);

        foreach (var sku in variantSkus)
        {
            var picture = await db.ProductPictures.Where(m => m.ProductId == bySku[sku].Id).Join(db.Pictures, m => m.PictureId, p => p.Id, (m, p) => p).SingleAsync();
            Assert.Equal(PictureStep.SeoFilename(_parent.Name, sku), picture.SeoFilename);
        }
    }

    [IntegrationFact]
    public async Task Reimport_AddsNoRows()
    {
        using var scope = _services!.CreateScope();
        var importer = scope.ServiceProvider.GetRequiredService<ProductImporter>();
        var db = scope.ServiceProvider.GetRequiredService<ProductDbContext>();

        await importer.ImportAsync(_folder, Page);
        var before = await CountRowsAsync(db);

        var again = await importer.ImportAsync(_folder, Page, update: true);

        Assert.True(again.Status != ImportStatus.Failed, again.Error);
        Assert.Equal(before, await CountRowsAsync(db));
        Assert.Equal(ImportStatus.Unchanged, again.Status);
    }

    /// <summary>One number per table the importer writes: if a re-import adds a duplicate anywhere, one of them changes.</summary>
    private static async Task<int[]> CountRowsAsync(ProductDbContext db) =>
    [
        await db.Products.CountAsync(),
        await db.RelatedProducts.CountAsync(),
        await db.SpecificationAttributeOptions.CountAsync(),
        await db.ProductSpecificationAttributes.CountAsync(),
        await db.ProductAttributes.CountAsync(),
        await db.ProductAttributeMappings.CountAsync(),
        await db.ProductAttributeValues.CountAsync(),
        await db.PredefinedProductAttributeValues.CountAsync(),
        await db.Pictures.CountAsync(),
        await db.ProductPictures.CountAsync(),
    ];
}
