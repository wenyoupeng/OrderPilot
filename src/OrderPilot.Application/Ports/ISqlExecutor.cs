namespace OrderPilot.Application.Ports;

/// <summary>
/// SQL 执行端口。只允许执行只读查询,返回行集。
/// </summary>
public interface ISqlExecutor
{
    Task<SqlResult> ExecuteReadOnlyAsync(string sql, CancellationToken cancellationToken = default);
}
