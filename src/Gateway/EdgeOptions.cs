namespace Skarbnik.Gateway;

/// <summary>Limits enforced at the edge (SPEC §11). Defaults suit the demo; configurable under "Edge" for tests and production.</summary>
public sealed class EdgeOptions
{
    /// <summary>Requests per minute from one IP address, across the whole site.</summary>
    public int PerIpPerMinute { get; set; } = 600;

    /// <summary>Requests per minute within one signed-in session.</summary>
    public int PerSessionPerMinute { get; set; } = 300;

    /// <summary>Sign-in attempts (password or demo) per minute from one IP address.</summary>
    public int SignInPerMinute { get; set; } = 10;

    /// <summary>Largest request body accepted, in bytes. A CSV import route will get its own limit when it exists.</summary>
    public long MaxRequestBodyBytes { get; set; } = 1024 * 1024;
}
