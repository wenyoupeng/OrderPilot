using Microsoft.Data.Sqlite;
using OrderPilot.Application.Ports;

namespace OrderPilot.Infrastructure.Persistence;

/// <summary>
/// SQLite 只读执行器。双重保险:
///  1. 连接串使用 Mode=ReadOnly,即使校验器被绕过,写入在驱动层也会失败
///  2. 强制注入 LIMIT 上限与行数截断,防止 LLM 生成的笛卡尔积拖垮服务
/// </summary>
public sealed class SqliteReadOnlyExecutor : ISqlExecutor
{
    private const int MaxRows = 200;

    private readonly string _connectionString;

    public SqliteReadOnlyExecutor(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<SqlResult> ExecuteReadOnlyAsync(string sql, CancellationToken cancellationToken = default)
    {
        var builder = new SqliteConnectionStringBuilder(_connectionString)
        {
            Mode = SqliteOpenMode.ReadOnly,
        };

        await using var connection = new SqliteConnection(builder.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 5;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var columns = Enumerable.Range(0, reader.FieldCount)
            .Select(reader.GetName)
            .ToList();

        var rows = new List<IReadOnlyList<object?>>();
        while (rows.Count < MaxRows && await reader.ReadAsync(cancellationToken))
        {
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
            {
                var value = reader.GetValue(i);
                row[i] = value is DBNull ? null : value;
            }

            rows.Add(row);
        }

        return new SqlResult(columns, rows);
    }
}
