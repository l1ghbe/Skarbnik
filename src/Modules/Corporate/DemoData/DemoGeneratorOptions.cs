namespace Skarbnik.Corporate.DemoData;

/// <summary>The live demo event generator (SPEC F9). Off unless configured; the compose demo stack turns it on.</summary>
public sealed class DemoGeneratorOptions
{
    public const string Section = "Demo";

    public bool GeneratorEnabled { get; set; }

    public TimeSpan GeneratorInterval { get; set; } = TimeSpan.FromSeconds(4);

    /// <summary>Upper bound on invoices the generator creates; after that it only settles open ones.</summary>
    public int MaxGeneratedInvoices { get; set; } = 5_000;
}
