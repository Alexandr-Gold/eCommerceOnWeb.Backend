using eCommerceOnWeb.Backend.Application.Common.Interfaces;
using eCommerceOnWeb.Backend.Application.Common.Models;
using eCommerceOnWeb.Backend.Application.Common.Outbox;
using eCommerceOnWeb.Backend.Application.Features.Products.Admin.Commands.UploadProductImage;
using eCommerceOnWeb.Backend.Domain.Aggregates.BrandAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.CategoryAggregate;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq.Expressions;

namespace eCommerceOnWeb.Backend.Application.UnitTests.Features.Products.Admin.Commands.UploadProductImage;

public sealed class UploadProductImageCommandHandlerTests
{
    [Fact]
    public async Task Handle_ShouldDeleteOrphanInStorage_WhenSaveChangesFails()
    {
        // Arrange
        Product product = Product.Create(
            name: "Samsung Galaxy S25 Ultra",
            sku: "SAM-S25-001",
            gtin: null,
            modelNumber: "SM-S938B",
            price: Money.Create(999.99m, "USD"),
            categoryId: Guid.NewGuid(),
            brandId: Guid.NewGuid(),
            description: "Test smartphone",
            warrantyMonths: 24,
            shippingDimensions: Dimensions.Create(10, 20, 5, 1));

        const string uploadedStorageKey = "products/orphan.webp";

        FailingSaveChangesDbContext fakeContext = new FailingSaveChangesDbContext([product]);
        FakeStorageService fakeStorage = new FakeStorageService(uploadedStorageKey);

        // Handler теперь принимает ILogger<T> — в тесте NullLogger (no-op).
        ILogger<UploadProductImageCommandHandler> logger =
            NullLogger<UploadProductImageCommandHandler>.Instance;

        UploadProductImageCommandHandler handler = new UploadProductImageCommandHandler(
            fakeContext, fakeStorage, logger);

        await using MemoryStream stream = new MemoryStream("fake-webp-bytes"u8.ToArray());

        UploadProductImageCommand command = new UploadProductImageCommand(
            ProductId: product.Id,
            Content: stream,
            FileName: "orphan.webp",
            ContentType: "image/webp",
            AltText: "Test image",
            DisplayOrder: 0,
            IsMain: true);

        // Act
        Result<Guid> result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        fakeStorage.DeletedKeys.Should().ContainSingle()
            .Which.Should().Be(uploadedStorageKey);
    }

    private sealed class FakeStorageService(string keyToReturn) : IStorageService
    {
        public List<string> DeletedKeys { get; } = [];

        public Task<StorageUploadResult> UploadAsync(
            Stream content,
            string fileName,
            string? contentType,
            string folder,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new StorageUploadResult(keyToReturn, "https://example.com" + keyToReturn));

        public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            DeletedKeys.Add(storageKey);
            return Task.CompletedTask;
        }

        public string GetPublicUrl(string storageKey)
        {
            throw new NotImplementedException();
        }

        public string GenerateStorageKey(string fileName, string folder = "products")
        {
            throw new NotImplementedException();
        }

        public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            throw new NotImplementedException();
        }
    }

    private sealed class FailingSaveChangesDbContext(IEnumerable<Product> products) : IECommerceDbContext
    {
        public DbSet<Product> Products { get; } = new FakeDbSet<Product>(products);
        public DbSet<Category> Categories => throw new NotImplementedException();
        public DbSet<Brand> Brands => throw new NotImplementedException();
        public DbSet<OutboxMessage> OutboxMessages => throw new NotImplementedException();

        public EntityEntry Entry(object entity)
        {
            throw new NotImplementedException();
        }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw new DbUpdateException("Simulated database failure");
    }

    private sealed class FakeDbSet<TEntity>(IEnumerable<TEntity> items)
        : DbSet<TEntity>, IQueryable<TEntity>, IAsyncEnumerable<TEntity>
        where TEntity : class
    {
        private readonly List<TEntity> _items = [.. items];

        public override IEntityType EntityType => throw new NotImplementedException();

        Type IQueryable.ElementType => typeof(TEntity);
        Expression IQueryable.Expression => _items.AsQueryable().Expression;
        IQueryProvider IQueryable.Provider => new FakeAsyncQueryProvider<TEntity>(_items.AsQueryable().Provider);

        public IEnumerator<TEntity> GetEnumerator() => _items.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        public IAsyncEnumerator<TEntity> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new FakeAsyncEnumerator<TEntity>(_items.GetEnumerator());
    }

    private sealed class FakeAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => inner.CreateQuery(expression);
        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new FakeAsyncEnumerable<TElement>(expression);
        public object? Execute(Expression expression) => inner.Execute(expression);
        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            Type expectedResultType = typeof(TResult).GetGenericArguments()[0];
            object? executionResult = typeof(IQueryProvider)
                .GetMethod(nameof(IQueryProvider.Execute), 1, [typeof(Expression)])!
                .MakeGenericMethod(expectedResultType)
                .Invoke(this, [expression]);

            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, [executionResult])!;
        }
    }

    private sealed class FakeAsyncEnumerable<T>(Expression expression)
        : EnumerableQuery<T>(expression), IAsyncEnumerable<T>, IQueryable<T>
    {
        IQueryProvider IQueryable.Provider => new FakeAsyncQueryProvider<T>(this);

        public new IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default) =>
            new FakeAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
    }

    private sealed class FakeAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;
        public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());
        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
