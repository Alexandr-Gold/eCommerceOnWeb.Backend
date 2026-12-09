using eCommerceOnWeb.Backend.Application;
using eCommerceOnWeb.Backend.Persistence;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.WebApi.Common.Exceptions;
using eCommerceOnWeb.Backend.WebApi.Endpoints;
using Microsoft.EntityFrameworkCore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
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

    await context.Database.MigrateAsync();

    ILoggerFactory loggerFactory =
        scope.ServiceProvider.GetRequiredService<ILoggerFactory>();

    await ECommerceDbContextSeed.SeedAsync(
        context,
        loggerFactory);
}

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

