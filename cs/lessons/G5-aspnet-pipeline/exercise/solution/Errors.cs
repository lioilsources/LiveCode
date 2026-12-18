// Doménové chyby — záměrně bez ASP.NET Core. O HTTP nevědí nic.
//
// Tenhle soubor NEMĚŇ.

/// <summary>Společný předek: HTTP vrstvě stačí jeden IExceptionHandler.</summary>
public abstract class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class NotFoundException(string entity, string id)
    : DomainException("NOT_FOUND", $"{entity} {id} not found")
{
    public string Entity { get; } = entity;
    public string EntityId { get; } = id;
}

public sealed class AccessDeniedException(string message) : DomainException("FORBIDDEN", message);
