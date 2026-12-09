using Microsoft.EntityFrameworkCore;
using Skarbnik.Core.Limits.Domain;
using Skarbnik.Core.Limits.Infrastructure;
using Skarbnik.Core.Tenancy;
using Skarbnik.Corporate.DemoData;

namespace Skarbnik.Migrator;

/// <summary>Adds the demo rules (<see cref="DemoLimitRules"/>) whose type is missing, so edits made in the app survive.</summary>
internal static class LimitRulesSeeder
{
    public static async Task<int> SeedAsync(CoreDbContext db, CancellationToken ct)
    {
        var existing = await db.LimitRules.Select(r => r.Type).ToListAsync(ct);
        var added = 0;
        foreach (var (type, name, warning, breach) in DemoLimitRules.Defaults.Where(d => !existing.Contains(d.Type)))
        {
            db.LimitRules.Add(LimitRule.Create(Tenants.Demo, type, name, warning, breach));
            added++;
        }

        await db.SaveChangesAsync(ct);
        return added;
    }
}
