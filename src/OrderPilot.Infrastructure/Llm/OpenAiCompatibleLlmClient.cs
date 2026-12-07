using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using OrderPilot.Application.Ports;

namespace OrderPilot.Infrastructure.Llm;

/// <summary>
/// OpenAI 兼容协议客户端(chat/completions)。
/// 任何实现该协议的推理服务都能接入:本地 magpie 代理、vLLM、Ollama、DeepSeek、Azure OpenAI。
/// 手写 HTTP 而非引入厂商 SDK 的理由:协议透明、零黑盒、排障时每一步可见。
/// </summary>
public sealed class OpenAiCompatibleLlmClient : ILlmClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _httpClient;
    private readonly string _model;

    public OpenAiCompatibleLlmClient(HttpClient httpClient, string model)
    {
        _httpClient = httpClient;
        _model = model;
    }

    public async Task<string> CompleteAsync(
        IReadOnlyList<ChatMessage> messages,
        LlmOptions options,
        CancellationToken cancellationToken = default)
    {
        var requestBody = new
        {
            model = _model,
            messages = messages.Select(m => new { role = m.Role, content = m.Content }).ToArray(),
            temperature = options.Temperature,
            max_tokens = options.MaxTokens,
        };

        using var response = await _httpClient.PostAsJsonAsync(
            "v1/chat/completions", requestBody, JsonOptions, cancellationToken);

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new LlmException($"LLM 服务返回 {(int)response.StatusCode}: {body[..Math.Min(body.Length, 300)]}");
        }

        using var document = JsonDocument.Parse(body);
        var content = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new LlmException("LLM 返回内容为空");
        }

        return content;
    }
}
