using eCommerceOnWeb.Backend.Application;
using eCommerceOnWeb.Backend.Persistence;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.WebApi.Common.Exceptions;
using eCommerceOnWeb.Backend.WebApi.Endpoints;
using Microsoft.EntityFrameworkCore;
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
        // ћиграции Ч только dev. Prod: `dotnet ef database update` в pipeline.
        await context.Database.MigrateAsync();
    }

    // —правочники Ч всегда (prod + dev).
    await ECommerceDbContextSeed.SeedReferenceDataAsync(
        context, loggerFactory);

    // ƒемо-данные Ч только dev.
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

app.Run();

