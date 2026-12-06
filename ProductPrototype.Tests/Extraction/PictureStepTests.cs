using Microsoft.EntityFrameworkCore;
using ProductPrototype.DbAccess.Data;
using ProductPrototype.DbAccess.Data.Models;
using ProductPrototype.DbAccess.Extraction.Steps;

namespace ProductPrototype.Tests.Extraction;

public class PictureStepTests
{
    // ---- naming: pure functions, no database ----

    [Theory]
    [InlineData("Park Bench | 6' Length", "park-bench-6-length")]
    [InlineData("  Park   Bench  ", "park-bench")]
    [InlineData("940P-V6", "940p-v6")]
    public void Slug_KeepsLowerCaseLettersAndDigitsWithSingleDashes(string text, string expected) =>
        Assert.Equal(expected, PictureStep.Slug(text));

    [Fact]
    public void SeoFilename_AddsTheSkuForAVariantOnly()
    {
        const string name = "Park Bench with Diamond Pattern Steel";

        Assert.Equal("park-bench-with-diamond-pattern-steel", PictureStep.SeoFilename(name));
        Assert.Equal("park-bench-with-diamond-pattern-steel-940p-v6", PictureStep.SeoFilename(name, "940P-V6"));
    }

    // ---- records: EF Core in-memory database (it does not enforce foreign keys or SQL Server column types) ----

    private static ProductDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())   // a fresh, empty database for every test
            .Options;
        return new ProductDbContext(options);
    }

    [Fact]
    public async Task Run_CreatesPicturesAndMappings_ThenSecondRunChangesNothing()
    {
        await using var db = NewDb();
        var parent = new Product { Name = "Park Bench" };
        var variant = new Product { Name = "Park Bench 940P-V6" };
        db.Products.AddRange(parent, variant);
        await db.SaveChangesAsync();

        var targets = new List<(Product, string)>
        {
            (parent, PictureStep.SeoFilename("Park Bench")),
            (variant, PictureStep.SeoFilename("Park Bench", "940P-V6")),
        };
        var step = new PictureStep(db);

        var (firstChanged, firstWarning) = await step.RunAsync(targets, "/Images/940S-P6-001-M.jpg", default);
        var (secondChanged, _) = await step.RunAsync(targets, "/Images/940S-P6-001-M.jpg", default);

        Assert.True(firstChanged);
        Assert.Null(firstWarning);
        Assert.False(secondChanged);
        Assert.Equal(2, await db.Pictures.CountAsync());
        Assert.Equal(2, await db.ProductPictures.CountAsync());

        var picture = await db.Pictures.SingleAsync(p => p.SeoFilename == "park-bench-940p-v6");
        Assert.Equal("image/jpeg", picture.MimeType);
        Assert.Equal("/Images/940S-P6-001-M.jpg", picture.VirtualPath);
    }

    [Fact]
    public async Task Run_SkipsAndWarns_WhenTheFileIsNotAnImage()
    {
        await using var db = NewDb();
        var parent = new Product { Name = "Park Bench" };
        db.Products.Add(parent);
        await db.SaveChangesAsync();

        var (changed, warning) = await new PictureStep(db).RunAsync([(parent, "park-bench")], "/Images/spec-sheet.pdf", default);

        Assert.False(changed);
        Assert.NotNull(warning);
        Assert.Empty(db.Pictures);
    }
}
