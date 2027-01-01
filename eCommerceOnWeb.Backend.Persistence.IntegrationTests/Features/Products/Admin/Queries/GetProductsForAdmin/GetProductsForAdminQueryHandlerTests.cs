using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Queries.GetProductsForAdmin;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Admin.Queries.GetProductsForAdmin;
[Collection(PostgresTestCollection.Name)]
public sealed class GetProductsForAdminQueryHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public GetProductsForAdminQueryHandlerTests(
        PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Handle_ShouldReturnProducts_WhenProductsExist()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();

        ISender sender = scope.ServiceProvider
            .GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result =
            await sender.Send(
                new GetProductsForAdminQuery(
                    CategoryId: null,
                    BrandId: null,
                    Status: null,
                    SearchTerm: null,
                    PageIndex: 1,
                    PageSize: 10));


        result.Items.Should().NotBeEmpty();
        result.TotalCount.Should().BeGreaterThan(0);
        result.PageNumber.Should().Be(1);
        result.PageSize.Should().Be(10);
        result.TotalCount.Should().Be(4,
            because: "seed создаёт 4 товара (" +
            "Apple, Samsung, Sony, TestAttributes)");
        result.Items.Should().HaveCount(4);
        result.TotalPages.Should().Be(1);
        result.HasPreviousPage.Should().BeFalse();
        result.HasNextPage.Should().BeFalse();
    }

    [Fact]
    public async Task GetProductsForAdmin_ShouldFilterByStatus_WhenStatusProvided()
    {
        await _fixture.ResetDatabaseAsync();

        // Setup: Apple → Active, Samsung → Discontinued. Draft: Sony + TestAttributes.
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product apple = await db.Products.Include(p => p.Images)
                .SingleAsync(p => p.Sku == "APL-IP16PRO-256");
            apple.Activate();

            Product samsung = await db.Products
                .Include(p => p.Images)
                .SingleAsync(p => p.Sku == "SAM-S25ULTRA-512");
            samsung.Activate();     // Draft → Active (main image есть в seed)
            samsung.Discontinue();  // Active → Discontinued

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null,
                BrandId: null,
                Status: ProductStatus.Draft,
                SearchTerm: null,
                PageIndex: 1,
                PageSize: 10));

        result.TotalCount.Should().Be(2,
            because: "Draft-фильтр → только Sony + TestAttributes; " +
                     "если 4 — status не передаётся в AdminProductFilterSpec");

        result.Items.Should().OnlyContain(x => x.Status == ProductStatus.Draft);

        result.Items.Select(x => x.Sku)
            .Should().BeEquivalentTo("SONY-XPERIA1VII-512", "TEST-ATTR-001");
    }

    [Fact]
    public async Task GetProductsForAdmin_ShouldReturnAllStatuses_WhenStatusIsNull()
    {
        await _fixture.ResetDatabaseAsync();

        // Setup: Apple → Active, Samsung → Discontinued (4 товара: 2 Draft + 1 Active + 1 Disc)
        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product apple = await db.Products.Include(p => p.Images)
                .SingleAsync(p => p.Sku == "APL-IP16PRO-256");
            apple.Activate();

            Product samsung = await db.Products
                .SingleAsync(p => p.Sku == "SAM-S25ULTRA-512");
            samsung.Discontinue();

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null, BrandId: null,
                Status: null,
                SearchTerm: null, PageIndex: 1, PageSize: 10));

        result.TotalCount.Should().Be(4,
            because: "Status=null → admin видит ВСЕ статусы (Draft + Active + Discontinued)");

        result.Items.Select(x => x.Status).Distinct()
            .Should().Contain(new[]
            {
            ProductStatus.Draft,
            ProductStatus.Active,
            ProductStatus.Discontinued
            });
    }

    [Fact]
    public async Task GetProductsForAdmin_ShouldIncludeSoftDeleted()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product sony = await db.Products
                .Include(p => p.Images)
                .SingleAsync(p => p.Sku == "SONY-XPERIA1VII-512");
            sony.Activate();
            sony.Discontinue();
            sony.Delete();        // terminal → Delete проходит без DeductStock
            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(null, null, null, null, 1, 10));

        result.TotalCount.Should().Be(4,
            because: "admin видит soft-deleted (IgnoreQueryFilters)");

        result.Items.Should().Contain(
            x => x.Sku == "SONY-XPERIA1VII-512" && x.IsDeleted,
            because: "soft-deleted Sony должен быть в списке с IsDeleted = true");
    }

    [Fact]
    public async Task Should_FilterByAttribute_Color()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null,
                BrandId: null,
                Status: null,
                SearchTerm: null,
                PageIndex: 1,
                PageSize: 10,
                Attributes: new Dictionary<string, string>
                {
                    ["Color"] = "Desert Titanium"
                }));

        result.Items.Should().ContainSingle()
            .Which.Sku.Should().Be("APL-IP16PRO-256");
        result.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Should_FilterByMultipleAttributes_And()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null, BrandId: null, Status: null, SearchTerm: null,
                PageIndex: 1, PageSize: 10,
                Attributes: new Dictionary<string, string>
                {
                    ["Color"] = "Desert Titanium",
                    ["Storage"] = "256 GB"
                }));

        result.Items.Should().ContainSingle()
            .Which.Sku.Should().Be("APL-IP16PRO-256");
    }

    [Fact]
    public async Task Should_ReturnEmpty_WhenAttributeDoesNotMatch()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null, BrandId: null, Status: null, SearchTerm: null,
                PageIndex: 1, PageSize: 10,
                Attributes: new Dictionary<string, string>
                {
                    ["Color"] = "Nonexistent"
                }));

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Should_CombineAttributesWithStatusFilter()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // Apple — Draft в test seed. Status=Draft + Color=Desert Titanium → Apple.
        PaginatedResult<AdminProductListDto> draft = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null, BrandId: null,
                Status: ProductStatus.Draft,
                SearchTerm: null,
                PageIndex: 1, PageSize: 10,
                Attributes: new Dictionary<string, string>
                {
                    ["Color"] = "Desert Titanium"
                }));

        draft.Items.Should().ContainSingle()
            .Which.Sku.Should().Be("APL-IP16PRO-256");

        // Status=Active + Color=Desert Titanium → empty (Apple — Draft).
        PaginatedResult<AdminProductListDto> active = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null, BrandId: null,
                Status: ProductStatus.Active,
                SearchTerm: null,
                PageIndex: 1, PageSize: 10,
                Attributes: new Dictionary<string, string>
                {
                    ["Color"] = "Desert Titanium"
                }));

        active.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Should_IgnoreAttributes_WhenNull()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<AdminProductListDto> result = await sender.Send(
            new GetProductsForAdminQuery(
                CategoryId: null, BrandId: null, Status: null, SearchTerm: null,
                PageIndex: 1, PageSize: 10));

        result.Items.Should().NotBeEmpty("без Attributes — все товары (регрессия)");
    }
}
