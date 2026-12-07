using OrderPilot.Application.Ports;

namespace OrderPilot.Agent.Linking;

/// <summary>
/// Schema Linking —— 从全量库表中选出与用户问题相关的子集。
///
/// 为什么需要这一步:
///   企业库动辄几百张表,全量 DDL 塞进 prompt 会 ① 爆 token 成本
///   ② 稀释模型注意力,显著降低生成 SQL 的准确率(学界Spider/BIRD榜单共识)。
///
/// v1 采用"中文关键词词典 + 表描述匹配"的轻量实现,无外部依赖、可解释、可单测;
/// 后续可替换为 embedding 检索(vector recall),接口不变。
/// </summary>
public sealed class SchemaLinker
{
    /// <summary>
    /// 业务词 → 表名映射。模拟 DIOMIS 订单场景的业务术语。
    /// </summary>
    private static readonly Dictionary<string, string[]> KeywordToTables = new(StringComparer.Ordinal)
    {
        ["客户"] = ["customers", "credit_accounts"],
        ["信用"] = ["credit_accounts", "customers"],
        ["额度"] = ["credit_accounts"],
        ["订单"] = ["orders", "order_lines", "customers"],
        ["物流"] = ["shipments", "shipment_events", "orders"],
        ["发货"] = ["shipments", "orders"],
        ["快递"] = ["shipments", "shipment_events"],
        ["运输"] = ["shipments", "shipment_events"],
        ["签收"] = ["shipments", "shipment_events"],
        ["轨迹"] = ["shipment_events", "shipments"],
        ["产品"] = ["products", "order_lines"],
        ["销量"] = ["order_lines", "products", "orders"],
        ["金额"] = ["orders", "order_lines"],
        ["冻结"] = ["credit_accounts"],
    };

    private static readonly string[] CoreTables = ["orders", "customers"];

    private readonly ISchemaProvider _schemaProvider;

    public SchemaLinker(ISchemaProvider schemaProvider)
    {
        _schemaProvider = schemaProvider;
    }

    /// <summary>
    /// 返回与问题相关的表集合(保序去重)。始终附带核心表兜底,避免漏选导致 LLM 无表可用。
    /// </summary>
    public IReadOnlyList<TableSchema> Link(string question)
    {
        var allTables = _schemaProvider.GetTables();
        var selected = new List<string>();

        foreach (var (keyword, tables) in KeywordToTables)
        {
            if (!question.Contains(keyword, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var table in tables)
            {
                if (!selected.Contains(table, StringComparer.OrdinalIgnoreCase))
                {
                    selected.Add(table);
                }
            }
        }

        foreach (var core in CoreTables)
        {
            if (!selected.Contains(core, StringComparer.OrdinalIgnoreCase))
            {
                selected.Add(core);
            }
        }

        return selected
            .Select(name => allTables.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)))
            .Where(t => t is not null)
            .Cast<TableSchema>()
            .ToList();
    }
}
