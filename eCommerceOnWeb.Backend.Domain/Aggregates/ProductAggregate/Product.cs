using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate.Events;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;

namespace eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;

public class Product : BaseEntity, IAggregateRoot, ISoftDeletable
{
    private readonly List<ProductImage> _images = new();

    // ──────────────────────────────────────────────────────────────
    // Properties
    // ──────────────────────────────────────────────────────────────

    public string Name { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public string? Gtin { get; private set; }
    public string ModelNumber { get; private set; } = string.Empty;
    public Money Price { get; private set; } = Money.Zero();

    public int WarrantyMonths { get; private set; }
    public Dimensions ShippingDimensions { get; private set; } = null!;
    public int StockQuantity { get; private set; }

    public ProductStatus Status { get; private set; }

    public Guid CategoryId { get; private set; }
    public Guid BrandId { get; private set; }
    public string Description { get; private set; } = string.Empty;

    public IReadOnlyCollection<ProductImage> Images => _images.AsReadOnly();

    public ProductAttributes Attributes { get; private set; } = ProductAttributes.Empty();

    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    // ──────────────────────────────────────────────────────────────
    // Constructors
    // ──────────────────────────────────────────────────────────────

    private Product() { } // EF Core

    private Product(
        string name,
        string sku,
        string? gtin,
        string modelNumber,
        Money price,
        Guid categoryId,
        Guid brandId,
        string? description,
        int warrantyMonths,
        Dimensions shippingDimensions,
        int initialStock = 0)
    {
        ValidateIds(categoryId, brandId);

        if (warrantyMonths < 0)
            throw new DomainException("Гарантия не может быть отрицательной.");

        if (initialStock < 0)
            throw new DomainException("Начальный запас не может быть отрицательным.");

        ArgumentNullException.ThrowIfNull(price);
        ArgumentNullException.ThrowIfNull(shippingDimensions);

        Name = NormalizeName(name);
        Sku = NormalizeSku(sku);
        ModelNumber = NormalizeModelNumber(modelNumber);
        Gtin = NormalizeGtin(gtin);
        Description = NormalizeDescription(description);

        Price = price;
        CategoryId = categoryId;
        BrandId = brandId;
        WarrantyMonths = warrantyMonths;
        ShippingDimensions = shippingDimensions;
        StockQuantity = initialStock;
        Status = ProductStatus.Draft;
    }

    // ──────────────────────────────────────────────────────────────
    // Factory
    // ──────────────────────────────────────────────────────────────

    public static Product Create(
        string name,
        string sku,
        string? gtin,
        string modelNumber,
        Money price,
        Guid categoryId,
        Guid brandId,
        string? description,
        int warrantyMonths,
        Dimensions shippingDimensions,
        int initialStock = 0)
    {
        Product product = new(
            name,
            sku,
            gtin,
            modelNumber,
            price,
            categoryId,
            brandId,
            description,
            warrantyMonths,
            shippingDimensions,
            initialStock);

        product.AddDomainEvent(new ProductCreatedEvent(
            product.Id, product.Sku, product.Price));

        return product;
    }

    // ──────────────────────────────────────────────────────────────
    // Presentation
    // Draft / Active / Inactive
    // ──────────────────────────────────────────────────────────────

    public ProductImage AddImage(
        string storageKey,
        string altText,
        int displayOrder,
        bool setAsMain = false)
    {
        EnsurePresentationEditable();

        if (string.IsNullOrWhiteSpace(storageKey))
            throw new DomainException(
                "Storage Key изображения обязателен.");

        string normalizedStorageKey = storageKey.Trim();

        if (_images.Any(i =>
                i.StorageKey.Equals(normalizedStorageKey, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException(
                "Такое изображение уже добавлено к товару.");
        }

        ProductImage image = new(normalizedStorageKey, altText, displayOrder);

        _images.Add(image);
        SortImages();

        if (setAsMain || _images.Count == 1)
            SetMainImage(image.Id);

        return image;
    }

    public void SetMainImage(Guid imageId)
    {
        EnsurePresentationEditable();

        ProductImage? targetImage = _images.FirstOrDefault(i => i.Id == imageId);

        if (targetImage is null)
            throw new DomainException(
                "Изображение не найдено в галерее товара.");

        if (targetImage.IsMain)
            return;

        foreach (ProductImage img in _images)
            img.IsMain = false;

        targetImage.IsMain = true;
    }

    public void RemoveImage(Guid imageId)
    {
        EnsurePresentationEditable();

        ProductImage? image = _images.FirstOrDefault(i => i.Id == imageId);

        if (image is null)
            throw new DomainException(
                "Изображение товара не найдено.");

        if (Status is ProductStatus.Active && _images.Count == 1)
            throw new DomainException(
                ProductErrorCodes.MissingMainImage,
                "Нельзя удалить единственное изображение активного товара.");

        _images.Remove(image);

        if (image.IsMain && _images.Count > 0)
        {
            _images
                .OrderBy(i => i.DisplayOrder)
                .First()
                .IsMain = true;
        }
    }

    public void SetAttribute<T>(string key, T value) where T : notnull
    {
        EnsurePresentationEditable();

        bool hasTypedOldValue = Attributes.TryGetValue<T>(key, out T? oldValue);
        bool keyExists = Attributes.TryGetRawValue(key, out object? rawOldValue);

        if (hasTypedOldValue && EqualityComparer<T>.Default.Equals(oldValue!, value))
            return;

        object? eventOldValue = hasTypedOldValue
            ? oldValue
            : keyExists ? rawOldValue : null;

        Attributes = Attributes.SetValue(key, value);

        AddDomainEvent(new ProductAttributeChangedEvent(Id, key, eventOldValue, value));
    }

    public void RemoveAttribute(string key)
    {
        EnsurePresentationEditable();

        if (!Attributes.TryGetRawValue(key, out object? oldValue))
            return;

        Attributes = Attributes.RemoveValue(key);

        AddDomainEvent(new ProductAttributeChangedEvent(Id, key, oldValue, null));
    }

    public T? GetAttribute<T>(string key) => Attributes.GetValue<T>(key);

    public void ChangePrice(Money newPrice)
    {
        EnsurePresentationEditable();

        ArgumentNullException.ThrowIfNull(newPrice);

        if (!newPrice.IsPositive)
            throw new DomainException("Цена должна быть больше нуля.");

        if (Price == newPrice)
            return;

        Money oldPrice = Price;
        Price = newPrice;

        AddDomainEvent(new ProductPriceChangedEvent(Id, oldPrice, newPrice));
    }

    public void UpdateDescription(string? description)
    {
        EnsurePresentationEditable();

        string normalized = NormalizeDescription(description);

        if (Status is ProductStatus.Active && normalized.Length == 0)
            throw new DomainException(
                ProductErrorCodes.MissingDescription,
                "Нельзя очистить описание активного товара.");

        if (Description.Equals(normalized, StringComparison.Ordinal))
            return;

        Description = normalized;
    }

    public void UpdateWarranty(int months)
    {
        EnsurePresentationEditable();

        if (months < 0)
            throw new DomainException("Срок гарантии указан неверно.");

        if (WarrantyMonths == months)
            return;

        WarrantyMonths = months;
    }

    public void UpdateShippingDimensions(Dimensions newDimensions)
    {
        EnsurePresentationEditable();

        ArgumentNullException.ThrowIfNull(newDimensions);

        if (ShippingDimensions.Equals(newDimensions))
            return;

        ShippingDimensions = newDimensions;
    }

    // ──────────────────────────────────────────────────────────────
    // Inventory
    // Draft / Active / Inactive
    // ──────────────────────────────────────────────────────────────

    public void DeductStock(int quantity)
    {
        ThrowIfDeleted();

        if (Status is not ProductStatus.Active)
            throw new DomainException(
                ProductErrorCodes.InvalidStatusTransition,
                "Списание возможно только для активного товара.");

        if (quantity <= 0)
            throw new DomainException("Количество должно быть больше нуля.");

        if (StockQuantity < quantity)
            throw new DomainException("Недостаточно товара на складе.");

        StockQuantity -= quantity;

        if (StockQuantity == 0)
            AddDomainEvent(new ProductOutOfStockEvent(Id));
    }

    public void Restock(int quantity)
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        if (quantity <= 0)
            throw new DomainException("Количество должно быть больше нуля.");

        if (StockQuantity > int.MaxValue - quantity)
            throw new DomainException("Превышено максимальное количество товара.");

        bool wasOutOfStock = StockQuantity == 0;
        StockQuantity += quantity;

        if (wasOutOfStock)
            AddDomainEvent(new ProductBackInStockEvent(Id));
    }

    // ──────────────────────────────────────────────────────────────
    // Lifecycle
    // ──────────────────────────────────────────────────────────────

    public void Activate()
    {
        ThrowIfDeleted();

        if (Status is ProductStatus.Active)
            return;

        if (Status.IsTerminal())
            throw new DomainException(
                ProductErrorCodes.Terminal,
                "Нельзя активировать товар со статусом Discontinued.");

        if (string.IsNullOrWhiteSpace(Description))
            throw new DomainException(
                ProductErrorCodes.MissingDescription,
                "Нельзя опубликовать товар без описания.");

        if (!Price.IsPositive)
            throw new DomainException(
                ProductErrorCodes.MissingPrice,
                "Нельзя опубликовать товар без цены.");

        if (!_images.Any(i => i.IsMain))
            throw new DomainException(
                ProductErrorCodes.MissingMainImage,
                "Нельзя опубликовать товар без главного изображения.");

        Status = ProductStatus.Active;

        AddDomainEvent(new ProductActivatedEvent(Id));
    }

    public void Deactivate()
    {
        ThrowIfDeleted();

        if (Status is ProductStatus.Inactive)
            return;

        if (Status is ProductStatus.Draft)
            throw new DomainException(
                ProductErrorCodes.InvalidStatusTransition,
                "Нельзя деактивировать товар, который никогда не был опубликован.");

        if (Status.IsTerminal())
            throw new DomainException(
                ProductErrorCodes.Terminal,
                "Нельзя деактивировать снятый с производства товар.");

        Status = ProductStatus.Inactive;

        AddDomainEvent(new ProductDeactivatedEvent(Id));
    }

    public void Discontinue(string? reason = null)
    {
        ThrowIfDeleted();

        if (Status.IsTerminal())
            return;

        Status = ProductStatus.Discontinued;

        AddDomainEvent(new ProductDiscontinuedEvent(Id, reason));
    }

    public void Delete()
    {
        if (IsDeleted)
            return;

        if (!Status.IsTerminal() && StockQuantity > 0)
            throw new DomainException(
                ProductErrorCodes.CannotDeleteWithStock,
                "Нельзя удалить товар, пока на складе есть остаток. " +
                "Сначала спишите остаток или снимите товар с производства.");

        IsDeleted = true;
        DeletedAtUtc = DateTime.UtcNow;

        AddDomainEvent(new ProductDeletedEvent(Id));
    }

    // ──────────────────────────────────────────────────────────────
    // Identity
    // Draft / Inactive
    // ──────────────────────────────────────────────────────────────

    public void Rename(string name)
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        string normalized = NormalizeName(name);

        if (Name == normalized)
            return;

        EnsureIdentityEditable();

        Name = normalized;
    }

    public void ChangeSku(string sku)
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        string normalized = NormalizeSku(sku);

        if (Sku == normalized)
            return;

        EnsureIdentityEditable();

        Sku = normalized;
    }

