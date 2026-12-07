using FluentAssertions;
using OrderPilot.Agent.Linking;
using OrderPilot.Agent.Pipeline;
using OrderPilot.Agent.Validation;
using OrderPilot.Application.Ports;
using Xunit;

namespace OrderPilot.UnitTests;

/// <summary>
/// 管线编排测试:用 Fake 端口替代真实 LLM 与数据库 —— 六边形架构的可测试性收益。
/// 重点验证 self-correction 回路:首次生成非法 SQL 时,管线必须携带错误反馈重试。
/// </summary>
public sealed class Nl2SqlPipelineTests
{
    private sealed class FakeLlmClient : ILlmClient
    {
        private readonly Queue<string> _responses;
        public List<IReadOnlyList<ChatMessage>> CapturedMessages { get; } = [];

        public FakeLlmClient(IEnumerable<string> responses)
        {
            _responses = new Queue<string>(responses);
        }

        public Task<string> CompleteAsync(
            IReadOnlyList<ChatMessage> messages, LlmOptions options, CancellationToken cancellationToken = default)
        {
            CapturedMessages.Add(messages);
            if (_responses.Count == 0)
            {
                throw new LlmException("没有更多预设回复");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }

    private sealed class FakeExecutor : ISqlExecutor
    {
        private static readonly SqlResult OneRow = new(["cnt"], [[1L]]);

        public Task<SqlResult> ExecuteReadOnlyAsync(string sql, CancellationToken cancellationToken = default) =>
            Task.FromResult(OneRow);
    }

    private sealed class FakeSchemaProvider : ISchemaProvider
    {
        public IReadOnlyList<TableSchema> GetTables() =>
            [new TableSchema("orders", "订单表", []), new TableSchema("customers", "客户表", [])];

        public string GetDdlScript() => string.Empty;
    }

    private static Nl2SqlPipeline CreatePipeline(ILlmClient llm)
    {
        var provider = new FakeSchemaProvider();
        return new Nl2SqlPipeline(
            new SchemaLinker(provider),
            new SqlValidator(["orders", "customers"]),
            llm,
            new FakeExecutor());
    }

    [Fact]
    public async Task Run_ValidSqlFirstTry_Succeeds()
    {
        var llm = new FakeLlmClient(["```sql\nSELECT id FROM orders\n```", "查询结果如下"]);

        var response = await CreatePipeline(llm).RunAsync("查订单");

        response.Success.Should().BeTrue();
        response.Sql.Should().Contain("SELECT");
        response.Trace.Select(t => t.Stage).Should().Contain("sql_validation");
    }

    [Fact]
    public async Task Run_InvalidSqlThenValid_RetriesWithFeedback()
    {
        var llm = new FakeLlmClient([
            "```sql\nDELETE FROM orders\n```",
            "```sql\nSELECT id FROM orders\n```",
            "查询结果如下",
        ]);

        var response = await CreatePipeline(llm).RunAsync("查订单");

        response.Success.Should().BeTrue();
        var secondRound = llm.CapturedMessages[1];
        secondRound.Last().Content.Should().Contain("未通过安全校验");
    }

    [Fact]
    public async Task Run_AlwaysInvalidSql_FailsAfterMaxAttempts()
    {
        var llm = new FakeLlmClient([
            "```sql\nDROP TABLE orders\n```",
            "```sql\nDROP TABLE orders\n```",
            "```sql\nDROP TABLE orders\n```",
        ]);

        var response = await CreatePipeline(llm).RunAsync("查订单");

        response.Success.Should().BeFalse();
        llm.CapturedMessages.Should().HaveCount(3, "重试必须有界,防止无限烧钱");
    }

    [Fact]
    public async Task Run_LlmUnavailable_ReturnsGracefulFailure()
    {
        var llm = new FakeLlmClient([]);

        var response = await CreatePipeline(llm).RunAsync("查订单");

        response.Success.Should().BeFalse();
        response.Answer.Should().Contain("不可用");
    }

    [Fact]
    public async Task Run_ResponseWithoutSql_Retries()
    {
        var llm = new FakeLlmClient([
            "我不知道怎么回答",
            "```sql\nSELECT id FROM orders\n```",
            "查询结果如下",
        ]);

        var response = await CreatePipeline(llm).RunAsync("查订单");

        response.Success.Should().BeTrue();
    }
}
