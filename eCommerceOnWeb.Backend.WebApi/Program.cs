using eCommerceOnWeb.Backend.Application;
using eCommerceOnWeb.Backend.Application.Common.Diagnostics;
using eCommerceOnWeb.Backend.Application.Common.Outbox;
using eCommerceOnWeb.Backend.Persistence;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.Outbox;
using eCommerceOnWeb.Backend.WebApi.Common.Exceptions;
using eCommerceOnWeb.Backend.WebApi.Endpoints;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using System.Text.Json.Serialization;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters
            .Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services
    .AddApplication()
    .AddPersistence(builder.Configuration);

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();

builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics =>
    {
        metrics
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddMeter(ProductsMetrics.MeterName)
            .AddMeter(OutboxMetrics.MeterName)
            .AddPrometheusExporter();   // ← обязательно
    });

WebApplication app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    app.MapDebugStorageEndpoints();
}

using (IServiceScope scope = app.Services.CreateScope())
{
    ECommerceDbContext context =
        scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

    ILoggerFactory loggerFactory =
        scope.ServiceProvider.GetRequiredService<ILoggerFactory>();

    if (app.Environment.IsDevelopment())
    {
        // Миграции — только dev. Prod: `dotnet ef database update` в pipeline.
        await context.Database.MigrateAsync();

        // Демо-данные (Category, Brand, Product, Image) — только dev.
        // В prod категории/бренды/товары создаются контент-менеджером
        // через Admin API (POST /api/admin/categories, /api/admin/brands, ...).
        await ECommerceDbContextSeed.SeedDemoDataAsync(
            context, loggerFactory);
    }
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseStaticFiles();
//app.UseAuthentication();
//app.UseAuthorization();
app.MapControllers();
app.MapPrometheusScrapingEndpoint();

// ObservableGauge outbox.messages.pending: sync DB count на каждый scrape /metrics.
// Частичный индекс ix_outbox_messages_unprocessed (WHERE processed_on_utc IS NULL)
// делает count быстрым. Для MVP — допустимо (один запрос раз в ~15 с scrape).
OutboxMetrics.RegisterPendingGauge(() =>
{
    using IServiceScope scope = app.Services.CreateScope();
    ECommerceDbContext db =
        scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

    return db.OutboxMessages.LongCount(m =>
        m.ProcessedOnUtc == null && m.RetryCount < OutboxProcessor.MaxRetries);
});

// Pre-registration: инициализируем все комбинации тегов нулями,
// чтобы метрики сразу отображались на /metrics с момента старта приложения.
foreach (string result in ProductsMetrics.ResultValues)
{
    ProductsMetrics.ImageUploads.Add(0,
        new KeyValuePair<string, object?>("result", result));
}

foreach (string outcome in ProductsMetrics.OutcomeValues)
{
    ProductsMetrics.OrphanCleanups.Add(0,
        new KeyValuePair<string, object?>("outcome", outcome));
}

foreach (string result in OutboxMetrics.ResultValues)
{
    OutboxMetrics.MessagesHandled.Add(0,
        new KeyValuePair<string, object?>("result", result));
}

OutboxMetrics.MessagesCleanedUp.Add(0);

app.Run();
