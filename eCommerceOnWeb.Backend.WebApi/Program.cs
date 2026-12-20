using eCommerceOnWeb.Backend.Application;
using eCommerceOnWeb.Backend.Application.Common.Diagnostics;
using eCommerceOnWeb.Backend.Persistence;
using eCommerceOnWeb.Backend.Persistence.Contexts;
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
    }

    // Справочники — всегда (prod + dev).
    await ECommerceDbContextSeed.SeedReferenceDataAsync(
        context, loggerFactory);

    // Демо-данные — только dev.
    if (app.Environment.IsDevelopment())
    {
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

// Pre - registration: инициализируем все комбинации тегов нулями,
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

app.Run();

