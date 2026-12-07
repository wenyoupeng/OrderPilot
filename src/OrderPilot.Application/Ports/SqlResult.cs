namespace OrderPilot.Application.Ports;

public sealed record SqlResult(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows)
{
    public int RowCount => Rows.Count;
}
