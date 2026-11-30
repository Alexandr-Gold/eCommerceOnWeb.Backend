using eCommerceOnWeb.Backend.Application;
using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;

internal sealed class TestServiceProvider : IAsyncDisposable
{
    private readonly ServiceProvider _root;

    public TestServiceProvider(IConfiguration configuration)
    {
        ServiceCollection services = new();

        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Warning);
        });

        services.AddSingleton(configuration);

        services.AddSingleton<SaveChangesTestBarrier>();

        services.AddScoped<IInterceptor, SaveChangesTestBarrierInterceptor>();

        services.AddApplication();
        services.AddPersistence(configuration);

        // Заменяем production StorageService тестовой реализацией.
        services.RemoveAll<IStorageService>();
        services.AddScoped<IStorageService, TestStorageService>();

        _root = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
    }

    public AsyncServiceScope CreateAsyncScope() => _root.CreateAsyncScope();

    public ValueTask DisposeAsync() => _root.DisposeAsync();
}