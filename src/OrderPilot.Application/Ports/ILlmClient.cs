namespace OrderPilot.Application.Ports;

/// <summary>
/// LLM 客户端端口。面向 OpenAI 兼容协议抽象,本地 magpie 代理、DeepSeek、vLLM 等均可接入。
/// 定义为端口(接口)是为了让 NL2SQL 管线不依赖具体厂商 SDK —— 六边形架构的"驱动端口"。
/// </summary>
public interface ILlmClient
{
    /// <summary>
    /// 发送一轮对话补全请求,返回 assistant 消息文本。
    /// </summary>
    /// <param name="messages">完整对话历史,含 system/user/assistant 角色。</param>
    /// <param name="options">采样参数(temperature 等),生成 SQL 时应为 0 以保证确定性。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>assistant 角色的回复文本。</returns>
    Task<string> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        LlmOptions options,
        CancellationToken cancellationToken = default);
}
