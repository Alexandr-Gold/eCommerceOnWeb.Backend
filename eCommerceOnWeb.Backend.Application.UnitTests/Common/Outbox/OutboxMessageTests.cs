using eCommerceOnWeb.Backend.Application.Common.Outbox;
using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate.Events;
using eCommerceOnWeb.Backend.Domain.Common;
using FluentAssertions;

namespace eCommerceOnWeb.Backend.Application.UnitTests.Common.Outbox;

public sealed class OutboxMessageTests
{
    [Fact]
    public void FromDomainEvent_ShouldCreateOutboxMessage_WithEventIdAndOccurredOnUtc()
    {
        ProductCreatedEvent original = new(
            Guid.NewGuid(), "SKU-1", Money.Create(999.99m, "USD"));

        OutboxMessage msg = OutboxMessage.FromDomainEvent(original);

        msg.Id.Should().Be(original.EventId);
        msg.OccurredOnUtc.Should().Be(original.OccurredOnUtc);
        msg.Type.Should().Contain(nameof(ProductCreatedEvent));
        msg.Content.Should().NotBeNullOrEmpty();
        msg.Content.Should().StartWith("{");
        msg.ProcessedOnUtc.Should().BeNull();
        msg.Error.Should().BeNull();
        msg.RetryCount.Should().Be(0);
    }

    [Fact]
    public void FromDomainEvent_NullEvent_Throws()
    {
        Action act = () => OutboxMessage.FromDomainEvent(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToDomainEvent_ProductCreatedEvent_RoundTrip_PreservesAllFields()
    {
        ProductCreatedEvent original = new(
            Guid.NewGuid(), "SKU-1", Money.Create(999.99m, "USD"));

        OutboxMessage msg = OutboxMessage.FromDomainEvent(original);
        DomainEvent restored = msg.ToDomainEvent();

        restored.Should().BeOfType<ProductCreatedEvent>();
        restored.EventId.Should().Be(original.EventId);
        restored.OccurredOnUtc.Should().Be(original.OccurredOnUtc);

        ProductCreatedEvent pce = (ProductCreatedEvent)restored;
        pce.ProductId.Should().Be(original.ProductId);
        pce.Sku.Should().Be(original.Sku);
        pce.Price.Should().Be(original.Price);
    }

    [Fact]
    public void ToDomainEvent_ProductDeletedEvent_RoundTrip_PreservesEventId()
    {
        ProductDeletedEvent original = new(Guid.NewGuid());

        OutboxMessage msg = OutboxMessage.FromDomainEvent(original);
        DomainEvent restored = msg.ToDomainEvent();

        restored.Should().BeOfType<ProductDeletedEvent>();
        restored.EventId.Should().Be(original.EventId);
        restored.OccurredOnUtc.Should().Be(original.OccurredOnUtc);

        ((ProductDeletedEvent)restored).ProductId.Should().Be(original.ProductId);
    }

    [Fact]
    public void ToDomainEvent_ProductPriceChangedEvent_RoundTrip_PreservesMoney()
    {
        ProductPriceChangedEvent original = new(
            Guid.NewGuid(),
            Money.Create(100m, "USD"),
            Money.Create(200m, "USD"));

        OutboxMessage msg = OutboxMessage.FromDomainEvent(original);
        DomainEvent restored = msg.ToDomainEvent();

        restored.EventId.Should().Be(original.EventId);

        ProductPriceChangedEvent pce = (ProductPriceChangedEvent)restored;
        pce.OldPrice.Should().Be(original.OldPrice);
        pce.NewPrice.Should().Be(original.NewPrice);
    }
}
