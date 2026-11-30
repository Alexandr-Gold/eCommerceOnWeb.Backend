using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Domain.Exceptions;
using FluentAssertions;

namespace eCommerceOnWeb.Backend.Domain.UnitTests.Aggregates.ProductAggregate;

public class ProductEditingTests
{
    [Fact]
    public void Draft_Product_ShouldAllow_Rename()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Draft);

        // Act
        product.Rename("New Smartphone");

        // Assert
        product.Name.Should().Be("New Smartphone");
    }

    [Fact]
    public void Active_Product_ShouldNotAllow_Rename()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Active);

        // Act
        Action act = () => product.Rename("New Smartphone");

        // Assert
        act.Should()
            .Throw<DomainException>()
            .WithMessage("Активный товар нельзя редактировать.");
    }

    [Fact]
    public void Inactive_Product_ShouldAllow_Rename()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Inactive);

        // Act
        product.Rename("New Smartphone");

        // Assert
        product.Name.Should().Be("New Smartphone");
    }

    [Fact]
    public void Draft_Product_ShouldAllow_ChangeSku()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Draft);

        // Act
        product.ChangeSku("new-sku");

        // Assert
        product.Sku.Should().Be("NEW-SKU");
    }

    [Fact]
    public void Active_Product_ShouldNotAllow_ChangeSku()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Active);

        // Act
        Action act = () => product.ChangeSku("new-sku");

        // Assert
        act.Should()
            .Throw<DomainException>()
            .WithMessage("Активный товар нельзя редактировать.");
    }

    [Fact]
    public void Inactive_Product_ShouldAllow_ChangeSku()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Inactive);

        // Act
        product.ChangeSku("new-sku");

        // Assert
        product.Sku.Should().Be("NEW-SKU");
    }

    [Fact]
    public void Draft_Product_ShouldAllow_UpdateDescription()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Draft);

        // Act
        product.UpdateDescription("Updated description");

        // Assert
        product.Description.Should().Be("Updated description");
    }

    [Fact]
    public void Active_Product_ShouldNotAllow_UpdateDescription()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Active);

        // Act
        Action act = () => product.UpdateDescription("Updated description");

        // Assert
        act.Should()
            .Throw<DomainException>()
            .WithMessage("Активный товар нельзя редактировать.");
    }

    [Fact]
    public void Inactive_Product_ShouldAllow_UpdateDescription()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Inactive);

        // Act
        product.UpdateDescription("Updated description");

        // Assert
        product.Description.Should().Be("Updated description");
    }

    [Fact]
    public void Draft_Product_ShouldAllow_ChangePrice()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Draft);

        // Act
        product.ChangePrice(new Money(1999m, "USD"));

        // Assert
        product.Price.Amount.Should().Be(1999m);
        product.Price.Currency.Should().Be("USD");
    }

    [Fact]
    public void Active_Product_ShouldNotAllow_ChangePrice()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Active);

        // Act
        Action act = () => product.ChangePrice(new Money(1999m, "USD"));

        // Assert
        act.Should()
            .Throw<DomainException>()
            .WithMessage("Активный товар нельзя редактировать.");
    }

    [Fact]
    public void Inactive_Product_ShouldAllow_ChangePrice()
    {
        // Arrange
        Product product = ProductTestData.CreateValidProduct(
            status: ProductStatus.Inactive);

        // Act
        product.ChangePrice(new Money(1999m, "USD"));

        // Assert
        product.Price.Amount.Should().Be(1999m);
        product.Price.Currency.Should().Be("USD");
    }
}