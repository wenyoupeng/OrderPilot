namespace OrderPilot.Application.Ports;

public sealed record ColumnSchema(string Name, string DataType, string Description, bool IsNullable);
