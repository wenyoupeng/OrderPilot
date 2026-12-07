namespace OrderPilot.Application.Ports;

public sealed class LlmException : Exception
{
    public LlmException(string message)
        : base(message)
    {
    }
}
