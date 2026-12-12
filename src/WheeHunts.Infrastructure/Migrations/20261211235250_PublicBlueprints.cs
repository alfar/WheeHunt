using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PublicBlueprints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "plans",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecipeJson",
                table: "plans",
                type: "jsonb",
                nullable: true);

            // The column is empty for hunts, but a blueprint reads it as a plain bool: every blueprint that exists is private.
            migrationBuilder.Sql("UPDATE plans SET \"IsPublic\" = FALSE WHERE \"Kind\" = 'blueprint';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "RecipeJson",
                table: "plans");
        }
    }
}
