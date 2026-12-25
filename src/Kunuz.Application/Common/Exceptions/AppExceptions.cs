namespace Kunuz.Application.Common.Exceptions;

public sealed class NotFoundException(string message) : Exception(message);

public sealed class ConflictException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
