using ProductPrototype.DbAccess.Extraction;

namespace ProductPrototype.Tests.Extraction;

/// <summary>Do the saved pages use the tags and class names that extraction.json looks for? No database, no network.</summary>
public class PageStructureTests
{
    private const string Fragment = "E-Series-Steel-Picnic-Table-Round_Extracted.htm";   // an already-extracted piece, not a full page

    private readonly ExtractionConfig _config = TestPaths.LoadConfig();

    /// <summary>Every saved page in TestData except the extracted fragment.</summary>
    public static IEnumerable<object[]> FullPages =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "TestData"), "*.htm")
            .Select(f => Path.GetFileName(f)!)
            .Where(n => !n.Equals(Fragment, StringComparison.OrdinalIgnoreCase))
            .Select(n => new object[] { n });

    private PageCheckReport Check(string html, string source) =>
        new PageStructureCheck(_config).Check(new HtmlPageParser(_config).Load(html, source));

    [Theory]
    [MemberData(nameof(FullPages))]
    public void SavedPage_UsesTheExpectedTags(string file)
    {
        var report = Check(TestPaths.ReadPage(file), file);

        Assert.True(report.IsValid, report.Describe());
    }

    [Theory]
    [MemberData(nameof(FullPages))]
    public void SavedPage_HasAMainImage(string file)
    {
        var doc = new HtmlPageParser(_config).Load(TestPaths.ReadPage(file), file);

        Assert.NotNull(new HtmlPageParser(_config).ParseParent(doc).ImagePath);
    }

    [Fact]
    public void ExtractedFragment_IsRejected_AndTheReportNamesWhatIsMissing()
    {
        var report = Check(TestPaths.ReadPage(Fragment), Fragment);

        Assert.False(report.IsValid);
        Assert.Contains(report.Missing, i => i.Name == "GroupHeaders");
        Assert.Contains(report.Missing, i => i.Name == "VariantTables > VariantSku");
    }

    [Fact]
    public void RenamedClass_IsDetected()
    {
        // The site renames the title's class: the XPath //div[@class='productHeaderTitle']/h1 finds nothing any more.
        var html = TestPaths.ReadPage("Classic-Style-Park-Bench-with-Perforated-Pattern-Steel.htm")
            .Replace("productHeaderTitle", "productTitleNew");

        var report = Check(html, "renamed.htm");

        Assert.False(report.IsValid);
        Assert.Equal(["ProductTitle"], report.Missing.Select(i => i.Name));
        Assert.Contains("//div[@class='productHeaderTitle']/h1", report.Describe());   // the message shows what to fix
    }
}
