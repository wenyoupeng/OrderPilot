using System.Text.Json;
using Microsoft.Data.Sqlite;
using OrderPilot.Agent.Linking;
using OrderPilot.Agent.Pipeline;
using OrderPilot.Agent.Validation;
using OrderPilot.Application.Ports;
using OrderPilot.Infrastructure.Llm;
using OrderPilot.Infrastructure.Persistence;

// NL2SQL 测评器:用 Execution Accuracy 指标衡量管线端到端准确率。
//
// 指标定义:生成的 SQL 执行结果与金标 SQL 执行结果一致(行级无序比较)即为正确。
// 为什么不用 Exact Match:同一个问题存在无数等价 SQL 写法,字符串比对会大量误杀,
// 学术界(Spider/BIRD)已公认 Execution Accuracy 为主指标。
//
// 用法:
//   dotnet run --project tools/OrderPilot.Eval -- --endpoint http://localhost:8000 --model my-model
//   不传 endpoint 时使用内置 DemoLlmClient(只能跑通流程,分数不代表真实模型水平)
var endpoint = GetArg(args, "--endpoint");
var model = GetArg(args, "--model") ?? "default";
var datasetPath = GetArg(args, "--dataset") ?? "eval/nl2sql_evalset.json";
var connectionString = GetArg(args, "--db") ?? OrderPilotDbInitializer.DefaultConnectionString;

OrderPilotDbInitializer.Initialize(connectionString);

ILlmClient llm = endpoint is not null
    ? new OpenAiCompatibleLlmClient(new HttpClient { BaseAddress = new Uri(endpoint.TrimEnd('/') + "/") }, model)
    : new DemoLlmClient();

var schemaProvider = new StaticSchemaProvider();
var pipeline = new Nl2SqlPipeline(
    new SchemaLinker(schemaProvider),
    new SqlValidator(schemaProvider.GetTables().Select(t => t.Name)),
    llm,
    new SqliteReadOnlyExecutor(connectionString));

var executor = new SqliteReadOnlyExecutor(connectionString);
var dataset = JsonSerializer.Deserialize<List<EvalCase>>(await File.ReadAllTextAsync(datasetPath), EvalJson.Options)
    ?? throw new InvalidOperationException("测评集为空");

Console.WriteLine($"共 {dataset.Count} 条测评用例,开始执行...\n");

var results = new List<(EvalCase Case, bool Pass, string Note)>();
foreach (var evalCase in dataset)
{
    var response = await pipeline.RunAsync(evalCase.Question);
    if (!response.Success || response.Sql is null)
    {
        results.Add((evalCase, false, "管线失败: " + response.Answer[..Math.Min(40, response.Answer.Length)]));
        continue;
    }

    try
    {
        var generatedResult = await executor.ExecuteReadOnlyAsync(response.Sql);
        var goldResult = await executor.ExecuteReadOnlyAsync(evalCase.GoldSql);
        var pass = ResultEquals(generatedResult, goldResult);
        results.Add((evalCase, pass, pass ? string.Empty : "结果与金标不一致"));
    }
    catch (SqliteException ex)
    {
        results.Add((evalCase, false, "执行异常: " + ex.Message[..Math.Min(40, ex.Message.Length)]));
    }
}

foreach (var group in results.GroupBy(r => r.Case.Difficulty))
{
    var pass = group.Count(r => r.Pass);
    Console.WriteLine($"{group.Key,-10} {pass}/{group.Count()}  ({100.0 * pass / group.Count():F0}%)");
}

var totalPass = results.Count(r => r.Pass);
Console.WriteLine($"\n总 Execution Accuracy: {totalPass}/{results.Count} ({100.0 * totalPass / results.Count:F1}%)");

Console.WriteLine("\n失败明细:");
foreach (var (c, pass, note) in results.Where(r => !r.Pass))
{
    Console.WriteLine($"  [{c.Id}] {c.Question} -- {note}");
}

return results.All(r => r.Pass) ? 0 : 1;

static string? GetArg(string[] args, string name)
{
    var index = Array.IndexOf(args, name);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

static bool ResultEquals(SqlResult a, SqlResult b)
{
    static string Normalize(SqlResult r) =>
        string.Join("\n", r.Rows
            .Select(row => string.Join("|", row.Select(v => v?.ToString() ?? "NULL")))
            .Order(StringComparer.Ordinal));

    return Normalize(a) == Normalize(b);
}
