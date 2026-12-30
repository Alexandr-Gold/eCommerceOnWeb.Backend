namespace eCommerceOnWeb.Backend.WebApi.Contracts.Admin;

public sealed record DiscontinueProductRequest(
    string? Reason = null);
