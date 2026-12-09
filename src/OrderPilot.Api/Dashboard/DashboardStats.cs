namespace OrderPilot.Api.Dashboard;

public sealed record DashboardStats(int OrderCount, int InTransitCount, int ExceptionCount);
