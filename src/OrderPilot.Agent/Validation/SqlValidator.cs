using System.Text.RegularExpressions;

namespace OrderPilot.Agent.Validation;

/// <summary>
/// SQL 安全校验器 —— NL2SQL 系统的生命线。
///
/// 设计动机:LLM 生成的 SQL 不可信,直接执行等于把数据库交给概率模型。
/// 本校验器采用"白名单 + 多重防御"策略,任何一条不满足即拒绝执行:
///
///   1. 单语句:禁止多语句串联(防止 ;DROP TABLE 式注入)
///   2. 只读语义:必须以 SELECT 或 WITH 开头
///   3. 写操作黑名单:INSERT/UPDATE/DELETE/DROP/ALTER/ATTACH/PRAGMA 等一律拒绝
///      (即使出现在注释或字符串字面量中也拒绝 —— 宁可误杀,不可放过)
///   4. 表白名单:只能查询 Schema 中声明的业务表,防止访问 sqlite_master 等系统表
///
/// 这是确定性(deterministic)校验,不依赖 LLM,可单元测试覆盖 100% 分支。
/// </summary>
public sealed partial class SqlValidator
{
    private static readonly string[] ForbiddenKeywords =
    [
        "INSERT", "UPDATE", "DELETE", "DROP", "ALTER", "CREATE", "TRUNCATE",
        "ATTACH", "DETACH", "PRAGMA", "REPLACE", "VACUUM", "REINDEX",
        "GRANT", "REVOKE", "EXEC", "EXECUTE",
    ];

    private readonly HashSet<string> _allowedTables;

    public SqlValidator(IEnumerable<string> allowedTables)
    {
        _allowedTables = new HashSet<string>(allowedTables, StringComparer.OrdinalIgnoreCase);
    }

    public SqlValidationResult Validate(string sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return SqlValidationResult.Reject("SQL 为空");
        }

        var trimmed = sql.Trim().TrimEnd(';').Trim();

        if (trimmed.Contains(';'))
        {
            return SqlValidationResult.Reject("检测到多条语句,仅允许单条 SELECT 查询");
        }

        if (!SelectStartRegex().IsMatch(trimmed))
        {
            return SqlValidationResult.Reject("仅允许 SELECT / WITH 开头的只读查询");
        }

        foreach (var keyword in ForbiddenKeywords)
        {
            if (Regex.IsMatch(trimmed, $@"\b{keyword}\b", RegexOptions.IgnoreCase))
            {
                return SqlValidationResult.Reject($"检测到危险关键字 {keyword},已拒绝执行");
            }
        }

        var referencedTables = ExtractTableReferences(trimmed);
        if (referencedTables.Count == 0)
        {
            return SqlValidationResult.Reject("未识别到任何表引用");
        }

        foreach (var table in referencedTables)
        {
            if (!_allowedTables.Contains(table))
            {
                return SqlValidationResult.Reject($"表 {table} 不在允许查询的白名单内");
            }
        }

        return SqlValidationResult.Accept();
    }

    /// <summary>
    /// 从 FROM / JOIN 子句中提取表名。覆盖 NL2SQL 场景足够;不是完整 SQL 解析器,
    /// 但配合只读单语句限制,攻击面已经被压缩到"读错数据"级别。
    /// </summary>
    private static List<string> ExtractTableReferences(string sql)
    {
        var tables = new List<string>();
        foreach (Match match in TableRefRegex().Matches(sql))
        {
            var name = match.Groups[1].Value.Trim().Trim('"', '[', ']', '`');
            if (!name.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
            {
                tables.Add(name);
            }
        }

        return tables;
    }

    [GeneratedRegex(@"^\s*(SELECT|WITH)\b", RegexOptions.IgnoreCase)]
    private static partial Regex SelectStartRegex();

    [GeneratedRegex(@"\b(?:FROM|JOIN)\s+([A-Za-z_][A-Za-z0-9_]*|\""[^""]+\""|\[[^\]]+\])", RegexOptions.IgnoreCase)]
    private static partial Regex TableRefRegex();
}
