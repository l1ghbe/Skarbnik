using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Security;
using Xunit;

namespace Skarbnik.Api.Tests;

/// <summary>SPEC §11 identity and sessions, §3 roles; AGENTS §6 BFF cookie and anti-forgery.</summary>
public sealed class AuthTests(TestApi api) : IClassFixture<TestApi>
{
    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Theory]
    [InlineData("/api/v1/dashboard")]
    [InlineData("/api/v1/invoices")]
    [InlineData("/api/v1/fx/exposure")]
    [InlineData("/api/v1/auth/me")]
    [InlineData("/api/v1/does-not-exist")] // deny by default
    public async Task Anonymous_requests_get_401_not_a_redirect(string url)
    {
        using var session = await api.AnonymousAsync();
        using var response = await session.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Health_stays_anonymous()
    {
        using var session = await api.AnonymousAsync();
        using var response = await session.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_sets_a_hardened_session_cookie_and_me_returns_the_role()
    {
        using var session = await api.AnonymousAsync();
        using var login = await session.PostAsync("/api/v1/auth/login", new { email = TestApi.EmailByRole[Roles.Executive], password = TestApi.Password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), c => c.StartsWith("__Host-skarbnik=", StringComparison.Ordinal));
        var flags = cookie.ToLowerInvariant();
        Assert.Contains("httponly", flags, StringComparison.Ordinal);
        Assert.Contains("secure", flags, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", flags, StringComparison.Ordinal);
        Assert.Contains("path=/", flags, StringComparison.Ordinal);
        Assert.DoesNotContain("domain=", flags, StringComparison.Ordinal);
        Assert.DoesNotContain("expires=", flags, StringComparison.Ordinal); // session cookie; sliding expiry is server-side

        Assert.All(login.Headers.GetValues("Set-Cookie"), c => Assert.Contains("secure", c.ToLowerInvariant(), StringComparison.Ordinal));

        using var me = await session.GetAsync("/api/v1/auth/me");
        var body = await Json(me);
        Assert.Equal(("Executive", true, false), (body.GetProperty("role").GetString(), body.GetProperty("canWrite").GetBoolean(), body.GetProperty("isDemo").GetBoolean()));

        using var dashboard = await session.GetAsync("/api/v1/dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
    }

    [Fact]
    public async Task Demo_login_is_always_a_read_only_viewer()
    {
        using var session = await api.DemoAsync();
        using var me = await session.GetAsync("/api/v1/auth/me");

        var body = await Json(me);
        Assert.Equal(("Viewer", false, true), (body.GetProperty("role").GetString(), body.GetProperty("canWrite").GetBoolean(), body.GetProperty("isDemo").GetBoolean()));
    }

    [Fact]
    public async Task Demo_account_cannot_sign_in_with_a_password()
    {
        using var session = await api.AnonymousAsync();
        using var response = await session.PostAsync("/api/v1/auth/login", new { email = "demo@test.local", password = TestApi.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_get_the_same_answer()
    {
        using var session = await api.AnonymousAsync();
        using var wrong = await session.PostAsync("/api/v1/auth/login", new { email = TestApi.EmailByRole[Roles.Analyst], password = "not-the-password" });
        using var unknown = await session.PostAsync("/api/v1/auth/login", new { email = "nobody@test.local", password = "not-the-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal((await Json(wrong)).GetProperty("detail").GetString(), (await Json(unknown)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Five_failures_lock_the_account_even_for_the_right_password()
    {
        using var session = await api.AnonymousAsync();
        var email = TestApi.EmailByRole[Roles.Viewer];
        for (var i = 0; i < 5; i++)
        {
            using var failed = await session.PostAsync("/api/v1/auth/login", new { email, password = "not-the-password" });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        using var locked = await session.PostAsync("/api/v1/auth/login", new { email, password = TestApi.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
    }

    [Fact]
    public async Task Writes_without_the_antiforgery_header_are_rejected()
    {
        using var session = await api.AnonymousAsync();
        using var response = await session.PostAsync(
            "/api/v1/auth/login", new { email = TestApi.EmailByRole[Roles.Executive], password = TestApi.Password }, withAntiforgery: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        using var session = await api.SignInAsync(Roles.Analyst);
        using var logout = await session.PostAsync("/api/v1/auth/logout", new { });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        using var me = await session.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    /// <summary>
    /// Role × policy matrix (SPEC §3, §14). Writes arrive in steps 2.2 and 2.5; their endpoints only name these
    /// policies, so this table is what decides who gets 403.
    /// </summary>
    [Theory]
    [InlineData(Policies.RiskRead, "Executive,Analyst,Viewer")]
    [InlineData(Policies.AlertsAcknowledge, "Executive,Analyst")]
    [InlineData(Policies.LimitsManage, "Executive")]
    [InlineData(Policies.Import, "Executive")]
    public async Task Each_role_gets_exactly_its_permissions(string policy, string allowed)
    {
        _ = api.Server;
        var authorization = api.Services.GetRequiredService<IAuthorizationService>();
        var allowedRoles = allowed.Split(',');

        foreach (var role in Roles.All)
        {
            var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], authenticationType: "test"));
            var result = await authorization.AuthorizeAsync(user, policy);
            Assert.True(result.Succeeded == allowedRoles.Contains(role), $"{role} on {policy}: expected {(allowedRoles.Contains(role) ? "allow" : "deny")}");
        }

        var anonymous = await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), policy);
        Assert.False(anonymous.Succeeded);
    }
    /// <summary>
    /// A session that ends (idle timeout) leaves the old user's XSRF-TOKEN behind, and anti-forgery tokens are bound
    /// to the user. The login page asks <c>/me</c> first, so its 401 hands out an anonymous token for the next sign-in.
    /// </summary>
    [Fact]
    public async Task After_the_session_expires_me_issues_a_fresh_token_so_signing_in_again_works()
    {
        using var demo = await api.DemoAsync();
        var staleToken = demo.Xsrf!;
        // The browser after the session cookie is gone: only the anti-forgery cookie and the old readable token remain.
        var cookies = demo.CookieHeader.Split("; ").Where(c => !c.StartsWith("__Host-skarbnik=", StringComparison.Ordinal)).ToDictionary(
            c => c[..c.IndexOf('=', StringComparison.Ordinal)], c => c[(c.IndexOf('=', StringComparison.Ordinal) + 1)..], StringComparer.Ordinal);
        using var browser = api.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = false });

        async Task<HttpResponseMessage> Send(HttpMethod method, string url, string? token)
        {
            using var request = new HttpRequestMessage(method, new Uri(url, UriKind.Relative));
            request.Headers.Add("Cookie", string.Join("; ", cookies.Select(c => $"{c.Key}={c.Value}")));
            if (token is not null)
            {
                request.Headers.Add(AntiforgeryExtensions.HeaderName, token);
                request.Content = System.Net.Http.Json.JsonContent.Create(new { });
            }
            var response = await browser.SendAsync(request, TestContext.Current.CancellationToken);
            foreach (var set in response.Headers.TryGetValues("Set-Cookie", out var all) ? all : [])
            {
                var pair = set.Split(';')[0];
                cookies[pair[..pair.IndexOf('=', StringComparison.Ordinal)]] = pair[(pair.IndexOf('=', StringComparison.Ordinal) + 1)..];
            }
            return response;
        }

        using (var stale = await Send(HttpMethod.Post, "/api/v1/auth/demo", staleToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, stale.StatusCode); // the bug: the old user's token is refused
        }

        using (var me = await Send(HttpMethod.Get, "/api/v1/auth/me", null))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
            var body = await me.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain("email", body, StringComparison.OrdinalIgnoreCase); // still nothing about any user
            Assert.DoesNotContain("role", body, StringComparison.OrdinalIgnoreCase);
        }
        var fresh = Uri.UnescapeDataString(cookies[AntiforgeryExtensions.RequestTokenCookie]);
        Assert.NotEqual(staleToken, fresh);

        using var signIn = await Send(HttpMethod.Post, "/api/v1/auth/demo", fresh);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
    }
}
