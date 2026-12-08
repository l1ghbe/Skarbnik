namespace Skarbnik.Corporate.Domain;

/// <summary>Currencies supported in the MVP (SPEC §6.1); anything else is rejected.</summary>
public enum Currency
{
    PLN,
    EUR,
    USD,
}

public enum CounterpartyType
{
    Customer,
    Supplier,
}

/// <summary>AR = receivable (we invoiced a customer), AP = payable (a supplier invoiced us).</summary>
public enum InvoiceDirection
{
    AR,
    AP,
}

/// <summary>Partially paid invoices are not supported in the MVP (SPEC §6.1).</summary>
public enum InvoiceStatus
{
    Open,
    Paid,
    Cancelled,
}
