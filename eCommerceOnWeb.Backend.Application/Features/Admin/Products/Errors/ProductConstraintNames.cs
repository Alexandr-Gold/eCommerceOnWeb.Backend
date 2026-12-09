namespace eCommerceOnWeb.Backend.Application.Features.Admin.Products.Errors;

public static class ProductConstraintNames
{
    // --- Products ---

    public const string SkuUniqueIndex =
        "IX_products_sku";

    public const string GtinUniqueIndex =
        "IX_products_gtin";

    public const string CategoryForeignKey =
        "FK_products_categories_category_id";

    public const string BrandForeignKey =
        "FK_products_brands_brand_id";


    // --- ProductImages ---

    public const string ImageStorageKeyUniqueIndex =
        "IX_product_images_product_id_storage_key_normalized";

    public const string ImageProductForeignKey =
        "FK_product_images_products_product_id";
}