using Amazon.S3;
using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Domain.Common.Interfaces;
using eCommerceOnWeb.Backend.Persistence.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.Options;
using eCommerceOnWeb.Backend.Persistence.Outbox;
using eCommerceOnWeb.Backend.Persistence.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace eCommerceOnWeb.Backend.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<ECommerceDbContext>(
            (serviceProvider, options) =>
        {
            options.UseNpgsql(
                configuration.GetConnectionString("DefaultConnection"));

            // для интеграционных тестов
            options.AddInterceptors(
                serviceProvider.GetServices<IInterceptor>());
        });

        services.AddScoped<IECommerceDbContext>(
            provider => provider.GetRequiredService<ECommerceDbContext>());

        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped(typeof(IReadRepository<>), typeof(EfRepository<>));

        services.AddScoped<IDbConstraintViolationDetector,
            PostgresConstraintViolationDetector>();

        services.AddOptions<StorageSettings>()
             .Bind(configuration.GetSection(StorageSettings.SectionName))
             .Validate(
                 s => !string.IsNullOrWhiteSpace(s.ServiceUrl),
                 "Storage ServiceUrl is required.")
             .Validate(
                 s => !string.IsNullOrWhiteSpace(s.BucketName),
                 "Storage BucketName is required.")
             .Validate(
                 s => !string.IsNullOrWhiteSpace(s.AccessKey),
                 "Storage AccessKey is required.")
             .Validate(
                 s => !string.IsNullOrWhiteSpace(s.SecretKey),
                 "Storage SecretKey is required.")
             .Validate(
                 s => !string.IsNullOrWhiteSpace(s.PublicBaseUrl),
                 "Storage PublicBaseUrl is required.")
             .ValidateOnStart();

        services.AddSingleton<IAmazonS3>(sp =>
        {
            StorageSettings settings
               = sp.GetRequiredService<IOptions<StorageSettings>>().Value;

            AmazonS3Config config = new AmazonS3Config
            {
                ServiceURL = settings.ServiceUrl,
                AuthenticationRegion = settings.Region,
                ForcePathStyle = true
            };

            return new AmazonS3Client(
                settings.AccessKey,
                settings.SecretKey,
                config);
        });

        services.AddScoped<IStorageService, GarageStorageService>();

        services.AddSingleton<OutboxProcessor>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxProcessor>());

        services.AddSingleton<OutboxCleanupService>();
        services.AddHostedService(sp => sp.GetRequiredService<OutboxCleanupService>());

        return services;
    }
}
