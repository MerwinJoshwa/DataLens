namespace DataLens.Domain.Exceptions;

public abstract class DomainException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class NotFoundException(string message) : DomainException(message, 404);
public sealed class UnauthorizedAppException(string message) : DomainException(message, 401);
public sealed class ForbiddenException(string message) : DomainException(message, 403);
public sealed class ConflictException(string message) : DomainException(message, 409);
public sealed class BadRequestAppException(string message) : DomainException(message, 400);
