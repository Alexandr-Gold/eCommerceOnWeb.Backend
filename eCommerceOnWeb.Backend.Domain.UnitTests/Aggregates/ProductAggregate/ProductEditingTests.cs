using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using FluentAssertions;

namespace eCommerceOnWeb.Backend.Domain.UnitTests.Aggregates.ProductAggregate;

public class ProductEditingTests
{
    private const string IdentityActiveError =
        "Опубликованный товар нельзя изменять в этой операции. " +
        "Сначала переведите товар в статус Inactive.";

    private const string DiscontinuedError =
        "Товар снят с производства и не может быть изменён.";

    private const string DeletedError =
        "Удалённый товар нельзя изменить.";

    // ------------------------------------------------------------
    // Presentation operations
    // ------------------------------------------------------------

    private static readonly Action<Product>[] PresentationChanges =
    [
        p => p.ChangePrice(new Money(1499m, "USD")),

        p => p.UpdateDescription("Updated product description"),

        p => p.UpdateWarranty(24),

        p => p.UpdateShippingDimensions(p.ShippingDimensions),

        p => p.AddImage(
            "images/extra.webp",
            "Additional image",
            displayOrder: 10),

        p => p.SetMainImage(
            p.Images.First(i => i.IsMain).Id),

        p =>
        {
            ProductImage image = p.AddImage(
                "images/removable.webp",
                "Temporary image",
                displayOrder: 20);

            p.RemoveImage(image.Id);
        },

        p => p.SetAttribute("memory", 512),

        p =>
        {
            p.SetAttribute("temporary", true);
            p.RemoveAttribute("temporary");
        }
    ];

    // ------------------------------------------------------------
    // Identity operations
    // ------------------------------------------------------------

    private static readonly Action<Product>[] IdentityChanges =
    [
        p => p.Rename("Updated Smartphone"),

        p => p.ChangeSku("UPDATED-SKU"),

        p => p.ChangeModelNumber("UPDATED-MODEL"),

        p => p.ChangeGtin("1234567890123"),

        p => p.ChangeCategory(Guid.NewGuid()),

        p => p.ChangeBrand(Guid.NewGuid())
    ];

    // ------------------------------------------------------------
    // Presentation tests
    // ------------------------------------------------------------

    [Theory]
    [InlineData(ProductStatus.Draft)]
    [InlineData(ProductStatus.Active)]
    [InlineData(ProductStatus.Inactive)]
    public void Presentation_Fields_ShouldBeEditable_InAllowedStatuses(
        ProductStatus status)
    {
        // Arrange / Act / Assert
        AssertAllOperationsAllowed(
            () => CreateProduct(status),
            PresentationChanges);
    }

    [Theory]
    [InlineData(ProductStatus.Discontinued)]
    public void Presentation_Fields_ShouldNotBeEditable_WhenDiscontinued(
        ProductStatus status)
    {
        AssertAllOperationsRejected(
            () => CreateProduct(status),
            PresentationChanges,
            DiscontinuedError);
    }

    [Fact]
    public void Presentation_Fields_ShouldNotBeEditable_WhenDeleted()
    {
        AssertAllOperationsRejected(
            CreateDeletedProduct,
            PresentationChanges,
            DeletedError);
    }

    // ------------------------------------------------------------
    // Identity tests
    // ------------------------------------------------------------

    [Theory]
    [InlineData(ProductStatus.Draft)]
    [InlineData(ProductStatus.Inactive)]
    public void Identity_Fields_ShouldBeEditable_InAllowedStatuses(
        ProductStatus status)
    {
        // Arrange / Act / Assert
        AssertAllOperationsAllowed(
            () => CreateProduct(status),
            IdentityChanges);
    }

    [Fact]
    public void Identity_Fields_ShouldAllowSameValues_WhenActive()
    {
        Product product = CreateProduct(ProductStatus.Active);

        Action[] operations =
        [
        () => product.Rename(product.Name),
        () => product.ChangeSku(product.Sku),
        () => product.ChangeModelNumber(product.ModelNumber),
        () => product.ChangeCategory(product.CategoryId),
        () => product.ChangeBrand(product.BrandId),
        () => product.ChangeGtin(product.Gtin)
        ];

        foreach (Action operation in operations)
        {
            operation.Should().NotThrow();
        }
    }

