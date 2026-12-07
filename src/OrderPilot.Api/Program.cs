using OrderPilot.Agent.Linking;
using OrderPilot.Agent.Pipeline;
using OrderPilot.Agent.Validation;
using OrderPilot.Api;
using OrderPilot.Application.Ports;
using OrderPilot.Infrastructure.Llm;
using OrderPilot.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetValue<string>("Database:ConnectionString")
    ?? OrderPilotDbInitializer.DefaultConnectionString;
OrderPilotDbInitializer.Initialize(connectionString);

builder.Services.AddSingleton<ISchemaProvider, StaticSchemaProvider>();
builder.Services.AddSingleton<ISqlExecutor>(_ => new SqliteReadOnlyExecutor(connectionString));
builder.Services.AddSingleton<SchemaLinker>();
builder.Services.AddSingleton(sp =>
{
    var tables = sp.GetRequiredService<ISchemaProvider>().GetTables();
    return new SqlValidator(tables.Select(t => t.Name));
});

var llmEndpoint = builder.Configuration.GetValue<string>("Llm:Endpoint");
var llmModel = builder.Configuration.GetValue<string>("Llm:Model") ?? "default";
if (!string.IsNullOrWhiteSpace(llmEndpoint))
{
    builder.Services.AddSingleton<ILlmClient>(_ =>
    {
        var httpClient = new HttpClient { BaseAddress = new Uri(llmEndpoint.TrimEnd('/') + "/") };
        return new OpenAiCompatibleLlmClient(httpClient, llmModel);
    });
}
else
{
    builder.Services.AddSingleton<ILlmClient, DemoLlmClient>();
}

builder.Services.AddSingleton<Nl2SqlPipeline>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapPost("/api/query", async (QueryRequest request, Nl2SqlPipeline pipeline, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Question))
    {
        return Results.BadRequest(new { error = "问题不能为空" });
    }

    var response = await pipeline.RunAsync(request.Question, ct);
    return Results.Ok(response);
});

app.MapGet("/api/schema", (ISchemaProvider provider) => Results.Ok(provider.GetTables()));

app.MapGet("/api/health", () => Results.Ok(new { status = "healthy" }));

app.Run();

public partial class Program;
