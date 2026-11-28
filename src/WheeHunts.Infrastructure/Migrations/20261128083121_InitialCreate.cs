using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WheeHunts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "blueprints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Language = table.Column<string>(type: "character varying(35)", maxLength: 35, nullable: true),
                    StartSceneId = table.Column<Guid>(type: "uuid", nullable: true),
                    lineage_source_blueprint_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lineage_source_author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    lineage_license = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blueprints", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "scenes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Medium = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Place = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    BlueprintId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scenes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_scenes_blueprints_BlueprintId",
                        column: x => x.BlueprintId,
                        principalTable: "blueprints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "connections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FromSceneId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToSceneId = table.Column<Guid>(type: "uuid", nullable: false),
                    Enforced = table.Column<bool>(type: "boolean", nullable: false),
                    BlueprintId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_connections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_connections_blueprints_BlueprintId",
                        column: x => x.BlueprintId,
                        principalTable: "blueprints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_connections_scenes_FromSceneId",
                        column: x => x.FromSceneId,
                        principalTable: "scenes",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_connections_scenes_ToSceneId",
                        column: x => x.ToSceneId,
                        principalTable: "scenes",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_blueprints_OwnerId",
                table: "blueprints",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_connections_BlueprintId_FromSceneId_ToSceneId",
                table: "connections",
                columns: new[] { "BlueprintId", "FromSceneId", "ToSceneId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_connections_FromSceneId",
                table: "connections",
                column: "FromSceneId");

            migrationBuilder.CreateIndex(
                name: "IX_connections_ToSceneId",
                table: "connections",
                column: "ToSceneId");

            migrationBuilder.CreateIndex(
                name: "IX_scenes_BlueprintId",
                table: "scenes",
                column: "BlueprintId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "connections");

            migrationBuilder.DropTable(
                name: "scenes");

            migrationBuilder.DropTable(
                name: "blueprints");
        }
    }
}
