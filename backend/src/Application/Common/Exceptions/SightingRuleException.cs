namespace Application.Common.Exceptions;

public sealed class SightingRuleException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
