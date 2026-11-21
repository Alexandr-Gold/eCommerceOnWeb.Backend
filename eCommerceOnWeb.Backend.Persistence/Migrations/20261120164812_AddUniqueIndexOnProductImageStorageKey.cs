using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace eCommerceOnWeb.Backend.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueIndexOnProductImageStorageKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_product_images_product_id",
                table: "product_images");

            migrationBuilder.AddColumn<string>(
                name: "storage_key_normalized",
                table: "product_images",
                type: "text",
                nullable: false,
                computedColumnSql: "lower(storage_key)",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "IX_product_images_product_id_storage_key_normalized",
                table: "product_images",
                columns: new[] { "product_id", "storage_key_normalized" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_product_images_product_id_storage_key_normalized",
                table: "product_images");

            migrationBuilder.DropColumn(
                name: "storage_key_normalized",
                table: "product_images");

            migrationBuilder.CreateIndex(
                name: "IX_product_images_product_id",
                table: "product_images",
                column: "product_id");
        }
    }
}
