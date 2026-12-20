using System.Diagnostics.Metrics;

namespace eCommerceOnWeb.Backend.Application.Common.Diagnostics;
// <summary>
/// Метрики подсистемы Products (OpenTelemetry Meter).
///
/// Meter регистрируется в Program.cs через
/// <c>AddMeter(ProductsMetrics.MeterName)</c>.
///
/// ВАЖНО — кардинальность: НЕ добавляйте productId / storageKey / imageId
/// в теги. Только ограниченные значения (result / outcome).
/// </summary>
public static class ProductsMetrics
{
    public const string MeterName = "eCommerceOnWeb.Products";

    private static readonly Meter Meter = new(MeterName, "1.0.0");

    /// <summary>
    /// Попытки загрузки изображения.
    /// Тег result: ok | not_found | deleted | discontinued | domain_guard
    ///              | s3_failed | persistence_failed | cancelled.
    /// </summary>
    public static readonly Counter<long> ImageUploads = Meter.CreateCounter<long>(
        name: "products.image.uploads",
        unit: "{upload}",
        description: "Total product image upload attempts by result.");

    /// <summary>
    /// Компенсации (удаление orphan-файла из S3 после сбоя).
    /// Тег outcome: deleted | storage_failed | timed_out.
    /// </summary>
    public static readonly Counter<long> OrphanCleanups = Meter.CreateCounter<long>(
        name: "products.image.orphan_cleanups",
        unit: "{cleanup}",
        description: "Orphan S3 file cleanup attempts by outcome.");

    /// <summary>
    /// Допустимые значения тега <c>result</c> для <see cref="ImageUploads"/>.
    /// Используется в Program.cs для pre-registration нулевых комбинаций —
    /// чтобы счётчики были видны на /metrics с самого старта.
    /// </summary>
    public static readonly string[] ResultValues =
    [
        "ok",
        "not_found",
        "deleted",
        "discontinued",
        "domain_guard",
        "s3_failed",
        "persistence_failed",
        "cancelled"
    ];

    /// <summary>
    /// Допустимые значения тега <c>outcome</c> для <see cref="OrphanCleanups"/>.
    /// </summary>
    public static readonly string[] OutcomeValues =
    [
        "deleted",
        "storage_failed",
        "timed_out"
    ];
}
