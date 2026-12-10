using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Skarbnik.Core.Fx;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;
using Skarbnik.Core.Time;
using Skarbnik.Corporate.Application;
using Skarbnik.Corporate.Domain;
using Skarbnik.Identity.Domain;
using Skarbnik.Identity.Infrastructure.Persistence;

namespace Skarbnik.Api.Tests;

/// <summary>
/// The real API host in memory, with the database replaced by a small hand-made data set (the same
/// scenario as the forecast test in step 1.3), a fixed business date, fixed NBP rates, and an in-memory
/// user store with one account per role plus the password-less demo Viewer.
/// </summary>
public class TestApi : WebApplicationFactory<Program>
{
    /// <summary>Generated per run, so no credential-looking literal lives in the repository.</summary>
    public static readonly string Password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));

    public static readonly IReadOnlyDictionary<string, string> EmailByRole = new Dictionary<string, string>
    {
        [Roles.Executive] = "executive@test.local",
        [Roles.Analyst] = "analyst@test.local",
        [Roles.Viewer] = "viewer@test.local",
    };

    private readonly string _database = $"identity-{Guid.NewGuid():N}";

    public static readonly DateOnly Today = new(2026, 12, 9); // Wednesday

    public static readonly Guid CustomerA = new("00000000-0000-0000-0000-00000000000a");
    public static readonly Guid CustomerB = new("00000000-0000-0000-0000-00000000000b");
    public static readonly Guid SupplierS = new("00000000-0000-0000-0000-000000000005");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        // Never contacted: the data sources below replace the database; no worker runs.
        builder.UseSetting("ConnectionStrings:Postgres", "Host=unused.invalid;Database=skarbnik");
        builder.UseSetting("ConnectionStrings:Redis", "unused.invalid:6379");
        builder.UseSetting("FxRates:WorkerEnabled", "false");
        builder.UseSetting("Limits:WorkerEnabled", "false");
        builder.UseSetting("SignalR:RedisBackplane", "false"); // one in-memory host needs no backplane
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICorporateReadModel>();
            services.AddSingleton<ICorporateReadModel>(new FixedReadModel(Snapshot()));
            services.RemoveAll<IFxRateTableProvider>();
            services.AddSingleton<IFxRateTableProvider>(new FixedRates());
            services.RemoveAll<IBusinessClock>();
            services.AddSingleton<IBusinessClock>(new FixedClock());

            services.RemoveAll<DbContextOptions<SkarbnikIdentityDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<SkarbnikIdentityDbContext>>();
            services.AddDbContext<SkarbnikIdentityDbContext>(o => o.UseInMemoryDatabase(_database));

            services.RemoveAll<DbContextOptions<CoreDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CoreDbContext>>();
            services.AddDbContext<CoreDbContext>(o => o.UseInMemoryDatabase($"{_database}-core"));
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using var scope = host.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<SkarbnikUser>>();
        foreach (var role in Roles.All)
        {
            roles.CreateAsync(new IdentityRole<Guid>(role)).GetAwaiter().GetResult();
        }

        foreach (var (role, email) in EmailByRole)
        {
            Create(users, email, role, isDemo: false, Password);
        }

        Create(users, "demo@test.local", Roles.Viewer, isDemo: true, password: null);
        return host;
    }

    private static void Create(UserManager<SkarbnikUser> users, string email, string role, bool isDemo, string? password)
    {
        var user = new SkarbnikUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = role,
            TenantId = Tenants.Demo,
            IsDemo = isDemo,
        };
        var created = password is null ? users.CreateAsync(user) : users.CreateAsync(user, password);
        if (!created.GetAwaiter().GetResult().Succeeded || !users.AddToRoleAsync(user, role).GetAwaiter().GetResult().Succeeded)
        {
            throw new InvalidOperationException($"Could not create test user {email}.");
        }
    }

    /// <summary>A SignalR client of <c>/hubs/risk</c> signed in as <paramref name="session"/>.</summary>
    public async Task<HubConnection> ConnectHubAsync(Session session)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, "/hubs/risk"), o =>
            {
                o.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling; // TestServer has no real sockets
                o.Headers["Cookie"] = session.CookieHeader;
            })
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()))
            .Build();
        await connection.StartAsync(Xunit.TestContext.Current.CancellationToken);
        return connection;
    }

    /// <summary>Scheme the browser-like clients use; HTTPS unless a subclass runs the plain-HTTP local mode.</summary>
    protected virtual Uri BaseAddress => new("https://localhost");

    /// <summary>A browser-like client: HTTPS (cookies are Secure), cookie jar, and the anti-forgery header.</summary>
    public async Task<Session> AnonymousAsync()
    {
        var session = new Session(CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = BaseAddress }));
        await session.RefreshAntiforgeryAsync();
        return session;
    }

    public async Task<Session> SignInAsync(string role)
    {
        var session = await AnonymousAsync();
        using var response = await session.PostAsync("/api/v1/auth/login", new { email = EmailByRole[role], password = Password });
        response.EnsureSuccessStatusCode();
        return session;
    }

    public async Task<Session> DemoAsync()
    {
        var session = await AnonymousAsync();
        using var response = await session.PostAsync("/api/v1/auth/demo", new { });
        response.EnsureSuccessStatusCode();
        return session;
    }

    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    /// <summary>Signed-in (or anonymous) client that keeps the latest XSRF-TOKEN and sends it on writes.</summary>
    public sealed class Session(HttpClient client) : IDisposable
    {
        public HttpClient Client { get; } = client;

        public string? Xsrf { get; private set; }

        public async Task RefreshAntiforgeryAsync()
        {
            using var response = await Client.GetAsync(new Uri("/api/v1/auth/antiforgery", UriKind.Relative));
            response.EnsureSuccessStatusCode();
            Remember(response);
        }

        public Task<HttpResponseMessage> GetAsync(string url) => Client.GetAsync(new Uri(url, UriKind.Relative));

        public async Task<HttpResponseMessage> PostAsync(
            string url, object body, bool withAntiforgery = true, IReadOnlyDictionary<string, string>? headers = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(url, UriKind.Relative))
            {
                Content = System.Net.Http.Json.JsonContent.Create(body),
            };
            if (withAntiforgery && Xsrf is not null)
            {
                request.Headers.Add(AntiforgeryExtensions.HeaderName, Xsrf);
            }
            foreach (var (name, value) in headers ?? new Dictionary<string, string>())
            {
                request.Headers.Add(name, value);
            }

            var response = await Client.SendAsync(request);
            Remember(response);
            return response;
        }

        /// <summary>The server issues a new token whenever the user changes (sign-in, sign-out).</summary>
        /// <summary>Cookies the server set, as a Cookie header — for clients that bypass this HttpClient (SignalR).</summary>
        public string CookieHeader => string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}"));

        private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

        private void Remember(HttpResponseMessage response)
        {
            foreach (var setCookie in response.Headers.TryGetValues("Set-Cookie", out var all) ? all : [])
            {
                var pair = setCookie.Split(';')[0];
                var eq = pair.IndexOf('=', StringComparison.Ordinal);
                var (name, value) = (pair[..eq], pair[(eq + 1)..]);
                if (setCookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase))
                {
                    _cookies.Remove(name);
                }
                else
                {
                    _cookies[name] = value;
                }
            }

            if (response.Headers.TryGetValues("Set-Cookie", out var cookies)
                && cookies.FirstOrDefault(c => c.StartsWith($"{AntiforgeryExtensions.RequestTokenCookie}=", StringComparison.Ordinal)) is { } cookie)
            {
                Xsrf = Uri.UnescapeDataString(cookie.Split(';')[0][(AntiforgeryExtensions.RequestTokenCookie.Length + 1)..]);
            }
        }

        public void Dispose() => Client.Dispose();
    }

    /// <summary>Stable id of a test invoice by its number, so tests can name rows in pushes.</summary>
    public static Guid InvoiceId(string number) => new(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(number))[..16]);

    private static CorporateSnapshot Snapshot()
    {
        Invoice Inv(string no, Guid party, InvoiceDirection dir, Currency ccy, long minor, DateOnly due,
            InvoiceStatus status = InvoiceStatus.Open, DateOnly? paid = null) => new()
            {
                Id = InvoiceId(no),
                TenantId = Guid.Empty,
                CounterpartyId = party,
                Number = no,
                Direction = dir,
                Currency = ccy,
                AmountMinor = minor,
                IssueDate = due.AddDays(-30),
                DueDate = due,
                PaidDate = paid,
                Status = status,
            };

        Invoice[] invoices =
        [
            // Customer A pays 5 days late (median of 5, 3, 7).
            Inv("A-1", CustomerA, InvoiceDirection.AR, Currency.PLN, 1_00, D(2026, 10, 1), InvoiceStatus.Paid, D(2026, 10, 6)),
            Inv("A-2", CustomerA, InvoiceDirection.AR, Currency.PLN, 1_00, D(2026, 11, 1), InvoiceStatus.Paid, D(2026, 11, 4)),
            Inv("A-3", CustomerA, InvoiceDirection.AR, Currency.PLN, 1_00, D(2026, 11, 10), InvoiceStatus.Paid, D(2026, 11, 17)),
            Inv("A-4", CustomerA, InvoiceDirection.AR, Currency.PLN, 1_000_00, D(2026, 12, 10)), // week 2
            Inv("A-5", CustomerA, InvoiceDirection.AR, Currency.PLN, 500_00, D(2026, 12, 1)),    // overdue, left out of forecast
            Inv("A-6", CustomerA, InvoiceDirection.AR, Currency.PLN, 200_00, D(2026, 12, 3)),    // overdue, left out of forecast
            Inv("B-1", CustomerB, InvoiceDirection.AR, Currency.EUR, 50_00, D(2026, 12, 11)),    // week 1: 220.00 PLN
            Inv("B-2", CustomerB, InvoiceDirection.AR, Currency.PLN, 9_999_00, D(2026, 12, 11), InvoiceStatus.Cancelled),
            Inv("S-1", SupplierS, InvoiceDirection.AP, Currency.PLN, 300_00, D(2026, 11, 20)),   // overdue payable, week 1
            Inv("S-2", SupplierS, InvoiceDirection.AP, Currency.PLN, 400_00, D(2026, 12, 22)),   // week 3
        ];
        Counterparty[] parties =
        [
            new() { Id = CustomerA, TenantId = Guid.Empty, Name = "Customer A", Type = CounterpartyType.Customer },
            new() { Id = CustomerB, TenantId = Guid.Empty, Name = "Customer B", Type = CounterpartyType.Customer },
            new() { Id = SupplierS, TenantId = Guid.Empty, Name = "Supplier S", Type = CounterpartyType.Supplier },
        ];
        BankBalance[] balances =
        [
            new() { Id = Guid.NewGuid(), TenantId = Guid.Empty, AccountId = "PLN-1", Currency = Currency.PLN, BalanceMinor = 10_000_00, AsOf = Today },
            new() { Id = Guid.NewGuid(), TenantId = Guid.Empty, AccountId = "EUR-1", Currency = Currency.EUR, BalanceMinor = 100_00, AsOf = Today },
        ];
        RecurringOutflow Monthly(string name, long minor, int day) => new()
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.Empty,
            Name = name,
            Currency = Currency.PLN,
            AmountMinor = minor,
            DayOfMonth = day,
        };

        return new CorporateSnapshot(parties, invoices, balances,
            [Monthly("Payroll", 5_000_00, 10), Monthly("ZUS", 100_00, 8), Monthly("Rent", 2_000_00, 1)]);
    }

    private sealed class FixedReadModel(CorporateSnapshot snapshot) : ICorporateReadModel
    {
        public Task<CorporateSnapshot> LoadAsync(CancellationToken ct) => Task.FromResult(snapshot);
    }

    /// <summary>EUR 4.00 from 2026-06-01 (issue-date rate of closed items), 4.4382 from 2026-12-08; USD 4.0913.</summary>
    private sealed class FixedRates : IFxRateTableProvider
    {
        public Task<FxRateTable> GetAsync(CancellationToken ct) => Task.FromResult(new FxRateTable(
        [
            new("EUR", D(2026, 6, 1), 4.00m, "104/A/NBP/2026"),
            new("EUR", D(2026, 12, 8), 4.4382m, "238/A/NBP/2026"),
            new("USD", D(2026, 12, 8), 4.0913m, "238/A/NBP/2026"),
        ]));
    }

    private sealed class FixedClock : IBusinessClock
    {
        public DateOnly Today => TestApi.Today;
    }
}
