namespace SplitGuru.Domain.Exceptions;

public abstract class DomainException : Exception
{
    public string Code { get; }

    protected DomainException(string code, string message) : base(message)
    {
        Code = code;
    }
}

public sealed class ValidationDomainException : DomainException
{
    public ValidationDomainException(string message, string code = "validation_error")
        : base(code, message) { }
}

public sealed class NotFoundDomainException : DomainException
{
    public NotFoundDomainException(string message, string code = "not_found")
        : base(code, message) { }
}

public sealed class ForbiddenDomainException : DomainException
{
    public ForbiddenDomainException(string message, string code = "forbidden")
        : base(code, message) { }
}

public sealed class ConflictDomainException : DomainException
{
    public ConflictDomainException(string message, string code = "conflict")
        : base(code, message) { }
}
