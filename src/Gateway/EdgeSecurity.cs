using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Skarbnik.Gateway;

/// <summary>Security headers, rate limits and request size limits for every response the gateway gives (SPEC §11, step 3.2).</summary>
public static class EdgeSecurity
{
    public const string SignInPolicy = "sign-in";

    /// <summary>
    /// Scripts, connections, fonts and images only from our own origin; no plugins, no framing, no base-tag tricks.
    /// <c>style-src 'unsafe-inline'</c> is a deliberate exception: AG Grid's theming API and Radix inject styles at runtime.
    /// Injected CSS cannot run code, and scripts stay strictly <c>'self'</c>, which is what stops XSS (AGENTS §6).
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; " +
        "connect-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    public const string PermissionsPolicy =
        "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=(), interest-cohort=()";

    // The session cookie's name in strict (TLS) and local plain-HTTP mode; see AuthTransport in the API.
    private static readonly string[] SessionCookies = ["__Host-skarbnik", "skarbnik"];

    public static IServiceCollection AddEdgeSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EdgeOptions>(configuration.GetSection("Edge"));
        // In production Caddy terminates TLS in front of the gateway (ADR-002); limits must count the browser's address,
        // not Caddy's. Only private-network peers are trusted to say who the client is.
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
            foreach (var network in new[] { "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "127.0.0.0/8", "::1/128" })
            {
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
        services.AddHsts(o =>
        {
            o.MaxAge = TimeSpan.FromDays(365);
            o.IncludeSubDomains = true;
        });

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = (context, _) =>
            {
                context.HttpContext.Response.Headers.RetryAfter = "60";
                return ValueTask.CompletedTask;
            };

            // Every request counts against its IP and, when signed in, against its session.
            o.GlobalLimiter = PartitionedRateLimiter.CreateChained(
                PartitionedRateLimiter.Create<HttpContext, string>(http => RateLimitPartition.GetFixedWindowLimiter(
                    ClientIp(http), _ => Window(Limits(http).PerIpPerMinute))),
                PartitionedRateLimiter.Create<HttpContext, string>(http => SessionKey(http) is { } session
                    ? RateLimitPartition.GetFixedWindowLimiter(session, _ => Window(Limits(http).PerSessionPerMinute))
                    : RateLimitPartition.GetNoLimiter("anonymous")));

            // Sign-in is stricter. Per account the API locks a user out after 5 wrong passwords (Identity lockout);
            // the gateway cannot see the email, so here the limit is per IP.
            o.AddPolicy(SignInPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
                ClientIp(http), _ => Window(Limits(http).SignInPerMinute)));
        });
        return services;
    }

    public static WebApplication UseEdgeSecurity(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.Use(async (http, next) =>
        {
            var headers = http.Response.Headers;
            headers.ContentSecurityPolicy = ContentSecurityPolicy;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Permissions-Policy"] = PermissionsPolicy;
            headers["Cross-Origin-Opener-Policy"] = "same-origin";
            headers.XFrameOptions = "DENY"; // frame-ancestors for browsers that predate CSP 2
            // Proxied answers carry the upstream's headers; drop any product banner just before the response starts.
            http.Response.OnStarting(() =>
            {
                http.Response.Headers.Remove("Server");
                return Task.CompletedTask;
            });

            // Too large: refuse before reading it. Bodies without a length (chunked) are capped by the server feature.
            var max = http.RequestServices.GetRequiredService<IOptions<EdgeOptions>>().Value.MaxRequestBodyBytes;
            if (http.Request.ContentLength > max)
            {
                http.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
                return;
            }
            if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } size)
            {
                size.MaxRequestBodySize = max;
            }

            await next(http);
        });

        // HTTPS only (the local stack and CI run plain HTTP, where browsers ignore HSTS anyway; UseHsts skips it there).
        app.UseHsts();
        app.UseRateLimiter();
        return app;
    }

    private static EdgeOptions Limits(HttpContext http) => http.RequestServices.GetRequiredService<IOptions<EdgeOptions>>().Value;

    private static FixedWindowRateLimiterOptions Window(int permits) => new()
    {
        PermitLimit = permits,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true,
    };

    private static string ClientIp(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } ip ? ip.ToString() : IPAddress.None.ToString();

    /// <summary>A hash of the session cookie: tells sessions apart without decrypting (or keeping) the cookie itself.</summary>
    private static string? SessionKey(HttpContext http)
    {
        foreach (var name in SessionCookies)
        {
            if (http.Request.Cookies.TryGetValue(name, out var value) && value.Length > 0)
            {
                return "session:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)), 0, 16).ToLower(CultureInfo.InvariantCulture);
            }
        }
        return null;
    }
}
