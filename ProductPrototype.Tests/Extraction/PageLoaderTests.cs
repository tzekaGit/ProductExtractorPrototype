using System.Net;
using System.Text;
using ProductPrototype.DbAccess.Extraction;

namespace ProductPrototype.Tests.Extraction;

/// <summary>The URL loader with a fake HTTP answer: no network is used.</summary>
public class PageLoaderTests
{
    private sealed class FakeHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(response);
        }
    }

    private static (PageLoader Loader, FakeHandler Handler) Create(HttpResponseMessage response, params string[] allowedHosts)
    {
        var config = TestPaths.LoadConfig();
        config.AllowedPageHosts = [.. allowedHosts];
        var handler = new FakeHandler(response);
        return (new PageLoader(config, new HttpClient(handler)), handler);
    }

    private static HttpResponseMessage Html(string body, string mediaType = "text/html") =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) };

    [Theory]
    [InlineData("https://www.example.com/a-page", true)]
    [InlineData("http://www.example.com/a-page", true)]
    [InlineData("Classic-Style-Park-Bench.htm", false)]
    [InlineData("ftp://www.example.com/a-page", false)]
    [InlineData(@"C:\pages\a-page.htm", false)]
    public void IsUrl_AcceptsOnlyHttpAndHttps(string page, bool expected) =>
        Assert.Equal(expected, PageLoader.IsUrl(page));

    [Fact]
    public async Task LoadUrl_ReturnsTheHtmlAndTheLastPartOfThePath()
    {
        var (loader, _) = Create(Html("<html>hello</html>"), "www.example.com");

        var (html, source) = await loader.LoadUrlAsync("https://www.example.com/products/park-bench", default);

        Assert.Equal("<html>hello</html>", html);
        Assert.Equal("park-bench", source);
    }

    [Fact]
    public async Task LoadUrl_RefusesAHostThatIsNotListed_WithoutSendingARequest()
    {
        var (loader, handler) = Create(Html("<html/>"), "www.example.com");

        await Assert.ThrowsAsync<InvalidOperationException>(() => loader.LoadUrlAsync("https://intranet.local/admin", default));

        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task LoadUrl_RefusesEveryHost_WhenTheListIsEmpty()
    {
        var (loader, _) = Create(Html("<html/>"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => loader.LoadUrlAsync("https://www.example.com/a-page", default));
    }

    [Fact]
    public async Task LoadUrl_DoesNotFollowARedirect()
    {
        var (loader, _) = Create(new HttpResponseMessage(HttpStatusCode.Found), "www.example.com");

        var ex = await Assert.ThrowsAsync<InvalidDataException>(() => loader.LoadUrlAsync("https://www.example.com/a-page", default));

        Assert.Contains("redirect", ex.Message);
    }

    [Fact]
    public async Task LoadUrl_RefusesAnAnswerThatIsNotHtml()
    {
        var (loader, _) = Create(Html("{}", "application/json"), "www.example.com");

        await Assert.ThrowsAsync<InvalidDataException>(() => loader.LoadUrlAsync("https://www.example.com/a-page", default));
    }
}
