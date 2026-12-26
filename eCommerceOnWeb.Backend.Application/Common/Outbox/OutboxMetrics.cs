using System.Diagnostics.Metrics;

namespace eCommerceOnWeb.Backend.Application.Common.Outbox;

/// <summary>
/// Метрики Transactional Outbox (OpenTelemetry Meter).
///
/// Meter регистрируется в Program.cs через
/// <c>AddMeter(OutboxMetrics.MeterName)</c>.
///
/// ВАЖНО — кардинальность: в тегах используются только ограниченные значения
/// (result). Идентификаторы сообщений и полные имена типов не передаются.
/// </summary>
public static class OutboxMetrics
{
    public const string MeterName = "eCommerceOnWeb.Outbox";

    private static readonly Meter Meter = new(MeterName, "1.0.0");

    /// <summary>
    /// Результаты обработки сообщений outbox.
    /// Тег result: processed | failed | dead_lettered.
    ///
    /// Каждая попытка обработки сообщения инкрементит счётчик один раз:
    /// - успех — "processed";
    /// - ошибка с RetryCount &lt; MaxRetries — "failed";
    /// - ошибка с RetryCount &gt;= MaxRetries — "dead_lettered".
    /// </summary>
    public static readonly Counter<long> MessagesHandled = Meter.CreateCounter<long>(
        name: "outbox.messages.handled",
        unit: "{message}",
        description: "Total outbox messages handled by outcome.");

    /// <summary>
    /// Количество старых обработанных сообщений, удалённых фоновой очисткой.
    /// </summary>
    public static readonly Counter<long> MessagesCleanedUp = Meter.CreateCounter<long>(
        name: "outbox.messages.cleaned_up",
        unit: "{message}",
        description: "Total processed outbox messages deleted by retention cleanup.");

    /// <summary>
    /// Допустимые значения тега <c>result</c> для pre-registration нулей в Program.cs.
    /// </summary>
    public static readonly string[] ResultValues =
    [
        "processed",
        "failed",
        "dead_lettered"
    ];

    private static ObservableGauge<long>? _pendingGauge;

    /// <summary>
    /// Регистрирует ObservableGauge <c>outbox.messages.pending</c>, вычисляющий
    /// текущее число необработанных сообщений (не dead-letter) при каждом скрейпе /metrics.
    ///
    /// Callback синхронный — вызывается в момент scrape. DB-count по partial index
    /// (WHERE processed_on_utc IS NULL) быстрый; для MVP — допустимо.
    /// </summary>
    public static void RegisterPendingGauge(Func<long> observePending)
    {
        ArgumentNullException.ThrowIfNull(observePending);

        _pendingGauge ??= Meter.CreateObservableGauge(
            name: "outbox.messages.pending",
            observeValue: observePending,
            unit: "{message}",
            description: "Current number of unprocessed outbox messages awaiting delivery.");
    }
}
