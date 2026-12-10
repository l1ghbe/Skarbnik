using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Skarbnik.Gateway.Tests;

/// <summary>A web root shaped like the built SPA after <c>web/scripts/precompress.mjs</c>: a hashed bundle with .br and .gz.</summary>
public sealed class PrecompressedGatewayFactory : WebApplicationFactory<Program>
{
    public const string Bundle = "/assets/index-AbC123.js";
    public const string Plain = "/assets/tiny-XyZ789.js"; // too small to have been compressed
    public static readonly string Script = string.Concat(Enumerable.Repeat("export const value = 'skarbnik';\n", 200));

    private readonly string _webRoot = Directory.CreateTempSubdirectory("skarbnik-static-").FullName;

    public PrecompressedGatewayFactory()
    {
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><div id=\"root\"></div>");
        var assets = Directory.CreateDirectory(Path.Combine(_webRoot, "assets")).FullName;
        var bundle = Path.Combine(assets, "index-AbC123.js");
        File.WriteAllText(bundle, Script);
        File.WriteAllBytes(bundle + ".br", Compress(Script, s => new BrotliStream(s, CompressionLevel.SmallestSize)));
        File.WriteAllBytes(bundle + ".gz", Compress(Script, s => new GZipStream(s, CompressionLevel.SmallestSize)));
        File.WriteAllText(Path.Combine(assets, "tiny-XyZ789.js"), "export {};");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseWebRoot(_webRoot);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ReverseProxy:Clusters:api:Destinations:api:Address"] = "http://127.0.0.1:9/",
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Directory.Delete(_webRoot, recursive: true);
    }

    private static byte[] Compress(string text, Func<Stream, Stream> wrap)
    {
        using var output = new MemoryStream();
        using (var compressor = wrap(output))
        {
            compressor.Write(Encoding.UTF8.GetBytes(text));
        }
        return output.ToArray();
    }
}

public sealed class StaticAssetsTests(PrecompressedGatewayFactory gateway) : IClassFixture<PrecompressedGatewayFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("br, gzip", "br")]
    [InlineData("gzip, deflate, br;q=0", "gzip")]
    [InlineData("gzip", "gzip")]
    public async Task The_best_accepted_variant_is_served_with_the_original_type(string acceptEncoding, string expected)
    {
        using var response = await Get(PrecompressedGatewayFactory.Bundle, acceptEncoding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([expected], response.Content.Headers.ContentEncoding);
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        Assert.Equal(PrecompressedGatewayFactory.Script, await Decompress(response, expected));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("identity")]
    [InlineData("br;q=0, gzip;q=0")]
    public async Task Without_an_accepted_encoding_the_plain_file_is_served(string? acceptEncoding)
    {
        using var response = await Get(PrecompressedGatewayFactory.Bundle, acceptEncoding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Contains("Accept-Encoding", response.Headers.Vary); // a cache must not hand this to a br client, or the reverse
        Assert.Equal(PrecompressedGatewayFactory.Script, await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task A_file_without_variants_is_served_as_is()
    {
        using var response = await Get(PrecompressedGatewayFactory.Plain, "br, gzip");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.DoesNotContain("Accept-Encoding", response.Headers.Vary);
    }

    [Theory]
    [InlineData(PrecompressedGatewayFactory.Bundle)]
    [InlineData(PrecompressedGatewayFactory.Plain)]
    public async Task Hashed_assets_are_cached_for_a_year(string path)
    {
        using var response = await Get(path, "br");

        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/invoices")] // SPA fallback
    public async Task The_page_is_revalidated_on_every_load(string path)
    {
        using var response = await Get(path, "br, gzip");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task Compressed_answers_keep_the_security_headers()
    {
        using var response = await Get(PrecompressedGatewayFactory.Bundle, "br");

        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Api_answers_are_never_compressed_or_cached_by_the_static_layer()
    {
        using var response = await Get("/api/v1/dashboard", "br, gzip");

        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Null(response.Headers.CacheControl);
    }

    private async Task<HttpResponseMessage> Get(string path, string? acceptEncoding)
    {
        using var client = gateway.CreateClient(); // no automatic decompression: the raw answer is what is checked
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        if (acceptEncoding is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Encoding", acceptEncoding);
        }
        return await client.SendAsync(request, Ct);
    }

    private static async Task<string> Decompress(HttpResponseMessage response, string encoding)
    {
        await using var body = await response.Content.ReadAsStreamAsync(Ct);
        await using Stream decompressor = encoding == "br"
            ? new BrotliStream(body, CompressionMode.Decompress)
            : new GZipStream(body, CompressionMode.Decompress);
        using var reader = new StreamReader(decompressor, Encoding.UTF8);
        return await reader.ReadToEndAsync(Ct);
    }
}
