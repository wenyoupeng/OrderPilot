namespace OrderPilot.Api.Dashboard;

public sealed record CustomerNode(
    string Name,
    string Level,
    string City,
    double Lng,
    double Lat,
    double AvailableCredit,
    double TotalAmount);
