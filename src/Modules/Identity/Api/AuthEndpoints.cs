using System.Security.Claims;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Security;
using Skarbnik.Identity.Domain;

namespace Skarbnik.Identity.Api;

public sealed record LoginRequest(string Email, string Password);

/// <summary>The signed-in user as the SPA needs it; <see cref="CanWrite"/> only hides buttons — the server decides.</summary>
public sealed record MeResponse(Guid Id, string Email, string DisplayName, string Role, bool CanWrite, bool IsDemo);

/// <summary>BFF sign-in endpoints (SPEC §9: <c>/auth/login</c>, <c>/logout</c>, <c>/me</c>).</summary>
public static class AuthEndpoints
{
    private const string InvalidCredentials = "Invalid email or password.";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/v1/auth").WithTags("Auth");

        auth.MapGet("/antiforgery", IssueAntiforgeryToken).AllowAnonymous().WithName("GetAntiforgeryToken")
            .WithSummary("Sets the XSRF-TOKEN cookie whose value must be sent in the X-XSRF-TOKEN header on writes.");
        auth.MapPost("/login", Login).AllowAnonymous().RequireAntiforgeryToken().WithName("Login")
            .WithSummary("Signs in with email and password; sets the HttpOnly session cookie.");
        auth.MapPost("/demo", DemoLogin).AllowAnonymous().RequireAntiforgeryToken().WithName("DemoLogin")
            .WithSummary("Signs in as the public read-only demo Viewer.");
        auth.MapPost("/logout", Logout).RequireAuthorization().RequireAntiforgeryToken().WithName("Logout");
        // Anonymous is let through only to answer 401 with a fresh anti-forgery token (see Me); the policy is checked inside.
        auth.MapGet("/me", Me).AllowAnonymous().WithName("GetMe")
            .WithSummary("The signed-in user. Anonymous callers get 401 and a fresh XSRF-TOKEN for the next sign-in.");
        return app;
    }

    internal static NoContent IssueAntiforgeryToken(HttpContext http, IAntiforgery antiforgery)
    {
        IssueTokens(http, antiforgery);
        return TypedResults.NoContent();
    }

    internal static async Task<Results<Ok<MeResponse>, ValidationProblem, ProblemHttpResult>> Login(
        LoginRequest request, HttpContext http, SignInManager<SkarbnikUser> signIn, IAntiforgery antiforgery)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 256
            || string.IsNullOrEmpty(request.Password) || request.Password.Length > 256)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["credentials"] = ["Email and password are required (at most 256 characters each)."],
            });
        }

        var user = await signIn.UserManager.FindByEmailAsync(request.Email);
        // One answer for unknown user, wrong password, demo account and lock-out: no account enumeration.
        if (user is null || user.IsDemo)
        {
            return Unauthorized();
        }

        var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: true);
        if (!result.Succeeded)
        {
            return Unauthorized();
        }

        return TypedResults.Ok(await SignedIn(http, signIn, antiforgery, user));
    }

    internal static async Task<Results<Ok<MeResponse>, ProblemHttpResult>> DemoLogin(
        HttpContext http, SignInManager<SkarbnikUser> signIn, IAntiforgery antiforgery)
    {
        var demo = await signIn.UserManager.Users.SingleOrDefaultAsync(u => u.IsDemo, http.RequestAborted);
        // AGENTS §6: demo accounts never get write access — refuse anything but a pure Viewer.
        if (demo is null || await signIn.UserManager.GetRolesAsync(demo) is not [Roles.Viewer])
        {
            return TypedResults.Problem("The demo account is not available.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        await signIn.SignInAsync(demo, isPersistent: false);
        return TypedResults.Ok(await SignedIn(http, signIn, antiforgery, demo));
    }

    internal static async Task<NoContent> Logout(HttpContext http, SignInManager<SkarbnikUser> signIn, IAntiforgery antiforgery)
    {
        await signIn.SignOutAsync();
        http.User = new ClaimsPrincipal(new ClaimsIdentity());
        IssueTokens(http, antiforgery);
        return TypedResults.NoContent();
    }

    /// <summary>
    /// When a session ends (idle timeout) the browser keeps the old user's XSRF-TOKEN, and anti-forgery tokens are bound
    /// to the user, so the next sign-in would be refused. The login page asks <c>/me</c> first: for an anonymous caller
    /// this answers 401 as before, together with an anonymous token pair.
    /// </summary>
    internal static async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult, ForbidHttpResult>> Me(
        HttpContext http, IAuthorizationService authorization, UserManager<SkarbnikUser> users, IAntiforgery antiforgery)
    {
        if (http.User.Identity?.IsAuthenticated != true)
        {
            IssueTokens(http, antiforgery);
            return TypedResults.Unauthorized();
        }

        if (!(await authorization.AuthorizeAsync(http.User, Policies.RiskRead)).Succeeded)
        {
            return TypedResults.Forbid();
        }

        var user = await users.GetUserAsync(http.User);
        return user is null ? TypedResults.Unauthorized() : TypedResults.Ok(await ToMe(users, user));
    }

    /// <summary>Anti-forgery tokens are bound to the user, so a new pair is issued whenever the user changes.</summary>
    private static async Task<MeResponse> SignedIn(
        HttpContext http, SignInManager<SkarbnikUser> signIn, IAntiforgery antiforgery, SkarbnikUser user)
    {
        http.User = await signIn.CreateUserPrincipalAsync(user);
        IssueTokens(http, antiforgery);
        return await ToMe(signIn.UserManager, user);
    }

    private static void IssueTokens(HttpContext http, IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(http);
        http.Response.Cookies.Append(AntiforgeryExtensions.RequestTokenCookie, tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false, // the SPA must read it to echo it in the header
            Secure = http.RequestServices.GetRequiredService<AuthTransport>().IsSecure(http.Request),
            SameSite = SameSiteMode.Strict,
            Path = "/",
        });
    }

    private static async Task<MeResponse> ToMe(UserManager<SkarbnikUser> users, SkarbnikUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var role = Roles.All.FirstOrDefault(roles.Contains) ?? Roles.Viewer;
        return new MeResponse(user.Id, user.Email ?? string.Empty, user.DisplayName, role,
            CanWrite: Roles.Writers.Contains(role) && !user.IsDemo, user.IsDemo);
    }

    private static ProblemHttpResult Unauthorized() =>
        TypedResults.Problem(InvalidCredentials, statusCode: StatusCodes.Status401Unauthorized);
}
