using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Skarbnik.Core.Security;

/// <summary>Marks an endpoint whose requests must carry a valid anti-forgery token (checked by an architecture test).</summary>
public sealed class RequiresAntiforgeryToken;

/// <summary>
/// SPEC §11 / AGENTS §6: anti-forgery on all state-changing requests. The SPA reads the request token from the
/// readable <c>XSRF-TOKEN</c> cookie and echoes it in the <c>X-XSRF-TOKEN</c> header; the server compares it with
/// its HttpOnly anti-forgery cookie. A cross-site page can make the browser send cookies, but cannot read them
/// to produce the header.
/// </summary>
public static class AntiforgeryExtensions
{
    public const string HeaderName = "X-XSRF-TOKEN";
    public const string RequestTokenCookie = "XSRF-TOKEN";

    public static TBuilder RequireAntiforgeryToken<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        builder.WithMetadata(new RequiresAntiforgeryToken());
        builder.AddEndpointFilter(async (context, next) =>
        {
            var antiforgery = context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>();
            if (!await antiforgery.IsRequestValidAsync(context.HttpContext))
            {
                return TypedResults.Problem(
                    title: "Missing or invalid anti-forgery token",
                    detail: $"Send the value of the {RequestTokenCookie} cookie in the {HeaderName} header.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            return await next(context);
        });
        return builder;
    }
}
