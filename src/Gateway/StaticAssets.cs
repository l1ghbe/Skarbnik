using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Net.Http.Headers;

namespace Skarbnik.Gateway;

/// <summary>
/// Serves the SPA's precompressed files (<c>.br</c>, <c>.gz</c>, written at image build time by
/// <c>web/scripts/precompress.mjs</c>) and sets cache headers. Only files from the web root are touched:
/// API and hub responses are never compressed here (they carry the anti-forgery token next to request-echoed data,
/// which is what BREACH needs).
/// </summary>
public static class StaticAssets
{
    // Vite puts every hashed, never-changing build output under /assets/.
    private const string HashedPrefix = "/assets/";
    private const string Immutable = "public, max-age=31536000, immutable";
    private const string Revalidate = "no-cache";

    private static readonly (string Token, string Extension)[] Encodings = [("br", ".br"), ("gzip", ".gz")];

    /// <summary>Picks the best precompressed variant the browser accepts; must run before <c>UseStaticFiles</c>.</summary>
    public static WebApplication UsePrecompressedStaticFiles(this WebApplication app)
    {
        var files = app.Environment.WebRootFileProvider;
        app.Use(async (http, next) =>
        {
            var path = http.Request.Path.Value;
            if ((HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method))
                && path is not null && Path.HasExtension(path) && !IsVariant(path)
                && files.GetFileInfo(path) is { Exists: true })
            {
                var available = Encodings.Where(e => files.GetFileInfo(path + e.Extension).Exists).ToList();
                if (available.Count > 0)
                {
                    // Plain and compressed answers share one URL: shared caches must key on the encoding.
                    http.Response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptEncoding);
                    if (Choose(http.Request, available) is { } chosen)
                    {
                        http.Request.Path = path + chosen.Extension;
                        http.Response.Headers.ContentEncoding = chosen.Token;
                    }
                }
            }
            await next(http);
        });

        app.UseStaticFiles(Options());
        return app;
    }

    /// <summary>Options shared by the static files middleware and the SPA fallback, so both send the same cache headers.</summary>
    public static StaticFileOptions Options() => new()
    {
        ContentTypeProvider = new VariantContentTypes(),
        OnPrepareResponse = context =>
        {
            var path = context.Context.Request.Path.Value ?? string.Empty;
            // Hashed names change whenever the content does; everything else (index.html) is checked on every load,
            // so a new release reaches users at once.
            context.Context.Response.Headers.CacheControl =
                path.StartsWith(HashedPrefix, StringComparison.Ordinal) ? Immutable : Revalidate;
        },
    };

    private static (string Token, string Extension)? Choose(HttpRequest request, List<(string Token, string Extension)> available)
    {
        var accepted = request.GetTypedHeaders().AcceptEncoding;
        foreach (var encoding in available) // in order of preference: br, then gzip
        {
            if (accepted.Any(a => string.Equals(a.Value.Value, encoding.Token, StringComparison.OrdinalIgnoreCase)
                                  && (a.Quality ?? 1) > 0))
            {
                return encoding;
            }
        }
        return null;
    }

    private static bool IsVariant(string path) => Encodings.Any(e => path.EndsWith(e.Extension, StringComparison.OrdinalIgnoreCase));

    /// <summary><c>app.js.br</c> is served with the type of <c>app.js</c>; the encoding is in Content-Encoding.</summary>
    private sealed class VariantContentTypes : IContentTypeProvider
    {
        private readonly FileExtensionContentTypeProvider _inner = new();

        public bool TryGetContentType(string subpath, out string contentType)
        {
            foreach (var (_, extension) in Encodings)
            {
                if (subpath.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                {
                    return _inner.TryGetContentType(subpath[..^extension.Length], out contentType!);
                }
            }
            return _inner.TryGetContentType(subpath, out contentType!);
        }
    }
}
