namespace OrderPilot.Domain;

/// <summary>
/// 客户实体。订单与信用账户的归属主体。
/// </summary>
public sealed class Customer
{
    public long Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Region { get; init; } = string.Empty;

    public string Level { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; }
}
