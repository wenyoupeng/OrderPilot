namespace OrderPilot.Api;

/// <summary>
/// 自然语言查询请求体。
/// </summary>
/// <param name="Question">用户的自然语言问题。</param>
public sealed record QueryRequest(string Question);
