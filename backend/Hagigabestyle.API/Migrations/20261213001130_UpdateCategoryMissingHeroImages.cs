using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagigabestyle.API.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCategoryMissingHeroImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-baking-trays.jpg' WHERE "Id" = 12;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-casseroles.jpg' WHERE "Id" = 9;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-wooden-utensils.jpg' WHERE "Id" = 13;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-event-accessories.jpg' WHERE "Id" = 16;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-aluminum-pans.jpg' WHERE "Id" = 11;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-serving-trays.jpg' WHERE "Id" = 10;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-biodegradable.jpg' WHERE "Id" = 14;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-home-kitchen.jpg' WHERE "Id" = 15;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "Categories" SET "ImageUrl" = NULL WHERE "Id" IN (9, 10, 11, 12, 13, 14, 15, 16);
                """);
        }
    }
}