    [Fact]
    public void Identity_Fields_ShouldNotBeEditable_WhenActive()
    {
        Product product = CreateProduct(ProductStatus.Active);

        Action rename = () => product.Rename("Another name");

        rename.Should()
            .Throw<DomainException>()
            .WithMessage($"*{IdentityActiveError}*");


        Action sku = () => product.ChangeSku("NEW-SKU");

        sku.Should()
            .Throw<DomainException>()
            .WithMessage($"*{IdentityActiveError}*");


        Action model = () => product.ChangeModelNumber("NEW-MODEL");

        model.Should()
            .Throw<DomainException>()
            .WithMessage($"*{IdentityActiveError}*");


        Action category = () => product.ChangeCategory(Guid.NewGuid());

        category.Should()
            .Throw<DomainException>()
            .WithMessage($"*{IdentityActiveError}*");


        Action brand = () => product.ChangeBrand(Guid.NewGuid());

        brand.Should()
            .Throw<DomainException>()
            .WithMessage($"*{IdentityActiveError}*");


        Action gtin = () => product.ChangeGtin("9999999999999");

        gtin.Should()
            .Throw<DomainException>()
            .WithMessage($"*{IdentityActiveError}*");
    }

    [Fact]
    public void Identity_Fields_ShouldAllowNoOp_WhenActive()
    {
        Product product = CreateProduct(ProductStatus.Active);

        Action rename = () => product.Rename(product.Name);
        Action sku = () => product.ChangeSku(product.Sku);
        Action model = () => product.ChangeModelNumber(product.ModelNumber);
        Action category = () => product.ChangeCategory(product.CategoryId);
        Action brand = () => product.ChangeBrand(product.BrandId);
        Action gtin = () => product.ChangeGtin(product.Gtin);

        rename.Should().NotThrow();
        sku.Should().NotThrow();
        model.Should().NotThrow();
        category.Should().NotThrow();
        brand.Should().NotThrow();
        gtin.Should().NotThrow();
    }

    [Fact]
    public void Identity_Fields_ShouldNotBeEditable_WhenDiscontinued()
    {
        AssertAllOperationsRejected(
            () => CreateProduct(ProductStatus.Discontinued),
            IdentityChanges,
            DiscontinuedError);
    }

    [Fact]
    public void Identity_Fields_ShouldNotBeEditable_WhenDeleted()
    {
        AssertAllOperationsRejected(
            CreateDeletedProduct,
            IdentityChanges,
            DeletedError);
    }

    [Theory]
    [InlineData("Model")]
    public void IdentityChange_ShouldNotBeAllowed_WhenActive(string _)
    {
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Active);

        Action act = () => product.ChangeModelNumber("NEW-MODEL");

        act.Should()
            .Throw<DomainException>();
    }

    // ------------------------------------------------------------
    // Active product publication invariants
    // ------------------------------------------------------------

    [Fact]
    public void Active_Product_ShouldNotAllow_ClearingDescription()
    {
        // Arrange
        Product product = CreateProduct(ProductStatus.Active);

        // Act
        Action act = () => product.UpdateDescription("   ");

        // Assert
        act.Should()
            .Throw<DomainException>()
            .WithMessage("Нельзя очистить описание активного товара.");
    }

    [Fact]
    public void Active_Product_ShouldNotAllow_RemovingLastImage()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Active);

        ProductImage image = product.Images.Single();

        // Act
        Action act = () => product.RemoveImage(image.Id);

        // Assert
        act.Should()
            .Throw<DomainException>()
            .WithMessage(
                "Нельзя удалить единственное изображение активного товара.");

        product.Images.Should().ContainSingle();
        product.Images.Single().IsMain.Should().BeTrue();
    }

    // ------------------------------------------------------------
    // Test helpers
    // ------------------------------------------------------------

    private static Product CreateProduct(ProductStatus status)
    {
        return ProductTestData.CreateValidProduct(status: status);
    }

    private static Product CreateDeletedProduct()
    {
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Draft,
            initialStock: 0);

        product.Delete();

        return product;
    }

    private static void AssertAllOperationsAllowed(
        Func<Product> productFactory,
        IEnumerable<Action<Product>> operations)
    {
        foreach (Action<Product> operation in operations)
        {
            Product product = productFactory();

            Action act = () => operation(product);

            act.Should().NotThrow();
        }
    }

    private static void AssertAllOperationsRejected(
        Func<Product> productFactory,
        IEnumerable<Action<Product>> operations,
        string expectedMessage)
    {
        foreach (Action<Product> operation in operations)
        {
            Product product = productFactory();

            Action act = () => operation(product);

            act.Should()
                .Throw<DomainException>()
                .WithMessage(expectedMessage);
        }
    }
}
