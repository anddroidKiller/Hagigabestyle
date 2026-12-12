using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagigabestyle.API.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCategoryPlatesCupsGobletsImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-plates.jpg' WHERE "Id" = 1;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-cups-goblets.jpg' WHERE "Id" = 6;
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-plate-set.jpg' WHERE "Id" = 7;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-plates-cups.jpg' WHERE "Id" IN (1, 7);
                UPDATE "Categories" SET "ImageUrl" = 'https://i.postimg.cc/tCH9WqFW/sydwr-swlhn-hgygy-bwwrwd-wzhb.png' WHERE "Id" = 6;
                """);
        }
    }
}