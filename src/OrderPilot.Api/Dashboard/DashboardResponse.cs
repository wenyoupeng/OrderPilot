namespace OrderPilot.Api.Dashboard;

public sealed record DashboardResponse(
    IReadOnlyList<CustomerNode> Customers,
    IReadOnlyList<ShipmentArc> Shipments,
    DashboardStats Stats);
