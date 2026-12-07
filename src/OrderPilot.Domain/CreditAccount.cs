namespace OrderPilot.Domain;

/// <summary>
/// 客户信用账户。信用额度管理是订单准入的核心风控手段:
/// 下单前先校验 可用额度 = CreditLimit - CreditUsed - FrozenAmount。
/// </summary>
public sealed class CreditAccount
{
    public long CustomerId { get; init; }

    public decimal CreditLimit { get; init; }

    public decimal CreditUsed { get; init; }

    public decimal FrozenAmount { get; init; }

    public CreditAccountStatus Status { get; init; }

    public DateTime UpdatedAt { get; init; }

    public decimal AvailableCredit => CreditLimit - CreditUsed - FrozenAmount;
}
