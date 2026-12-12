using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BlueprintDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AgeMax",
                table: "plans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AgeMin",
                table: "plans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PrepMinutes",
                table: "plans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Reusable",
                table: "plans",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Yields",
                table: "plans",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            // The recipe document becomes columns. The columns are empty for hunts, but a blueprint reads Reusable as a plain
            // bool, so every blueprint gets a value.
            migrationBuilder.Sql("""
                UPDATE plans SET
                    "AgeMin" = ("RecipeJson"->>'ageMin')::int,
                    "AgeMax" = ("RecipeJson"->>'ageMax')::int,
                    "PrepMinutes" = ("RecipeJson"->>'prepMinutes')::int,
                    "Reusable" = COALESCE(("RecipeJson"->>'reusable')::boolean, FALSE),
                    "Yields" = NULLIF(left("RecipeJson"->>'yields', 200), '')
                WHERE "Kind" = 'blueprint' AND "RecipeJson" IS NOT NULL;
                UPDATE plans SET "Reusable" = FALSE WHERE "Kind" = 'blueprint' AND "Reusable" IS NULL;
                """);

            migrationBuilder.CreateTable(
                name: "blueprint_materials",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MaterialId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Optional = table.Column<bool>(type: "boolean", nullable: false),
                    BlueprintId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blueprint_materials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_blueprint_materials_plans_BlueprintId",
                        column: x => x.BlueprintId,
                        principalTable: "plans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_blueprint_materials_BlueprintId",
                table: "blueprint_materials",
                column: "BlueprintId");

            migrationBuilder.CreateIndex(
                name: "IX_blueprint_materials_MaterialId",
                table: "blueprint_materials",
                column: "MaterialId");

            // The recipe's materials and tools become rows (the kind is what the catalogue says; the tools were a plain list).
            migrationBuilder.Sql("""
                INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
                SELECT gen_random_uuid(), p."Id", m->>'id', 'Material',
                       COALESCE((m->>'quantity')::int, 1), COALESCE((m->>'optional')::boolean, FALSE)
                FROM plans p, jsonb_array_elements(COALESCE(p."RecipeJson"->'materials', '[]'::jsonb)) AS m
                WHERE p."Kind" = 'blueprint' AND p."RecipeJson" IS NOT NULL;

                INSERT INTO blueprint_materials ("Id", "BlueprintId", "MaterialId", "Kind", "Quantity", "Optional")
                SELECT gen_random_uuid(), p."Id", t #>> '{}', 'Tool', 1, FALSE
                FROM plans p, jsonb_array_elements(COALESCE(p."RecipeJson"->'tools', '[]'::jsonb)) AS t
                WHERE p."Kind" = 'blueprint' AND p."RecipeJson" IS NOT NULL;
                """);

            migrationBuilder.DropColumn(
                name: "RecipeJson",
                table: "plans");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blueprint_materials");

            migrationBuilder.DropColumn(
                name: "AgeMax",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "AgeMin",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "PrepMinutes",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "Reusable",
                table: "plans");

            migrationBuilder.DropColumn(
                name: "Yields",
                table: "plans");

            migrationBuilder.AddColumn<string>(
                name: "RecipeJson",
                table: "plans",
                type: "jsonb",
                nullable: true);
        }
    }
}
