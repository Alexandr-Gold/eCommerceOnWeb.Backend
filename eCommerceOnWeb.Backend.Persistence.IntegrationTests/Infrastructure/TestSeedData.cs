namespace eCommerceOnWeb.Backend.Persistence.IntegrationTests.Infrastructure;

internal sealed record TestSeedData(
    Guid CategoryId,
    Guid BrandId,
    Guid OtherCategoryId,
    Guid SamsungBrandId,
    Guid SonyBrandId,
    Guid AppleProductId,
    Guid SamsungProductId,
    Guid SonyProductId,
    Guid TestAttributesProductId);

