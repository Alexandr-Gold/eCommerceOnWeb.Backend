using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Persistence.Options;
using Microsoft.Extensions.Options;

namespace eCommerceOnWeb.Backend.WebApi.Endpoints;

public static class DebugStorageEndpoints
{
    public static IEndpointRouteBuilder MapDebugStorageEndpoints(
        this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/debug");

        group.MapGet("/storage-settings", (
            IOptions<StorageSettings> options) =>
        {
            StorageSettings settings = options.Value;

            return Results.Ok(new
            {
                settings.ServiceUrl,
                settings.Region,
                settings.BucketName,
                settings.PublicBaseUrl,
                HasAccessKey = !string.IsNullOrWhiteSpace(settings.AccessKey),
                HasSecretKey = !string.IsNullOrWhiteSpace(settings.SecretKey)
            });
        });

        group.MapPost("/storage/upload", async (
            IFormFile file,
            IStorageService storageService,
            CancellationToken cancellationToken) =>
        {
            if (file is null || file.Length == 0)
                return Results.BadRequest("File is empty.");

            await using Stream stream = file.OpenReadStream();

            Application.Common.Models.StorageUploadResult result = await storageService.UploadAsync(
                stream,
                file.FileName,
                file.ContentType,
                "products",
                cancellationToken);

            return Results.Ok(result);
        })
        .DisableAntiforgery();

        return app;
    }
}
