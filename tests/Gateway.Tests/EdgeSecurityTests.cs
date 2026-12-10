using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Skarbnik.Gateway.Tests;

/// <summary>
/// The gateway with the built SPA replaced by a one-file web root and the API cluster pointed at a closed port:
/// what is tested here happens at the edge, before a request would reach the API (SPEC §11, step 3.2).
/// </summary>
public sealed class GatewayFactory : WebApplicationFactory<Program>
{
    private readonly string _webRoot = Directory.CreateTempSubdirectory("skarbnik-gateway-").FullName;

    public GatewayFactory() => File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><div id=\"root\"></div>");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseWebRoot(_webRoot);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ReverseProxy:Clusters:api:Destinations:api:Address"] = "http://127.0.0.1:9/", // nothing listens: 502
            ["Edge:SignInPerMinute"] = "3",
            ["Edge:PerSessionPerMinute"] = "5",
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Directory.Delete(_webRoot, recursive: true);
    }
}

public sealed class EdgeSecurityTests(GatewayFactory gateway) : IClassFixture<GatewayFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/")]                    // the SPA
    [InlineData("/invoices")]            // a client-side route (fallback to index.html)
    [InlineData("/api/v1/dashboard")]    // proxied (502 here: the API is not running)
    [InlineData("/missing.js")]
    public async Task Every_response_carries_the_security_headers(string path)
    {
        using var client = gateway.CreateClient();
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        var csp = Single(response, "Content-Security-Policy");
        Assert.Contains("script-src 'self';", csp, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("object-src 'none'", csp, StringComparison.Ordinal);
        Assert.Equal("nosniff", Single(response, "X-Content-Type-Options"));
        Assert.Equal("no-referrer", Single(response, "Referrer-Policy"));
        Assert.Contains("camera=()", Single(response, "Permissions-Policy"), StringComparison.Ordinal);
        Assert.Equal("DENY", Single(response, "X-Frame-Options"));
        Assert.False(response.Headers.Contains("Server"));
    }

    [Fact]
    public async Task Every_request_starts_its_own_trace_and_says_which()
    {
        const string browserTrace = "4bf92f3577b34da6a3ce929d0e0e4736";
        using var client = gateway.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.Add("traceparent", $"00-{browserTrace}-00f067aa0ba902b7-01");

        using var response = await client.SendAsync(request, Ct);

        // The trace id becomes the audit correlation id, so a client must not be able to choose it.
        var parts = Single(response, "traceresponse").Split('-');
        Assert.Equal(4, parts.Length);
        Assert.Matches("^[0-9a-f]{32}$", parts[1]);
        Assert.NotEqual(browserTrace, parts[1]);
    }

    [Fact]
    public async Task Scripts_are_never_allowed_inline()
    {
        using var client = gateway.CreateClient();
        using var response = await client.GetAsync(new Uri("/", UriKind.Relative), Ct);
        var scriptSrc = Single(response, "Content-Security-Policy").Split(';').Select(d => d.Trim()).Single(d => d.StartsWith("script-src", StringComparison.Ordinal));

        Assert.Equal("script-src 'self'", scriptSrc);
    }

    [Fact]
    public async Task Sign_in_is_rate_limited_per_address_with_retry_after()
    {
        using var client = gateway.CreateClient();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
        {
            using var response = await client.PostAsync(new Uri("/api/v1/auth/demo", UriKind.Relative), new StringContent("{}"), Ct);
            codes.Add(response.StatusCode);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                Assert.Equal("60", Single(response, "Retry-After"));
            }
        }

        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, codes.Take(3)); // the limit is 3 per minute in this test
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[3]);
    }

    [Fact]
    public async Task Reading_pages_does_not_count_against_sign_in()
    {
        using var client = gateway.CreateClient();
        for (var i = 0; i < 6; i++)
        {
            using var page = await client.GetAsync(new Uri("/", UriKind.Relative), Ct);
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        }
    }

    [Fact]
    public async Task A_session_is_limited_on_its_own()
    {
        using var client = gateway.CreateClient();
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
            request.Headers.Add("Cookie", "__Host-skarbnik=session-under-test");
            using var response = await client.SendAsync(request, Ct);
            codes.Add(response.StatusCode);
        }

        Assert.All(codes.Take(5), c => Assert.Equal(HttpStatusCode.OK, c)); // 5 per minute in this test
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[5]);
    }

    [Fact]
    public async Task Bodies_over_one_megabyte_are_refused_before_the_api()
    {
        using var client = gateway.CreateClient();
        using var body = new ByteArrayContent(new byte[(1024 * 1024) + 1]);
        using var response = await client.PostAsync(new Uri("/api/v1/alerts/x/acknowledge", UriKind.Relative), body, Ct);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    private static string Single(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values)
            ? Assert.Single(values)
            : throw new Xunit.Sdk.XunitException($"Missing header {name}");
}
