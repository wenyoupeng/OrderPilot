namespace OrderPilot.Domain;

/// <summary>
/// 物流发货单及其轨迹事件。一个订单对应一个或多个发货单。
/// </summary>
public sealed class Shipment
{
    public long Id { get; init; }

    public long OrderId { get; init; }

    public string Carrier { get; init; } = string.Empty;

    public string TrackingNo { get; init; } = string.Empty;

    public ShipmentStatus Status { get; init; }

    public DateTime? ShippedAt { get; init; }

    public DateTime? DeliveredAt { get; init; }
}
