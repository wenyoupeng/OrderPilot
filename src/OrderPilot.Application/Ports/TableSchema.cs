namespace OrderPilot.Application.Ports;

public sealed record TableSchema(
    string Name,
    string Description,
    IReadOnlyList<ColumnSchema> Columns);
