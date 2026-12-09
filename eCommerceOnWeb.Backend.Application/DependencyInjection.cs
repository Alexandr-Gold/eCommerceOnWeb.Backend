using eCommerceOnWeb.Backend.Application.Common.Behaviors;
using eCommerceOnWeb.Backend.Application.Features.Admin.Products.Commands.CreateProduct;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(
                typeof(DependencyInjection).Assembly);
        });

        // FIX: includeInternalTypes: true — иначе internal-валидаторы
        // (например, AddProductImageValidator) не регистрируются,
        // ValidationBehavior пропускает валидацию, и тесты ожидают
        // ValidationException, но получают Result.Failure из handler'а.
        services.AddValidatorsFromAssembly(
            typeof(CreateProductCommandValidator).Assembly,
            includeInternalTypes: true);

        services.AddTransient(
            typeof(IPipelineBehavior<,>),
            typeof(ValidationBehavior<,>));

        return services;
    }
}
