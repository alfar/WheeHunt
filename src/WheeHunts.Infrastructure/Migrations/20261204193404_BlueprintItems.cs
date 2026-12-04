using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BlueprintItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ItemsJson",
                table: "blueprints",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ItemsJson",
                table: "blueprints");
        }
    }
}
