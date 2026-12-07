namespace OrderPilot.Application.Ports;

public sealed record LlmOptions
{
    public double Temperature { get; init; }

    public int MaxTokens { get; init; } = 2048;
}
