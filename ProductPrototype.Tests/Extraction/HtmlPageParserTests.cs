using ProductPrototype.DbAccess.Extraction;

namespace ProductPrototype.Tests.Extraction;

/// <summary>The parser only reads HTML text, so these tests need no database.</summary>
public class HtmlPageParserTests
{
    private const string Page = "Classic-Style-Park-Bench-with-Perforated-Pattern-Steel.htm";

    private readonly HtmlPageParser _parser = new(TestPaths.LoadConfig());

    private HtmlDoc LoadPage() => _parser.Load(TestPaths.ReadPage(Page), Page);

    [Fact]
    public void ParseParent_ReadsNameAndMainImage()
    {
        var parent = _parser.ParseParent(LoadPage());

        Assert.Equal("Park Bench with Perforated Pattern Steel", parent.Name);
        Assert.Equal("/Images/940S-P6-001-M.jpg", parent.ImagePath);
    }

    [Fact]
    public void ParseGroups_ReturnsOneGroupPerLengthHeader()
    {
        var groups = _parser.ParseGroups(LoadPage());

        Assert.Equal(4, groups.Count);
        Assert.Equal("Park Bench with Perforated Pattern Steel | 6' Length", groups[0].Header);
    }

    [Fact]
    public void ParseVariants_SeparatesBenchVariantsFromAssociatedCovers()
    {
        var doc = LoadPage();
        var parent = _parser.ParseParent(doc);

        var variants = _parser.ParseVariants(doc, parent.Name);

        var benches = variants.Where(v => !v.IsAssociated).Select(v => v.Sku).ToList();
        Assert.Contains("940P-P6", benches);
        Assert.Contains("940S-P6", benches);
        Assert.DoesNotContain("CVR-238", benches);   // "Optional Covers" is an associated product, not a variant
        Assert.Contains(variants, v => v.Sku == "CVR-238" && v.IsAssociated);
    }
}
