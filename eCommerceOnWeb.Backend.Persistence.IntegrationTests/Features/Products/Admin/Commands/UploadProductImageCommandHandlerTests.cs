using eCommerceOnWeb.Backend.Application.Common.Exceptions;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.CreateProduct;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UploadProductImage;
using eCommerceOnWeb.Backend.Application.Features.Products.DTOs;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;
using FluentAssertions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Features.Products.Admin.Commands;

[Collection(PostgresTestCollection.Name)]
public sealed class UploadProductImageCommandHandlerTests
{
    private readonly PostgresTestDatabaseFixture _fixture;

    public UploadProductImageCommandHandlerTests(PostgresTestDatabaseFixture fixture)
        => _fixture = fixture;

    [Fact]
    public async Task Upload_ShouldPersistImage_WhenCommandIsValid()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("UPLOAD-SKU-001");

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        ECommerceDbContext db = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

        await using MemoryStream stream = new MemoryStream("fake-jpg-bytes"u8.ToArray());

        UploadProductImageCommand command = new UploadProductImageCommand(
            productId, stream, "photo.jpg", "image/jpeg",
            "Front view", 0, IsMain: true);

        Result<Guid> result = await sender.Send(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        Product product = await db.Products
            .AsNoTracking()
            .Include(p => p.Images)
            .SingleAsync(p => p.Id == productId);

        product.Images.Should().ContainSingle();
        ProductImage image = product.Images.Single();
        image.Id.Should().Be(result.Value);
        image.StorageKey.Should().Contain("products/");
        image.StorageKey.Should().EndWith("-photo.jpg");
        image.AltText.Should().Be("Front view");
        image.IsMain.Should().BeTrue();
    }

    [Fact]
    public async Task Upload_ShouldReturnNotFound_WhenProductDoesNotExist()
    {
        await _fixture.ResetDatabaseAsync();

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await using MemoryStream stream = new MemoryStream(new byte[] { 1 });

        Result<Guid> result = await sender.Send(new UploadProductImageCommand(
            Guid.NewGuid(), stream, "photo.jpg", "image/jpeg",
            "Front", 0, false));

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.NotFound");
    }

    [Theory]
    [InlineData("evil.exe", "application/octet-stream")]
    [InlineData("evil.html", "text/html")]
    [InlineData("evil.svg", "image/svg+xml")]
    public async Task Upload_ShouldThrowValidation_WhenExtensionOrContentTypeNotAllowed(
        string fileName, string contentType)
    {
        await _fixture.ResetDatabaseAsync();
        Guid productId = await CreateProductAsync("UPLOAD-VAL-001");

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await using MemoryStream stream = new MemoryStream(new byte[] { 1 });

        Func<Task> act = async () => await sender.Send(
            new UploadProductImageCommand(
                productId, stream, fileName, contentType,
                "Front", 0, false));

        await act.Should().ThrowAsync<ValidationException>();
    }

    [Fact]
    public async Task Upload_ShouldReturnDeleted_WhenProductIsSoftDeleted()
    {
        await _fixture.ResetDatabaseAsync();

        // InitialStock = 0, иначе Product.Delete() бросит DomainException
        // «Нельзя удалить товар, пока на складе есть остаток».
        Guid productId = await CreateProductAsync("UPLOAD-DELETED-001", initialStock: 0);

        // Soft-delete продукта. Product — aggregate root с HasQueryFilter(!IsDeleted),
        // после SaveChanges он «исчезнет» из обычных запросов, но IgnoreQueryFilters()
        // в handler'е его найдёт, и EnsurePresentationEditable() бросит DomainException.
        await using (AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope())
        {
            ECommerceDbContext db = scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();

            Product product = await db.Products.SingleAsync(p => p.Id == productId);

            product.Delete();

            await db.SaveChangesAsync();
        }

        await using AsyncServiceScope actScope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = actScope.ServiceProvider.GetRequiredService<ISender>();

        await using MemoryStream stream = new([1, 2, 3]);

        Result<Guid> result = await sender.Send(new UploadProductImageCommand(
            ProductId: productId,
            Content: stream,
            FileName: "test.webp",
            ContentType: "image/webp",
            AltText: "Image for soft-deleted product",
            DisplayOrder: 0,
            IsMain: false));

        TestStorageService storage = _fixture.ServiceProvider.StorageService;

        storage.Count.Should().Be(0, "в бакете не должно остаться файлов");
        storage.UploadAttempts.Should().Be(0,
            "EnsurePresentationEditable бросил до UploadAsync — S3 не должен быть тронут");

        // Ожидаем 422 Products.Deleted — симметрия с AddProductImageCommandHandlerTests.
        // Файл в S3 НЕ загружен: EnsurePresentationEditable() вызван до UploadAsync.
        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Products.Deleted");
    }

