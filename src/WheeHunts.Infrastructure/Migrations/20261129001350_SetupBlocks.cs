using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SetupBlocks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SetupBlocksJson",
                table: "scenes",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]"); // existing rows get no parent content ("" is not valid jsonb)
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SetupBlocksJson",
                table: "scenes");
        }
    }
}
