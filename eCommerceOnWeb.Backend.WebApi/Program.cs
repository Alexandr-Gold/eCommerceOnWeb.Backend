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


// V1
//-------------------------------------------------
//using Amazon.S3;
//using Amazon.S3.Model;
//using eCommerceOnWeb.Backend.Application;
//using eCommerceOnWeb.Backend.Application.Common.Interfaces;
//using eCommerceOnWeb.Backend.Persistence;
//using eCommerceOnWeb.Backend.Persistence.Contexts;
//using eCommerceOnWeb.Backend.Persistence.Options;
//using eCommerceOnWeb.Backend.Persistence.Services;
//using eCommerceOnWeb.Backend.WebApi.Common.Exceptions;
//using Microsoft.EntityFrameworkCore;
//using Microsoft.Extensions.Options;
//;

//WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

//// 2. Стандартные сервисы API
//builder.Services.AddControllers();
//builder.Services.AddEndpointsApiExplorer();
//builder.Services.AddSwaggerGen();

//builder.Services
//    .AddApplication()
//    .AddPersistence(builder.Configuration);

//builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
//builder.Services.AddProblemDetails();

//builder.Services.AddHttpContextAccessor();

//WebApplication app = builder.Build();

//// Настройки Middleware (Swagger, Routing, Endpoints) остаются ниже без изменений
//if (app.Environment.IsDevelopment())
//{
//    app.UseSwagger();
//    app.UseSwaggerUI();
//}

//// Development diagnostics
//if (app.Environment.IsDevelopment())
//{
//    app.MapGet("/debug/storage-settings", (
//        IOptions<StorageSettings> options) =>
//    {
//        StorageSettings settings = options.Value;

//        return Results.Ok(new
//        {
//            settings.ServiceUrl,
//            settings.Region,
//            settings.BucketName,
//            settings.PublicBaseUrl,

//            HasAccessKey =
//                !string.IsNullOrWhiteSpace(settings.AccessKey),

//            HasSecretKey =
//                !string.IsNullOrWhiteSpace(settings.SecretKey)
//        });
//    });

//    app.MapPost("/debug/storage/upload", async (
//       IFormFile file,
//       IAmazonS3 s3,
//       StorageUrlService storageUrlService,
//       IOptions<StorageSettings> options,
//       CancellationToken cancellationToken) =>
//    {
//        if (file is null || file.Length == 0)
//            return Results.BadRequest("File is empty.");

//        string storageKey = storageUrlService.GenerateStorageKey(file.FileName, "products");

//        await using Stream stream = file.OpenReadStream();

//        PutObjectRequest request = new PutObjectRequest
//        {
//            BucketName = options.Value.BucketName,
//            Key = storageKey,
//            InputStream = stream,
//            ContentType = string.IsNullOrWhiteSpace(file.ContentType)
//        ? "application/octet-stream"
//        : file.ContentType,

//            // Garage S3 compatibility
//            UseChunkEncoding = false
//        };

//        await s3.PutObjectAsync(request, cancellationToken);

//        return Results.Ok(new
//        {
//            StorageKey = storageKey,
//            PublicUrl = storageUrlService.GetPublicUrl(storageKey)
//        });
//    })
//    .DisableAntiforgery();
//}

//using (IServiceScope scope = app.Services.CreateScope())
//{
//    ECommerceDbContext context =
//        scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

//    await context.Database.MigrateAsync();

//    ILoggerFactory loggerFactory =
//    scope.ServiceProvider.GetRequiredService<ILoggerFactory>();

//    await ECommerceDbContextSeed.SeedAsync(
//        context,
//        loggerFactory);
//}

//app.UseExceptionHandler();
//app.UseHttpsRedirection();
//app.UseStaticFiles();
//app.UseAuthentication();
//app.UseAuthorization();
//app.MapControllers();

//app.Run();