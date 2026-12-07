using System.Text;
using OrderPilot.Application.Ports;

namespace OrderPilot.Infrastructure.Llm;

/// <summary>
/// 离线演示客户端:不依赖任何外部模型服务,用规则匹配模拟 LLM 行为。
///
/// 存在的意义:
///  1. 没有配置 magpie/OpenAI 时,整个系统仍可端到端演示与联调
///  2. 集成测试可用它做全链路验证,不烧钱、不限速、确定性输出
///  3. 反衬出真实 LLM 的价值边界 —— 覆盖不到的问法会明确失败,
///     这本身就是面试中讨论"为什么需要LLM"的素材
///
/// 它实现的是与真实客户端相同的 ILlmClient 端口,管线完全无感 —— 六边形架构的直接收益。
/// </summary>
public sealed class DemoLlmClient : ILlmClient
{
    private static readonly (string[] Keywords, string Sql)[] Rules =
    [
        (["信用", "额度"],
         "SELECT c.name, ca.credit_limit, ca.credit_used, ca.frozen_amount, (ca.credit_limit - ca.credit_used - ca.frozen_amount) AS available_credit, ca.status FROM credit_accounts ca JOIN customers c ON c.id = ca.customer_id ORDER BY available_credit DESC"),
        (["冻结"],
         "SELECT c.name, ca.status, ca.frozen_amount, ca.updated_at FROM credit_accounts ca JOIN customers c ON c.id = ca.customer_id WHERE ca.status = 'Frozen' OR ca.frozen_amount > 0"),
        (["轨迹", "快递", "运输"],
         "SELECT s.tracking_no, s.carrier, e.location, e.description, e.occurred_at FROM shipment_events e JOIN shipments s ON s.id = e.shipment_id ORDER BY e.occurred_at DESC"),
        (["异常", "延误"],
         "SELECT o.order_no, s.tracking_no, s.carrier, s.status FROM shipments s JOIN orders o ON o.id = s.order_id WHERE s.status = 'Exception'"),
        (["物流", "发货"],
         "SELECT o.order_no, s.carrier, s.tracking_no, s.status, s.shipped_at, s.delivered_at FROM shipments s JOIN orders o ON o.id = s.order_id ORDER BY s.shipped_at DESC"),
        (["销量", "卖得", "畅销"],
         "SELECT p.name, SUM(l.quantity) AS total_quantity, SUM(l.quantity * l.unit_price) AS total_revenue FROM order_lines l JOIN products p ON p.id = l.product_id GROUP BY p.name ORDER BY total_revenue DESC"),
        (["产品", "型号"],
         "SELECT sku, name, category, list_price FROM products ORDER BY list_price DESC"),
        (["订单状态", "待审核", "未审核"],
         "SELECT order_no, status, total_amount, created_at FROM orders WHERE status IN ('Created', 'Approved') ORDER BY created_at DESC"),
        (["金额", "最大", "最高"],
         "SELECT o.order_no, c.name, o.total_amount, o.status FROM orders o JOIN customers c ON c.id = o.customer_id ORDER BY o.total_amount DESC"),
        (["订单"],
         "SELECT o.order_no, c.name, o.status, o.total_amount, o.created_at FROM orders o JOIN customers c ON c.id = o.customer_id ORDER BY o.created_at DESC"),
        (["客户", "华东", "华北", "华南", "西南", "华中", "等级"],
         "SELECT name, region, level, created_at FROM customers ORDER BY level, region"),
    ];

    public Task<string> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        LlmOptions options,
        CancellationToken cancellationToken = default)
    {
        var systemPrompt = messages.FirstOrDefault(m => m.Role == "system")?.Content ?? string.Empty;
        var userContent = messages.LastOrDefault(m => m.Role == "user")?.Content ?? string.Empty;

        return Task.FromResult(
            systemPrompt.Contains("NL2SQL", StringComparison.Ordinal)
                ? GenerateSql(userContent)
                : ComposeAnswer(userContent));
    }

    private static string GenerateSql(string userContent)
    {
        if (userContent.Contains("失败原因", StringComparison.Ordinal))
        {
            return "```sql\nSELECT name, region, level FROM customers\n```";
        }

        foreach (var (keywords, sql) in Rules)
        {
            if (keywords.Any(k => userContent.Contains(k, StringComparison.Ordinal)))
            {
                return $"```sql\n{sql}\n```";
            }
        }

        return "抱歉,离线演示模式无法回答这个问题(真实模型模式可以)。试试:客户列表/信用额度/订单状态/物流轨迹/产品销量";
    }

    private static string ComposeAnswer(string userContent)
    {
        var lines = userContent.Split('\n');
        var tableStart = Array.FindIndex(lines, l => l.StartsWith("| ", StringComparison.Ordinal));
        if (tableStart < 0 || userContent.Contains("(无结果)", StringComparison.Ordinal))
        {
            return "查询完成,但没有匹配的记录。可以换个条件再问,比如指定其他客户或时间范围。";
        }

        var rows = lines.Skip(tableStart + 2).TakeWhile(l => l.StartsWith("| ", StringComparison.Ordinal)).ToList();
        var sb = new StringBuilder();
        sb.AppendLine($"查到 {rows.Count} 条记录(离线演示模式):");
        foreach (var row in rows.Take(5))
        {
            var cells = row.Trim('|').Split('|').Select(c => c.Trim());
            sb.AppendLine("· " + string.Join(" | ", cells));
        }

        if (rows.Count > 5)
        {
            sb.AppendLine($"…以及另外 {rows.Count - 5} 条");
        }

        return sb.ToString();
    }
}
