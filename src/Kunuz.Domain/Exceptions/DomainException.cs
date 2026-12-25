namespace Kunuz.Domain.Exceptions;

/// <summary>A business rule was violated. <see cref="Code"/> is part of the API contract.</summary>
public class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>The request is well formed but conflicts with the order's current status.</summary>
public sealed class InvalidStatusTransitionException(string message)
    : DomainException("INVALID_STATUS_TRANSITION", message);
