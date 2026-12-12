using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagigabestyle.API.Migrations
{
    /// <inheritdoc />
    public partial class UpdateCategoryPlateSetAndPotsImages : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-plate-set.jpg' WHERE "NameHe" = 'סט צלחות';
                UPDATE "Categories" SET "ImageUrl" = '/images/cat-pots-vases.jpg' WHERE "NameHe" = 'עציצים ואגרטלים';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "Categories" SET "ImageUrl" = NULL WHERE "NameHe" = 'סט צלחות';
                UPDATE "Categories" SET "ImageUrl" = NULL WHERE "NameHe" = 'עציצים ואגרטלים';
                """);
        }
    }
}