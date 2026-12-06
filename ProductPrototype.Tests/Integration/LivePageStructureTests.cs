using ProductPrototype.DbAccess.Extraction;

namespace ProductPrototype.Tests.Integration;

/// <summary>A test that downloads a public page. Skipped unless PRODUCT_TEST_PAGE_URL is set.</summary>
public sealed class LiveUrlFactAttribute : FactAttribute
{
    public const string Variable = "PRODUCT_TEST_PAGE_URL";

    public LiveUrlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"Set {Variable} to the URL of a product page to check it (e.g. https://www.example.com/products/park-bench).";
    }
}

/// <summary>
/// Does a live product page still use the tags and class names the extractor looks for?
/// Run:  set PRODUCT_TEST_PAGE_URL=https://www.example.com/products/park-bench
///       dotnet test --filter "FullyQualifiedName~LivePageStructureTests"
/// The page's host is allowed for this test only; the app's AllowedPageHosts list is not touched.
/// </summary>
[Trait("Category", "Integration")]
public class LivePageStructureTests
{
    [LiveUrlFact]
    public async Task PublicPage_UsesTheExpectedTags()
    {
        var url = Environment.GetEnvironmentVariable(LiveUrlFactAttribute.Variable)!;

        var config = TestPaths.LoadConfig();
        config.AllowedPageHosts = [new Uri(url).Host];
        using var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };

        var (html, source) = await new PageLoader(config, http).LoadUrlAsync(url, default);
        var report = new PageStructureCheck(config).Check(new HtmlPageParser(config).Load(html, source));

        Assert.True(report.IsValid, report.Describe());
    }
}
