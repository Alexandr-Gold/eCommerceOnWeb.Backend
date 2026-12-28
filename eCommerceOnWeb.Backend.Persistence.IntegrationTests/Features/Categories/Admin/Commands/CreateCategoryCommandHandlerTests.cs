using eCommerceOnWeb.Backend.Application.Common.Exceptions;
using eCommerceOnWeb.Backend.Application.Features.Categories.Admin.Commands.CreateCategory;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Categories.Admin.Commands;

[Collection(PostgresTestCollection.Name)]
public sealed class CreateCategoryCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public CreateCategoryCommandHandlerTests(PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Handle_ShouldCreateCategory_WhenSlugIsUnique()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> result = await sender.Send(
            new CreateCategoryCommand(
                Name: "Laptops",
                Slug: "laptops",
                Description: "Portable computers"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        await using AsyncServiceScope verify =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Category category = await db.Categories
            .SingleAsync(c => c.Id == result.Value);

        category.Name.Should().Be("Laptops");
        category.Slug.Should().Be("laptops");
        category.Description.Should().Be("Portable computers");
    }

    [Fact]
    public async Task Handle_ShouldNormalizeSlug_ToLowerCase_Trimmed()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> result = await sender.Send(
            new CreateCategoryCommand(
                Name: "Outdoor Gear",
                Slug: "  Outdoor-Gear  "));

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Category category = await db.Categories
            .SingleAsync(c => c.Id == result.Value);

        category.Slug.Should().Be("outdoor-gear");
    }

    [Fact]
    public async Task Handle_ShouldReturnSlugAlreadyExists_WhenSlugExists()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> first = await sender.Send(
            new CreateCategoryCommand(
                Name: "First Category",
                Slug: "unique-slug-test"));

        first.IsSuccess.Should().BeTrue();

        // Тот же slug, но с другим регистром — нормализуется в "unique-slug-test" → дубль.
        Result<Guid> second = await sender.Send(
            new CreateCategoryCommand(
                Name: "Second Category",
                Slug: "Unique-Slug-Test"));

        second.IsFailure.Should().BeTrue();
        second.Error.Code.Should().Be("Categories.SlugAlreadyExists");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Handle_ShouldThrowValidationException_WhenNameEmpty(string name)
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Func<Task<Result<Guid>>> act = async () => await sender.Send(
            new CreateCategoryCommand(
                Name: name,
                Slug: "valid-slug"));

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("smart phones")]     // space
    [InlineData("-smartphones")]     // leading hyphen
    [InlineData("smartphones-")]     // trailing hyphen
    [InlineData("smart--phones")]    // double hyphen
    public async Task Handle_ShouldThrowValidationException_WhenSlugInvalid(string slug)
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Func<Task<Result<Guid>>> act = async () => await sender.Send(
            new CreateCategoryCommand(
                Name: "Some Category",
                Slug: slug));

        await act.Should().ThrowAsync<ValidationException>();
    }
}
