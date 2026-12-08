using Microsoft.EntityFrameworkCore;

namespace Skarbnik.Migrator;

/// <summary>
/// Gives the application role read/write access to data, but no right to change the schema (AGENTS.md §5).
/// Statements are constants: no value from outside is ever concatenated into SQL.
/// </summary>
internal static class DatabaseGrants
{
    public const string AppRole = "skarbnik_app";

    public static async Task GrantDataAccessAsync(DbContext context, string schema, CancellationToken ct)
    {
        // Schema names come from code constants, validated here because identifiers cannot be SQL parameters.
        if (!System.Text.RegularExpressions.Regex.IsMatch(schema, "^[a-z_]+$"))
        {
            throw new ArgumentException($"Unexpected schema name '{schema}'.", nameof(schema));
        }

        string[] statements =
        [
            $"GRANT USAGE ON SCHEMA {schema} TO {AppRole}",
            $"GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA {schema} TO {AppRole}",
            $"ALTER DEFAULT PRIVILEGES IN SCHEMA {schema} GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {AppRole}",
            $"REVOKE ALL ON {schema}.__ef_migrations_history FROM {AppRole}",
        ];

        foreach (var sql in statements)
        {
#pragma warning disable EF1002 // Identifiers are validated constants above, not user input.
            await context.Database.ExecuteSqlRawAsync(sql, ct);
#pragma warning restore EF1002
        }
    }
}
