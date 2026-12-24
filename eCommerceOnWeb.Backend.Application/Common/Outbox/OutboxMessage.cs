using eCommerceOnWeb.Backend.Domain.Common;
using System.Text.Json;

namespace eCommerceOnWeb.Backend.Application.Common.Outbox;

/// <summary>
/// Строка transactional outbox: одно доменное событие, сохранённое в той же
/// транзакции, что и бизнес-изменение (см. ECommerceDbContext.SaveChangesAsync).
/// Фоновый OutboxProcessor (отдельный PR) читает необработанные строки
/// и публикует событие через IPublisher (MediatR).
/// </summary>
public sealed class OutboxMessage
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        // STJ constructor parameter binding — case-insensitive; для единообразия.
        PropertyNameCaseInsensitive = true,
    };

    public Guid Id { get; private set; }
    public string Type { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public DateTime OccurredOnUtc { get; private set; }
    public DateTime? ProcessedOnUtc { get; private set; }
    public string? Error { get; private set; }
    public int RetryCount { get; private set; }

    private OutboxMessage() { } // EF Core

    private OutboxMessage(
        Guid id,
        string type,
        string content,
        DateTime occurredOnUtc)
    {
        Id = id;
        Type = type;
        Content = content;
        OccurredOnUtc = occurredOnUtc;
    }

    public static OutboxMessage FromDomainEvent(DomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        Type type = domainEvent.GetType();
        string content = JsonSerializer.Serialize(domainEvent, type, JsonOptions);

        return new OutboxMessage(
            id: domainEvent.EventId,
            type: type.AssemblyQualifiedName!,
            content: content,
            occurredOnUtc: domainEvent.OccurredOnUtc);
    }

    public DomainEvent ToDomainEvent()
    {
        // Полное имя с версией сборки (AssemblyQualifiedName).
        // При обновлении версии сборки Type.GetType может вернуть null → dead-letter.
        System.Type? type = System.Type.GetType(Type);
        if (type is null)
            throw new InvalidOperationException(
                $"Не удалось разрешить тип события '{Type}'.");

        DomainEvent? domainEvent =
            (DomainEvent?)JsonSerializer.Deserialize(Content, type, JsonOptions);

        if (domainEvent is null)
            throw new InvalidOperationException(
                $"Не удалось десериализовать событие '{Type}'.");

        // STJ для derived record'а вызывает primary ctor → base() parameterless →
        // НОВЫЕ EventId / OccurredOnUtc. Перезаписываем сохранёнными значениями
        // (EventId = OutboxMessage.Id — ключ идемпотентности; OccurredOnUtc — исходный).
        return domainEvent with
        {
            EventId = Id,
            OccurredOnUtc = OccurredOnUtc,
        };

    }
    /// <summary>Максимальная длина текста ошибки (чтобы не раздувать строку в БД).</summary>
    private const int MaxErrorLength = 2000;

    /// <summary>
    /// Отмечает сообщение обработанным. Ошибка (если была с прошлых попыток) очищается.
    /// </summary>
    public void MarkProcessed(DateTime processedOnUtc)
    {
        ProcessedOnUtc = processedOnUtc;
        Error = null;
    }

    /// <summary>
    /// Отмечает неудачную попытку обработки: инкремент <see cref="RetryCount"/>,
    /// запись <see cref="Error"/> (обрезка до <see cref="MaxErrorLength"/>).
    /// Когда <see cref="RetryCount"/> достигнет MaxRetries — сообщение больше
    /// не выбирается (<c>WHERE retry_count &lt; MaxRetries</c>) — dead-letter,
    /// ручной review.
    /// </summary>
    public void MarkFailed(string error)
    {
        RetryCount++;
        Error = error.Length > MaxErrorLength
            ? error[..MaxErrorLength]
            : error;
    }
}

