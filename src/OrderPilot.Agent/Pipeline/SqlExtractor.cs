using System.Text.RegularExpressions;

namespace OrderPilot.Agent.Pipeline;

/// <summary>
/// 从 LLM 响应中提取 SQL。模型并不总遵守"只输出SQL"的契约,
/// 因此提取策略按优先级降级:```sql 代码块 → 任意代码块 → 裸 SELECT 语句。
/// </summary>
public static partial class SqlExtractor
{
    public static string? Extract(string llmResponse)
    {
        var sqlBlock = SqlCodeBlockRegex().Match(llmResponse);
        if (sqlBlock.Success)
        {
            return sqlBlock.Groups[1].Value.Trim();
        }

        var anyBlock = AnyCodeBlockRegex().Match(llmResponse);
        if (anyBlock.Success)
        {
            return anyBlock.Groups[1].Value.Trim();
        }

        var bare = BareSelectRegex().Match(llmResponse);
        return bare.Success ? bare.Value.Trim() : null;
    }

    [GeneratedRegex(@"```sql\s*(.+?)\s*```", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex SqlCodeBlockRegex();

    [GeneratedRegex(@"```\s*(.+?)\s*```", RegexOptions.Singleline)]
    private static partial Regex AnyCodeBlockRegex();

    [GeneratedRegex(@"SELECT\s.+", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BareSelectRegex();
}
