using System.Text;
using OrderPilot.Application.Ports;

namespace OrderPilot.Agent.Pipeline;

/// <summary>
/// SQL 生成 Prompt 构建器。
///
/// Prompt 工程要点(面试高频):
///  1. 角色设定 + 方言约束(SQLite 与 MySQL/T-SQL 语法差异是常见踩坑点)
///  2. DDL 内嵌中文列注释,比裸 schema 准确率显著提升
///  3. 输出契约:"只输出SQL,禁止解释" + 用 ```sql 包裹,便于确定性提取
///  4. few-shot 示例锚定输出格式与业务口径(状态值、表连接方式)
/// </summary>
public static class SqlPromptBuilder
{
    public static string BuildSystemPrompt(IReadOnlyList<TableSchema> tables)
    {
        var ddl = new StringBuilder();
        foreach (var table in tables)
        {
            ddl.AppendLine($"-- {table.Description}");
            ddl.AppendLine($"CREATE TABLE {table.Name} (");
            ddl.AppendLine(string.Join(",\n", table.Columns.Select(c =>
                $"  {c.Name} {c.DataType} -- {c.Description}")));
            ddl.AppendLine(");");
            ddl.AppendLine();
        }

        return $$"""
            你是一个企业级 NL2SQL 引擎,目标数据库方言为 SQLite。

            # 可用表结构
            {{ddl}}

            # 输出契约(必须严格遵守)
            1. 只输出一条 SQLite SELECT 查询,用 ```sql 代码块包裹,禁止任何解释文字
            2. 禁止使用 INSERT/UPDATE/DELETE 等写操作,禁止访问未列出的表
            3. 时间字段是 ISO8601 文本,时间比较用字符串比较即可
            4. 涉及客户名称时用 LIKE '%关键词%' 模糊匹配
            5. 查"可用额度"口径为 credit_limit - credit_used - frozen_amount

            # 示例
            问题: 华东大区有哪些客户?
            ```sql
            SELECT name, level FROM customers WHERE region = '华东'
            ```
            """;
    }
}
