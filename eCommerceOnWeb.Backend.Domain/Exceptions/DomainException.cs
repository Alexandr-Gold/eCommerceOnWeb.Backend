namespace eCommerceOnWeb.Backend.Domain.Exceptions;

public sealed class DomainException : Exception
{
    public string Code { get; }

    public DomainException(string code, string message) : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);   // ← валидация
        Code = code;
    }

    // Backward-compat для существующих throw без кода.
    // TODO: мигрировать на код при касании файла.
    public DomainException(string message)
        : this("Domain.Unknown", message) { }
}
