using OrderPilot.Application.Ports;

namespace OrderPilot.Agent.Pipeline;

public sealed record Nl2SqlResponse(
    bool Success,
    string Answer,
    string? Sql,
    SqlResult? Result,
    IReadOnlyList<TraceStep> Trace)
{
    public static Nl2SqlResponse Failure(string message, IReadOnlyList<TraceStep> trace, string? sql = null) =>
        new(false, message, sql, null, trace);
}