    [Fact]
    public async Task Upload_ShouldDeleteOrphanFromStorage_WhenSaveChangesIsCancelled()
    {
        await _fixture.ResetDatabaseAsync();

        Guid productId = await CreateProductAsync("UPLOAD-ORPHAN-001");

        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        SaveChangesTestBarrier barrier = scope.ServiceProvider.GetRequiredService<SaveChangesTestBarrier>();
        TestStorageService storage = _fixture.ServiceProvider.StorageService;

        using CancellationTokenSource cts = new();
        await using MemoryStream stream = new("fake-jpg-bytes"u8.ToArray());

        UploadProductImageCommand command = new(
            productId, stream, "orphan.jpg", "image/jpeg",
            "Orphan test", 0, IsMain: true);

        // Arm(2): handler (arrival 1) + Signal будет сеттиться только если придёт
        // второй участник. В этом тесте второго нет — handler ждёт до cts.Cancel().
        barrier.Arm(participantCount: 2, timeout: TimeSpan.FromSeconds(5));

        try
        {
            Task firstArrival = barrier.WaitForFirstArrivalAsync();
            Task<Result<Guid>> sendTask = sender.Send(command, cts.Token);

            // 1. Ждём, пока файл физически попадёт в TestStorageService
            await storage.UploadCompleted.WaitAsync(TimeSpan.FromSeconds(5));
            storage.Count.Should().Be(1, "файл должен быть загружен в S3 до SaveChangesAsync");

            // 2. Ждём, пока handler дойдёт до SavingChangesAsync (arrival 1)
            await firstArrival.WaitAsync(TimeSpan.FromSeconds(5));

            // 3. Отменяем клиентский токен — handler's WaitAsync(Signal, cts.Token)
            //    проснётся с OCE, не дожидаясь второго участника
            cts.Cancel();

            // 4. Проверяем, что исключение отмены проброшено наружу
            Exception? ex = await Record.ExceptionAsync(() => sendTask);
            ex.Should().NotBeNull();
            ex!.Should().Match<Exception>(e =>
                e is OperationCanceledException
                || (e is DbUpdateException && e.GetBaseException() is OperationCanceledException));

            // 5. Главное: компенсация удалила загруженный файл из S3
            storage.Count.Should().Be(0, "orphan-файл должен быть удалён из S3 при отмене");
        }
        finally
        {
            barrier.Disarm();
        }
    }

    private async Task<Guid> CreateProductAsync(
       string sku,
       int initialStock = 10)
    {
        await using AsyncServiceScope scope = _fixture.ServiceProvider.CreateAsyncScope();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

        CreateProductCommand command = new CreateProductCommand(
            Name: "Test Product", Description: "desc",
            Sku: sku, Gtin: null, ModelNumber: "MODEL-001",
            PriceAmount: 100m, PriceCurrency: "USD",
            CategoryId: _fixture.SeedData.CategoryId,
            BrandId: _fixture.SeedData.BrandId,
            WarrantyMonths: 12,
            DimWidthCm: 10m, DimHeightCm: 20m, DimDepthCm: 5m, DimWeightKg: 1.5m,
            InitialStock: initialStock,
            Attributes: Array.Empty<ProductAttributeDto>());

        Result<Guid> result = await sender.Send(command);
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }
}
