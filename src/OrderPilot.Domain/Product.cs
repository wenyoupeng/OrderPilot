namespace OrderPilot.Domain;

/// <summary>
/// 产品主数据。
/// </summary>
public sealed class Product
{
    public long Id { get; init; }

    public string Sku { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public decimal ListPrice { get; init; }
}
