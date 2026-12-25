namespace Kunuz.Application.Common.Exceptions;

public sealed class NotFoundException(string message) : Exception(message);

public sealed class ConflictException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class FileTooLargeException(string message) : Exception(message);

/// <summary>The image host is misconfigured or failing. The message is for logs, not for clients.</summary>
public sealed class StorageUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
