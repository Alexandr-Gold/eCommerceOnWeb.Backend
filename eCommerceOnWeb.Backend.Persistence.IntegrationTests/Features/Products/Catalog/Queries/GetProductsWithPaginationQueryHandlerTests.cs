using eCommerceOnWeb.Backend.Application.Common.Pagination;
using eCommerceOnWeb.Backend.Application.Features.Products.Catalog.Queries.GetProducts;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Catalog.Queries;

[Collection(PostgresTestCollection.Name)]
public sealed class GetProductsWithPaginationQueryHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public GetProductsWithPaginationQueryHandlerTests(
        PostgresTestDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Should_Return_Only_Active_Products()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        ISender sender = scope.ServiceProvider
            .GetRequiredService<ISender>();

        // Активируем только Apple и Samsung — Sony и TestAttributes
        // остаются Draft и НЕ должны вернуться в public catalog.
        await ProductTestDatabaseHelper.SetActiveAsync(
            db,
            "APL-IP16PRO-256",
            "SAM-S25ULTRA-512");

        // Act
        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 1,
                PageSize = 10,
            });

        // Assert
        result.TotalCount.Should().Be(2);
        result.TotalPages.Should().Be(1);
        result.Items.Should().HaveCount(2);

        result.Items.Select(x => x.Sku)
            .Should()
            .BeEquivalentTo(
                "APL-IP16PRO-256",
                "SAM-S25ULTRA-512");
    }

    [Fact]
    public async Task Should_Not_Return_SoftDeleted_Active_Products()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product apple = await db.Products
                .Include(p => p.Images)
                .SingleAsync(p => p.Sku == "APL-IP16PRO-256");

            apple.Activate();
            apple.DeductStock(apple.StockQuantity);   // обнулить остаток
            apple.Delete();                           // soft-delete, Status остаётся Active

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().BeEmpty("soft-deleted Active не должен возвращаться");
        result.TotalCount.Should().Be(0);
    }

    [Theory]
    [InlineData(ProductStatus.Inactive)]
    [InlineData(ProductStatus.Discontinued)]
    public async Task Should_Not_Return_NonActive_Products(ProductStatus targetStatus)
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            await ProductTestDatabaseHelper.SetActiveAsync(db, "APL-IP16PRO-256");

            Product sony = await db.Products
                .Include(p => p.Images)
                .SingleAsync(p => p.Sku == "SONY-XPERIA1VII-512");

            sony.Activate();   // main image есть (gallery.jpg, IsMain=true) — пройдёт

            if (targetStatus == ProductStatus.Inactive)
                sony.Deactivate();
            else
                sony.Discontinue();

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().ContainSingle()
            .Which.Sku.Should().Be("APL-IP16PRO-256",
                $"каталог не должен показывать {targetStatus} товары");
        result.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Should_ReturnEmpty_WhenNoActiveProducts()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(0);
        result.TotalPages.Should().Be(0);
        result.HasPreviousPage.Should().BeFalse();
        result.HasNextPage.Should().BeFalse();
    }

    [Fact]
    public async Task Should_Map_MainImageUrls_For_Products()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        ISender sender =
            scope.ServiceProvider.GetRequiredService<ISender>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().HaveCount(4);

        ProductDto apple = result.Items.Single(
            x => x.Sku == "APL-IP16PRO-256");

        apple.MainImageUrl.Should().Be(
            "https://test.local/test/products/apple/main.jpg");

        ProductDto samsung = result.Items.Single(
            x => x.Sku == "SAM-S25ULTRA-512");

        samsung.MainImageUrl.Should().Be(
            "https://test.local/test/products/samsung/main.jpg");

        ProductDto sony = result.Items.Single(
            x => x.Sku == "SONY-XPERIA1VII-512");

        sony.MainImageUrl.Should().Be(
            "https://test.local/test/products/sony/gallery.jpg");

        ProductDto testAttributes = result.Items.Single(
            x => x.Sku == "TEST-ATTR-001");

        testAttributes.MainImageUrl.Should().Be(
            "https://test.local/test/products/test-attributes/gallery.jpg");
    }

    [Fact]
    public async Task Should_Return_Correct_Pagination_Metadata_And_Second_Page()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope =
            _fixture.ServiceProvider.CreateAsyncScope();

        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        ISender sender = scope.ServiceProvider
            .GetRequiredService<ISender>();

        await ProductTestDatabaseHelper.SetAllActiveAsync(db);

        // Act
        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 2,
                PageSize = 2,
            });

        // Assert: pagination metadata
        result.PageNumber.Should().Be(2);
        result.PageSize.Should().Be(2);
        result.TotalCount.Should().Be(4);
        result.TotalPages.Should().Be(2);

        result.HasPreviousPage.Should().BeTrue();
        result.HasNextPage.Should().BeFalse();

        // Page 2 (size 2): items[2..3] после sort by Name:
        //   [0] Apple iPhone 16 Pro 256GB
        //   [1] Samsung Galaxy S25 Ultra 512GB
        //   [2] Sony Xperia 1 VII 512GB        ← page 2
        //   [3] Test Attributes Smartphone     ← page 2
        result.Items.Should().HaveCount(2);

        result.Items.Select(x => x.Sku)
            .Should()
            .Equal(
                "SONY-XPERIA1VII-512",
                "TEST-ATTR-001");
    }

    [Fact]
    public async Task Should_FilterBySearchTerm_Name_And_Sku()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // По Name (ILike)
        PaginatedResult<ProductDto> byName = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                SearchTerm = "iPhone",
                PageIndex = 1,
                PageSize = 10,
            });
        byName.Items.Should().ContainSingle().Which.Sku.Should().Be("APL-IP16PRO-256");

        // По Sku (ILike)
        PaginatedResult<ProductDto> bySku = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                SearchTerm = "SAM-",
                PageIndex = 1,
                PageSize = 10,
            });
        bySku.Items.Should().ContainSingle().Which.Sku.Should().Be("SAM-S25ULTRA-512");

        // Нечувствительно к регистру
        PaginatedResult<ProductDto> byLower = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                SearchTerm = "iphone",
                PageIndex = 1,
                PageSize = 10,
            });
        byLower.Items.Should().ContainSingle().Which.Sku.Should().Be("APL-IP16PRO-256");
    }

    [Fact]
    public async Task Should_FilterByCategoryId()
    {
        await _fixture.ResetDatabaseAsync();

        Guid appleCategoryId;

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);

            Product apple = await db.Products.SingleAsync(p => p.Sku == "APL-IP16PRO-256");
            appleCategoryId = apple.CategoryId;
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                CategoryId = appleCategoryId,
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().Contain(x => x.Sku == "APL-IP16PRO-256");
        result.Items.Should().OnlyContain(x => x.CategoryId == appleCategoryId);
    }

    // --- JSONB attributes filter (5 new tests) ---

    [Fact]
    public async Task Should_FilterByAttribute_Color()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        // TEST-ATTR-001 — attributes: { "Color": ..., ... }
        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                Attributes = new Dictionary<string, string>
                {
                    ["Color"] = "Desert Titanium"
                },
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().ContainSingle()
            .Which.Sku.Should().Be("APL-IP16PRO-256");
        result.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Should_FilterByMultipleAttributes_And()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                Attributes = new Dictionary<string, string>
                {
                    ["Color"] = "Desert Titanium",
                    ["Storage"] = "256 GB"
                },
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().ContainSingle()
            .Which.Sku.Should().Be("APL-IP16PRO-256");
    }

    [Fact]
    public async Task Should_ReturnEmpty_WhenAttributeDoesNotMatch()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                Attributes = new Dictionary<string, string>
                {
                    ["Color"] = "Nonexistent"
                },
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().BeEmpty();
        result.TotalCount.Should().Be(0);
    }

    [Fact]
    public async Task Should_CombineAttributesWithCategoryAndBrand()
    {
        await _fixture.ResetDatabaseAsync();

        Guid appleCategoryId;
        Guid appleBrandId;

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);

            Product apple = await db.Products.SingleAsync(p => p.Sku == "APL-IP16PRO-256");
            appleCategoryId = apple.CategoryId;
            appleBrandId = apple.BrandId;
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                CategoryId = appleCategoryId,
                BrandId = appleBrandId,
                Attributes = new Dictionary<string, string>
                {
                    ["Color"] = "Desert Titanium"
                },
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().ContainSingle()
            .Which.Sku.Should().Be("APL-IP16PRO-256");
    }

    [Fact]
    public async Task Should_IgnoreAttributes_WhenNull()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().HaveCount(4, "без Attributes — все Active (регрессия)");
    }

    [Fact]
    public async Task Should_FilterByBrandId()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                BrandId = _fixture.SeedData.BrandId,
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Should().HaveCount(2);
        result.Items.Should().OnlyContain(p => p.BrandId == _fixture.SeedData.BrandId);
    }

    [Fact]
    public async Task Should_Order_By_Name_Then_Id()
    {
        await _fixture.ResetDatabaseAsync();

        await using (AsyncServiceScope setup = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = setup.ServiceProvider.GetRequiredService<ECommerceDbContext>();
            await ProductTestDatabaseHelper.SetAllActiveAsync(db);

            // Второй товар с тем же Name — чтобы проверить ThenBy(Id)
            Product duplicate = Product.Create(
                name: "Apple iPhone 16 Pro 256GB",
                sku: "APL-IP16PRO-256-DUP",
                gtin: null,
                modelNumber: "A3293-DUP",
                price: Money.Create(1499m, "USD"),
                categoryId: _fixture.SeedData.CategoryId,
                brandId: _fixture.SeedData.BrandId,
                description: "Duplicate name for sorting test.",
                warrantyMonths: 24,
                shippingDimensions: Dimensions.Create(
                    widthCm: 8, heightCm: 16, depthCm: 2, weightKg: 0.35m),
                initialStock: 1);

            duplicate.AddImage(
                "test/products/sorting/duplicate.jpg",
                "Duplicate iPhone image",
                0,
                setAsMain: true);

            db.Products.Add(duplicate);
            await db.SaveChangesAsync();

            await ProductTestDatabaseHelper.SetActiveAsync(db, "APL-IP16PRO-256-DUP");
        }

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        PaginatedResult<ProductDto> result = await sender.Send(
            new GetProductsWithPaginationQuery
            {
                PageIndex = 1,
                PageSize = 10,
            });

        result.Items.Select(p => p.Name).Should().BeInAscendingOrder();

        Guid[] sameNameIds = result.Items
            .Where(p => p.Name == "Apple iPhone 16 Pro 256GB")
            .Select(p => p.Id)
            .ToArray();

        sameNameIds.Should().HaveCount(2);
        sameNameIds.Should().Equal(sameNameIds.OrderBy(id => id));
    }
}
