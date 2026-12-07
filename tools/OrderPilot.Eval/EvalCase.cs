using System.Text.Json.Serialization;

internal sealed record EvalCase(
    string Id,
    string Difficulty,
    string Question,
    [property: JsonPropertyName("gold_sql")] string GoldSql);
