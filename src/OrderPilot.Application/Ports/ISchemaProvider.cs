namespace OrderPilot.Application.Ports;

/// <summary>
/// 数据库 Schema 提供者:为 NL2SQL 提供 DDL 上下文与表结构元数据。
/// </summary>
public interface ISchemaProvider
{
    IReadOnlyList<TableSchema> GetTables();

    string GetDdlScript();
}
