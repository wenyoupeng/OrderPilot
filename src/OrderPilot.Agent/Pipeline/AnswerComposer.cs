using System.Text;
using OrderPilot.Application.Ports;

namespace OrderPilot.Agent.Pipeline;

/// <summary>
/// 答案合成器:把结构化查询结果渲染给 LLM,生成面向业务用户的自然语言回答。
/// 合成失败时降级为 markdown 表格直出 —— 可用性优先,用户不应因合成失败而看不到数据。
/// </summary>
public static class AnswerComposer
{
    /// <summary>
    /// 调用 LLM 合成中文回答。
    /// </summary>
    /// <param name="llmClient">LLM 客户端端口。</param>
    /// <param name="question">原始自然语言问题。</param>
    /// <param name="result">SQL 执行结果。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>合成后的中文回答。</returns>
    public static async Task<string> ComposeAsync(
        ILlmClient llmClient,
        string question,
        SqlResult result,
        CancellationToken cancellationToken)
    {
        var tableText = RenderRowsAsMarkdown(result);
        var messages = new List<ChatMessage>
        {
            ChatMessage.System(
                "你是企业订单助手,根据查询结果用简洁的中文回答用户问题。" +
                "直接给结论,金额带千分位,不超过3句话,不要提及SQL或技术细节。"),
            ChatMessage.User($"问题: {question}\n\n查询结果:\n{tableText}"),
        };

        try
        {
            return await llmClient.CompleteAsync(
                messages, new LlmOptions { Temperature = 0.3, MaxTokens = 512 }, cancellationToken);
        }
        catch (LlmException)
        {
            return $"查询成功,共 {result.RowCount} 条记录:\n{tableText}";
        }
    }

    private static string RenderRowsAsMarkdown(SqlResult result)
    {
        if (result.RowCount == 0)
        {
            return "(无结果)";
        }

        var sb = new StringBuilder();
        sb.AppendLine("| " + string.Join(" | ", result.Columns) + " |");
        sb.AppendLine("|" + string.Join("|", result.Columns.Select(_ => "---")) + "|");
        foreach (var row in result.Rows.Take(20))
        {
            sb.AppendLine("| " + string.Join(" | ", row.Select(v => v?.ToString() ?? "NULL")) + " |");
        }

        return sb.ToString();
    }
}
