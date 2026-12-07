using OrderPilot.Agent.Linking;
using OrderPilot.Agent.Validation;
using OrderPilot.Application.Ports;

namespace OrderPilot.Agent.Pipeline;

/// <summary>
/// NL2SQL 主流水线 —— 整个项目的核心资产。
///
/// 五阶段 + 自我修正回路:
///   问题 → Schema Linking → SQL生成(LLM) → 确定性安全校验 → 只读执行 → 答案合成(LLM)
///                ↑____________ 校验失败/执行异常时携带错误反馈重试 ____________│
///
/// 关键工程决策:
///  - 安全校验是确定性代码而非 LLM 自证:模型输出不可信,安全边界必须硬控制
///  - self-correction 最多 2 次:有界重试,防止 token 烧钱死循环
///  - 每个阶段产生 TraceStep:可观测性不是事后补丁,而是管线的一等公民
/// </summary>
public sealed class Nl2SqlPipeline
{
    private const int MaxAttempts = 3;

    private readonly SchemaLinker _schemaLinker;
    private readonly SqlValidator _sqlValidator;
    private readonly ILlmClient _llmClient;
    private readonly ISqlExecutor _sqlExecutor;

    public Nl2SqlPipeline(
        SchemaLinker schemaLinker,
        SqlValidator sqlValidator,
        ILlmClient llmClient,
        ISqlExecutor sqlExecutor)
    {
        _schemaLinker = schemaLinker;
        _sqlValidator = sqlValidator;
        _llmClient = llmClient;
        _sqlExecutor = sqlExecutor;
    }

    public async Task<Nl2SqlResponse> RunAsync(string question, CancellationToken cancellationToken = default)
    {
        var trace = new List<TraceStep>();

        var linkedTables = _schemaLinker.Link(question);
        trace.Add(new TraceStep("schema_linking", $"选中 {linkedTables.Count} 张表: {string.Join(", ", linkedTables.Select(t => t.Name))}"));

        var systemPrompt = SqlPromptBuilder.BuildSystemPrompt(linkedTables);
        string? feedback = null;
        string? lastSql = null;
        SqlResult? result = null;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var messages = new List<ChatMessage> { ChatMessage.System(systemPrompt) };
            var userContent = feedback is null
                ? $"问题: {question}"
                : $"问题: {question}\n\n上一次生成的SQL:\n{lastSql}\n\n失败原因: {feedback}\n请修正后重新生成。";
            messages.Add(ChatMessage.User(userContent));

            string llmResponse;
            try
            {
                llmResponse = await _llmClient.CompleteAsync(
                    messages, new LlmOptions { Temperature = 0.0 }, cancellationToken);
            }
            catch (LlmException ex)
            {
                trace.Add(new TraceStep("sql_generation", $"第 {attempt} 次 LLM 调用失败: {ex.Message}"));
                return Nl2SqlResponse.Failure("模型服务暂时不可用,请稍后重试", trace);
            }

            var sql = SqlExtractor.Extract(llmResponse);
            if (sql is null)
            {
                trace.Add(new TraceStep("sql_generation", $"第 {attempt} 次生成:未能从响应中提取SQL"));
                feedback = "你的回复中没有可提取的SQL语句,请严格用 ```sql 代码块输出";
                continue;
            }

            lastSql = sql;
            trace.Add(new TraceStep("sql_generation", $"第 {attempt} 次生成: {sql}"));

            var validation = _sqlValidator.Validate(sql);
            if (!validation.IsValid)
            {
                trace.Add(new TraceStep("sql_validation", $"校验拒绝: {validation.RejectionReason}"));
                feedback = $"SQL未通过安全校验: {validation.RejectionReason}";
                continue;
            }

            trace.Add(new TraceStep("sql_validation", "校验通过(只读单语句/表白名单)"));

            try
            {
                result = await _sqlExecutor.ExecuteReadOnlyAsync(sql, cancellationToken);
                trace.Add(new TraceStep("sql_execution", $"执行成功,返回 {result.RowCount} 行"));
                break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                trace.Add(new TraceStep("sql_execution", $"第 {attempt} 次执行报错: {ex.Message}"));
                feedback = $"SQL执行报错: {ex.Message}";
            }
        }

        if (result is null)
        {
            return Nl2SqlResponse.Failure("多次尝试后仍未能生成可执行的正确SQL,请换个问法试试", trace, lastSql);
        }

        var answer = await AnswerComposer.ComposeAsync(_llmClient, question, result, cancellationToken);
        trace.Add(new TraceStep("answer_composition", "答案合成完成"));

        return new Nl2SqlResponse(true, answer, lastSql, result, trace);
    }
}
