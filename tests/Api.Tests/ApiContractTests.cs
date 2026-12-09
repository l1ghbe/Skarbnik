using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Skarbnik.Api.Tests;

public sealed class ApiContractTests(TestApi api) : IClassFixture<TestApi>
{
    /// <summary>SPEC §11 / §14: deny by default — every endpoint names a policy or is explicitly anonymous.</summary>
    [Fact]
    public void Every_endpoint_has_an_authorization_policy()
    {
        _ = api.Server; // build the host
        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

        Assert.NotEmpty(endpoints);
        var unprotected = endpoints
            .Where(e => e.Metadata.GetMetadata<IAuthorizeData>() is null && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Select(e => e.RoutePattern.RawText)
            .ToList();
        Assert.True(unprotected.Count == 0, $"Endpoints without an authorization policy: {string.Join(", ", unprotected)}");
    }

    /// <summary>SPEC §11: every state-changing endpoint validates the anti-forgery token.</summary>
    [Fact]
    public void Every_state_changing_endpoint_requires_an_antiforgery_token()
    {
        _ = api.Server;
        string[] writes = [HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete];
        var endpoints = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Any(m => writes.Contains(m)) == true)
            .ToList();

        Assert.NotEmpty(endpoints);
        var unprotected = endpoints
            .Where(e => e.Metadata.GetMetadata<Skarbnik.Core.Security.RequiresAntiforgeryToken>() is null)
            // SignalR negotiate is a POST that only allocates a connection id and changes no data; the hub is
            // read-only and the SameSite=Strict cookie keeps other sites out.
            .Where(e => e.RoutePattern.RawText != "/hubs/risk/negotiate")
            .Select(e => e.RoutePattern.RawText)
            .ToList();
        Assert.True(unprotected.Count == 0, $"Writes without anti-forgery: {string.Join(", ", unprotected)}");
    }

    /// <summary>
    /// The committed OpenAPI document is what the frontend client is generated from (step 1.5); it must match the code.
    /// After an intended API change run: <c>UPDATE_OPENAPI=1 dotnet test --solution Skarbnik.slnx</c>.
    /// </summary>
    [Fact]
    public async Task Committed_OpenAPI_document_is_up_to_date()
    {
        var actual = (await api.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken))
            .ReplaceLineEndings("\n").TrimEnd() + "\n";
        var path = Path.Combine(RepoRoot(), "src", "Api", "openapi", "v1.json");

        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, actual, TestContext.Current.CancellationToken);
        }

        Assert.True(File.Exists(path), $"Missing {path}; run with UPDATE_OPENAPI=1 to create it.");
        var committed = (await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ReplaceLineEndings("\n");
        Assert.True(committed == actual, "src/Api/openapi/v1.json is out of date; run with UPDATE_OPENAPI=1 and commit it.");
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Skarbnik.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root (Skarbnik.slnx) not found.");
    }
}
