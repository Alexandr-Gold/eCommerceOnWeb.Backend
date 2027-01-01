using eCommerceOnWeb.Backend.Domain.Aggregates.ProductAggregate;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace eCommerceOnWeb.Backend.Application.Features.Products.Common;

internal static class ProductQueryableExtensions
{
    /// <summary>
    /// Фильтр по JSONB-атрибутам: <c>attributes @&gt; '{"Values":{...}}'::jsonb</c>.
    ///
    /// ProductAttributes сериализуется в колонку attributes под обёрткой "Values"
    /// (<see cref="ProductAttributes.Values"/> — [JsonInclude]) →
    /// JSON в БД = {"Values": {"Color": "...", "StorageGb": "..."}}.
    ///
    /// Все значения атрибутов хранятся как строки (AttributeValueConverter →
    /// always string; seed — strings). Фильтр — exact string match.
    ///
    /// Использует GIN-индекс IX_products_attributes_gin (jsonb_ops → @&gt;).
    /// FromSqlInterpolated — параметризованный (SQL injection safe).
    /// HasQueryFilter(!IsDeleted) + Status == Active + Include(Images) —
    /// добавляются снаружи (EF Core оборачивает в subquery).
    /// </summary>
    public static IQueryable<Product> WhereAttributesContain(
        this DbSet<Product> query,
        IReadOnlyDictionary<string, string> attributes)
    {
        if (attributes is null || attributes.Count == 0)
            return query;

        // ProductAttributes сериализуется как {"Values": {...}} —
        // повторяем обёртку, иначе @> никогда не сматчит.
        Dictionary<string, object> wrapper = new()
        {
            ["Values"] = attributes.ToDictionary(
                kvp => kvp.Key,
                kvp => (object)kvp.Value)
        };

        string json = JsonSerializer.Serialize(wrapper);

        return query.FromSqlInterpolated(
            $"SELECT * FROM products WHERE attributes @> {json}::jsonb");
    }
}
