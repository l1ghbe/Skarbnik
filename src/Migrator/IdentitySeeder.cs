using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skarbnik.Core.Security;
using Skarbnik.Core.Tenancy;
using Skarbnik.Identity;
using Skarbnik.Identity.Domain;
using Skarbnik.Identity.Infrastructure.Persistence;

namespace Skarbnik.Migrator;

/// <summary>
/// Roles and accounts of the demo tenant (SPEC §3, step 2.1). Idempotent: safe on every start.
/// - The public demo account is a Viewer without a password; it can only sign in through /auth/demo.
/// - Executive and Analyst accounts are created only when their passwords are provided by the environment
///   (never committed); setting a new value rotates the password.
/// </summary>
internal static class IdentitySeeder
{
    public const string DemoEmail = "demo@skarbnik.local";

    private static readonly (string Email, string Name, string Role, string PasswordVariable)[] Staff =
    [
        ("executive@skarbnik.local", "Executive (CFO)", Roles.Executive, "Seed__ExecutivePassword"),
        ("analyst@skarbnik.local", "Finance analyst", Roles.Analyst, "Seed__AnalystPassword"),
    ];

    public static async Task<IReadOnlyList<string>> SeedAsync(string connectionString, CancellationToken ct)
    {
        var services = new ServiceCollection()
            .AddLogging()
            .AddDbContext<SkarbnikIdentityDbContext>(o => SkarbnikIdentityDbContext.Configure(o, connectionString));
        services.AddIdentityCore<SkarbnikUser>(o => IdentityModule.ConfigurePasswords(o.Password))
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<SkarbnikIdentityDbContext>();

        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<SkarbnikUser>>();

        foreach (var role in Roles.All.Where(r => !roles.Roles.Any(x => x.Name == r)).ToList())
        {
            Check(await roles.CreateAsync(new IdentityRole<Guid>(role)));
        }

        var report = new List<string>();
        var demo = await EnsureUserAsync(users, DemoEmail, "Demo visitor", Roles.Viewer, isDemo: true, ct);
        if (await users.HasPasswordAsync(demo))
        {
            Check(await users.RemovePasswordAsync(demo)); // the demo account must never have a password
        }

        report.Add($"{DemoEmail} ({Roles.Viewer}, demo, no password)");

        foreach (var (email, name, role, variable) in Staff)
        {
            var password = Environment.GetEnvironmentVariable(variable);
            if (string.IsNullOrEmpty(password))
            {
                report.Add($"{email} skipped ({variable} not set)");
                continue;
            }

            var user = await EnsureUserAsync(users, email, name, role, isDemo: false, ct);
            if (await users.HasPasswordAsync(user))
            {
                Check(await users.RemovePasswordAsync(user));
            }

            Check(await users.AddPasswordAsync(user, password));
            await users.SetLockoutEndDateAsync(user, null);
            report.Add($"{email} ({role})");
        }

        return report;
    }

    private static async Task<SkarbnikUser> EnsureUserAsync(
        UserManager<SkarbnikUser> users, string email, string name, string role, bool isDemo, CancellationToken ct)
    {
        var user = await users.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == email.ToUpperInvariant(), ct);
        if (user is null)
        {
            user = new SkarbnikUser
            {
                Id = Guid.CreateVersion7(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                DisplayName = name,
                TenantId = Tenants.Demo,
                IsDemo = isDemo,
            };
            Check(await users.CreateAsync(user));
        }

        // Exactly one role, whatever was there before: a demo account can never be promoted by data drift.
        var current = await users.GetRolesAsync(user);
        if (current is not [var only] || only != role)
        {
            Check(await users.RemoveFromRolesAsync(user, current));
            Check(await users.AddToRoleAsync(user, role));
        }

        return user;
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }
    }
}
