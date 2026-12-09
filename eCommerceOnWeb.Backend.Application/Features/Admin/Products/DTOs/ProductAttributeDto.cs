using System.Text.Json;

namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.DTOs;

public sealed record ProductAttributeDto(
string Key,
JsonElement Value);
