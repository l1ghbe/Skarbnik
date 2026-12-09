using System.Net;
using Microsoft.AspNetCore.Hosting;
using Skarbnik.Identity;
using Xunit;

namespace Skarbnik.Api.Tests;

/// <summary>The API host in the local/CI mode without TLS (<c>Auth:AllowInsecureHttp</c>), reached over plain HTTP.</summary>
public sealed class InsecureHttpApi : TestApi
{
    protected override Uri BaseAddress => new("http://localhost");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting(IdentityModule.AllowInsecureHttpKey, "true");
    }
}

/// <summary>The compose stack and CI have no TLS; production keeps the strict default (see <see cref="AuthTests"/>).</summary>
public sealed class InsecureHttpTests(InsecureHttpApi api) : IClassFixture<InsecureHttpApi>
{
    [Fact]
    public async Task Plain_http_sign_in_works_with_unprefixed_non_secure_cookies()
    {
        using var session = await api.DemoAsync();

        using var me = await session.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.NotNull(session.Xsrf);
    }

    [Fact]
    public async Task Cookies_drop_the_host_prefix_and_secure_flag_only_in_this_mode()
    {
        using var session = await api.AnonymousAsync();
        using var response = await session.PostAsync("/api/v1/auth/demo", new { });

        var cookies = response.Headers.GetValues("Set-Cookie").ToList();
        Assert.Contains(cookies, c => c.StartsWith("skarbnik=", StringComparison.Ordinal));
        Assert.DoesNotContain(cookies, c => c.StartsWith("__Host-", StringComparison.Ordinal));
        Assert.All(cookies, c => Assert.DoesNotContain("secure", c.ToLowerInvariant(), StringComparison.Ordinal));
        Assert.All(cookies.Where(c => c.StartsWith("skarbnik=", StringComparison.Ordinal)),
            c => Assert.Contains("httponly", c.ToLowerInvariant(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task Writes_still_need_the_antiforgery_header()
    {
        using var session = await api.AnonymousAsync();
        using var response = await session.PostAsync("/api/v1/auth/demo", new { }, withAntiforgery: false);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
