namespace OrderPilot.Domain;

/// <summary>
/// 销售订单。状态机: Created → Approved → Shipped → Delivered,异常分支 Cancelled/Rejected。
/// </summary>
public sealed class Order
{
    public long Id { get; init; }

    public string OrderNo { get; init; } = string.Empty;

    public long CustomerId { get; init; }

    public OrderStatus Status { get; init; }

    public decimal TotalAmount { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? ApprovedAt { get; init; }
}
