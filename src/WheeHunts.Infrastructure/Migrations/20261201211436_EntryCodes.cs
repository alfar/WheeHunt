using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class EntryCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_entry_points_HuntId",
                table: "entry_points");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "entry_points",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "");

            // Cards that are already printed get a code too: 8 hex digits (0-9, A-F), which is also typeable.
            // Hex digits only repeat by chance, and the unique index below would catch that.
            migrationBuilder.Sql(
                "UPDATE entry_points SET \"Code\" = upper(substr(md5(\"Id\"::text || random()::text), 1, 8)) WHERE \"Code\" = '';");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                table: "entry_points",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(16)",
                oldMaxLength: 16,
                oldDefaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_entry_points_HuntId_Code",
                table: "entry_points",
                columns: new[] { "HuntId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_entry_points_HuntId_Code",
                table: "entry_points");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "entry_points");

            migrationBuilder.CreateIndex(
                name: "IX_entry_points_HuntId",
                table: "entry_points",
                column: "HuntId");
        }
    }
}
