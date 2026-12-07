namespace OrderPilot.Domain;

public sealed class ShipmentEvent
{
    public long Id { get; init; }

    public long ShipmentId { get; init; }

    public string Location { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public DateTime OccurredAt { get; init; }
}
