namespace OrderPilot.Api.Dashboard;

public sealed record ShipmentArc(
    string TrackingNo,
    string Carrier,
    string Status,
    string OrderNo,
    string CustomerName,
    double FromLng,
    double FromLat,
    double ToLng,
    double ToLat);
