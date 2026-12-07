namespace OrderPilot.Agent.Validation;

public sealed record SqlValidationResult(bool IsValid, string? RejectionReason)
{
    public static SqlValidationResult Accept() => new(true, null);

    public static SqlValidationResult Reject(string reason) => new(false, reason);
}
