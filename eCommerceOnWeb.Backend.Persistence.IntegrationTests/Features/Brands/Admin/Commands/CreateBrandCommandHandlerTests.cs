using eCommerceOnWeb.Backend.Application.Common.Exceptions;
using eCommerceOnWeb.Backend.Application.Features.Brands.Admin.Commands.CreateBrand;
using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Brands.Admin.Commands;

[Collection(PostgresTestCollection.Name)]
public sealed class CreateBrandCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public CreateBrandCommandHandlerTests(PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Handle_ShouldCreateBrand_WhenSlugAndNameAreUnique()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> result = await sender.Send(
            new CreateBrandCommand(
                Name: "Toshiba",              // ← было "Samsung"
                Slug: "toshiba",              // ← было "samsung"
                Description: "Japanese electronics"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        await using AsyncServiceScope verify =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Brand brand = await db.Brands
            .SingleAsync(b => b.Id == result.Value);

        brand.Name.Should().Be("Toshiba");
        brand.Slug.Should().Be("toshiba");
        brand.Description.Should().Be("Japanese electronics");
    }

    [Fact]
    public async Task Handle_ShouldNormalizeSlug_ToLowerCase_Trimmed()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> result = await sender.Send(
            new CreateBrandCommand(
                Name: "Philips",               // ← было "Sony"
                Slug: "  Philips  "));         // ← было "  Sony  "

        result.IsSuccess.Should().BeTrue();

        await using AsyncServiceScope verify =
            _fixture.ServiceProvider.CreateAsyncScope();
        ECommerceDbContext db =
            verify.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        Brand brand = await db.Brands
            .SingleAsync(b => b.Id == result.Value);

        brand.Slug.Should().Be("philips");
    }

    [Fact]
    public async Task Handle_ShouldReturnNameAlreadyExists_WhenNameExists()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Result<Guid> first = await sender.Send(
            new CreateBrandCommand(
                Name: "UniqueName",
                Slug: "unique-name-1"));

        first.IsSuccess.Should().BeTrue();

        // То же имя, другой slug — unique на name (BrandConfiguration)
        // → 409 Brands.NameAlreadyExists.
        Result<Guid> second = await sender.Send(
            new CreateBrandCommand(
                Name: "UniqueName",
                Slug: "unique-name-2"));

        second.IsFailure.Should().BeTrue();
        second.Error.Code.Should().Be("Brands.NameAlreadyExists");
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
            new CreateBrandCommand(
                Name: name,
                Slug: "valid-slug"));

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad slug")]        // space
    [InlineData("-bad-slug")]       // leading hyphen
    [InlineData("bad-slug-")]       // trailing hyphen
    [InlineData("bad--slug")]       // double hyphen
    public async Task Handle_ShouldThrowValidationException_WhenSlugInvalid(string slug)
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        Func<Task<Result<Guid>>> act = async () => await sender.Send(
            new CreateBrandCommand(
                Name: "Some Brand",
                Slug: slug));

        await act.Should().ThrowAsync<ValidationException>();
    }
}
