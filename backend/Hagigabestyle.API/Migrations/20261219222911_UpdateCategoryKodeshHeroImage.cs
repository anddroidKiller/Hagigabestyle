using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagigabestyle.API.Migrations;

/// <inheritdoc />
public partial class UpdateCategoryKodeshHeroImage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE "Categories" SET "ImageUrl" = '/images/cat-kodesh.jpg' WHERE "Id" = 17;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE "Categories" SET "ImageUrl" = '/images/uploads/f1a8dc631eed41e3ae381dbd4331b06f.png' WHERE "Id" = 17;
            """);
    }
}