    public void ChangeModelNumber(string modelNumber)
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        string normalized = NormalizeModelNumber(modelNumber);

        if (ModelNumber == normalized)
            return;

        EnsureIdentityEditable();

        ModelNumber = normalized;
    }

    public void ChangeCategory(Guid categoryId)
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        if (categoryId == Guid.Empty)
            throw new DomainException("Категория обязательна.");

        if (CategoryId == categoryId)
            return;

        EnsureIdentityEditable();

        CategoryId = categoryId;
    }

    public void ChangeBrand(Guid brandId)
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        if (brandId == Guid.Empty)
            throw new DomainException("Бренд обязателен.");

        if (BrandId == brandId)
            return;

        EnsureIdentityEditable();

        BrandId = brandId;
    }

    public void ChangeGtin(string? gtin)
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        string? normalized = NormalizeGtin(gtin);

        if (Gtin == normalized)
            return;

        EnsureIdentityEditable();

        Gtin = normalized;
    }

    // ──────────────────────────────────────────────────────────────
    // Guards
    // ──────────────────────────────────────────────────────────────

    public void EnsurePresentationEditable()
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();
    }

    private void EnsureIdentityEditable()
    {
        ThrowIfDeleted();
        ThrowIfDiscontinued();

        if (Status is ProductStatus.Active)
            throw new DomainException(
                ProductErrorCodes.InvalidStatusTransition,
                "Опубликованный товар нельзя изменять в этой операции. " +
                "Сначала переведите товар в статус Inactive.");
    }

    private void ThrowIfDeleted()
    {
        if (IsDeleted)
            throw new DomainException(
                ProductErrorCodes.Deleted,
                "Удалённый товар нельзя изменить.");
    }

    private void ThrowIfDiscontinued()
    {
        if (Status.IsTerminal())
            throw new DomainException(
                ProductErrorCodes.Terminal,
                "Товар снят с производства и не может быть изменён.");
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────

    private void SortImages() =>
    _images.Sort((x, y) =>
    {
        int orderComparison = x.DisplayOrder.CompareTo(y.DisplayOrder);
        return orderComparison != 0 ? orderComparison : x.Id.CompareTo(y.Id);
    });

    private static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("" +
                "Название товара обязательно.");

        string normalized = name.Trim();

        if (normalized.Length > ProductConstraints.NameMaxLength)
            throw new DomainException(
                $"Название не должно превышать {ProductConstraints
                .NameMaxLength} символов.");

        return normalized;
    }

    private static string NormalizeSku(string? sku)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new DomainException("SKU товара обязателен.");

        string normalized = sku.Trim().ToUpperInvariant();

        if (normalized.Length > ProductConstraints.SkuMaxLength)
            throw new DomainException(
                $"SKU не должен превышать {ProductConstraints.SkuMaxLength} символов.");

        return normalized;
    }

    private static string NormalizeModelNumber(string? modelNumber)
    {
        if (string.IsNullOrWhiteSpace(modelNumber))
            throw new DomainException("Партномер обязателен.");

        string normalized = modelNumber.Trim();

        if (normalized.Length > ProductConstraints.ModelNumberMaxLength)
            throw new DomainException(
                $"Партномер не должен превышать {ProductConstraints
                .ModelNumberMaxLength} символов.");

        return normalized;
    }

    private static string? NormalizeGtin(string? gtin)
    {
        if (string.IsNullOrWhiteSpace(gtin))
            return null;

        string normalized = gtin.Trim();

        if (normalized.Length != ProductConstraints.GtinMaxLength ||
            normalized.Any(c => c < '0' || c > '9'))
        {
            throw new DomainException(
                "GTIN должен состоять ровно из 13 цифр (формат EAN-13).");
        }

        return normalized;
    }

    private static string NormalizeDescription(string? description)
    {
        string normalized = description?.Trim() ?? string.Empty;

        if (normalized.Length > ProductConstraints.DescriptionMaxLength)
            throw new DomainException(
                $"Описание не должно превышать {ProductConstraints.DescriptionMaxLength} символов.");

        return normalized;
    }

    private static void ValidateIds(Guid categoryId, Guid brandId)
    {
        if (categoryId == Guid.Empty)
            throw new DomainException("Категория обязательна.");

        if (brandId == Guid.Empty)
            throw new DomainException("Бренд обязателен.");
    }
}
