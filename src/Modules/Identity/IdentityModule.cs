using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;
using Skarbnik.Identity.Domain;
using Skarbnik.Identity.Infrastructure;
using Skarbnik.Identity.Infrastructure.Persistence;

namespace Skarbnik.Identity;

/// <summary>
/// Identity module: users, roles and BFF cookie sign-in (SPEC §11, AGENTS §6). The browser only ever holds an
/// HttpOnly cookie; no token is readable by JavaScript except the anti-forgery request token.
/// </summary>
public static class IdentityModule
{
    public const string AuthCookie = "__Host-skarbnik";
    public const string AntiforgeryCookie = "__Host-skarbnik-af";

    /// <summary>
    /// Configuration key for running without TLS (local compose stack, CI). Default false. Production terminates TLS
    /// at Caddy (ADR-002) and the API sees HTTPS through X-Forwarded-Proto, so it never needs this.
    /// </summary>
    public const string AllowInsecureHttpKey = "Auth:AllowInsecureHttp";
    public static readonly TimeSpan SessionIdleTimeout = TimeSpan.FromMinutes(20);

    /// <summary>
    /// Length over composition rules (NIST SP 800-63B): at least 12 characters, no forced digits or symbols,
    /// which mostly produce predictable patterns like "Password1!". Shared with the migrator's account seeding.
    /// </summary>
    public static void ConfigurePasswords(PasswordOptions password)
    {
        password.RequiredLength = 12;
        password.RequireDigit = false;
        password.RequireLowercase = false;
        password.RequireUppercase = false;
        password.RequireNonAlphanumeric = false;
        password.RequiredUniqueChars = 4;
    }

    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services, string connectionString, bool allowInsecureHttp = false)
    {
        var transport = new AuthTransport(allowInsecureHttp);
        services.AddSingleton(transport);

        services.AddDbContext<SkarbnikIdentityDbContext>(o => SkarbnikIdentityDbContext.Configure(o, connectionString));

        services
            .AddIdentityCore<SkarbnikUser>(o =>
            {
                ConfigurePasswords(o.Password);
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<SkarbnikIdentityDbContext>()
            .AddSignInManager()
            .AddClaimsPrincipalFactory<ClaimsFactory>();

        services
            .AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies(cookies => cookies.ApplicationCookie!.Configure(o =>
            {
                o.Cookie.Name = transport.CookieName(AuthCookie);
                o.Cookie.HttpOnly = true;
                o.Cookie.SecurePolicy = transport.SecurePolicy;
                o.Cookie.SameSite = SameSiteMode.Strict;
                o.ExpireTimeSpan = SessionIdleTimeout;
                o.SlidingExpiration = true;
                // An API answers with status codes; the SPA decides where to send the user.
                o.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            }));

        // A changed password or a lock-out ends existing sessions within this interval.
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

        services.AddDataProtection()
            .SetApplicationName("Skarbnik")
            .PersistKeysToDbContext<SkarbnikIdentityDbContext>();

        services.AddAntiforgery(o =>
        {
            o.HeaderName = AntiforgeryExtensions.HeaderName;
            o.Cookie.Name = transport.CookieName(AntiforgeryCookie);
            o.Cookie.SecurePolicy = transport.SecurePolicy;
            o.Cookie.SameSite = SameSiteMode.Strict;
        });

        services.AddHttpContextAccessor();
        services.TryAddScoped<TenantOverride>();
        services.AddScoped<ITenantContext, ClaimsTenantContext>();
        return services;
    }
}

/// <summary>
/// How cookies travel. Strict (default): every cookie is Secure and "__Host-" prefixed, and anti-forgery refuses plain
/// HTTP. With <see cref="AllowInsecureHttp"/> (local stack and CI only, which have no TLS) cookies are Secure only on
/// HTTPS requests and drop the "__Host-" prefix, which browsers reject on non-Secure cookies.
/// </summary>
public sealed record AuthTransport(bool AllowInsecureHttp)
{
    public CookieSecurePolicy SecurePolicy => AllowInsecureHttp ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;

    public string CookieName(string name) => AllowInsecureHttp ? name.Replace("__Host-", string.Empty, StringComparison.Ordinal) : name;

    public bool IsSecure(HttpRequest request) => !AllowInsecureHttp || request.IsHttps;
}
