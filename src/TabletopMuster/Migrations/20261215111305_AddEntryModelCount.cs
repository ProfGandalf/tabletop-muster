using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TabletopMuster.Migrations
{
    /// <inheritdoc />
    public partial class AddEntryModelCount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Factions_GameSystemId",
                table: "Factions");

            migrationBuilder.AddColumn<int>(
                name: "ModelCount",
                table: "ArmyListEntries",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_GameSystems_Name",
                table: "GameSystems",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Factions_GameSystemId_Name",
                table: "Factions",
                columns: new[] { "GameSystemId", "Name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GameSystems_Name",
                table: "GameSystems");

            migrationBuilder.DropIndex(
                name: "IX_Factions_GameSystemId_Name",
                table: "Factions");

            migrationBuilder.DropColumn(
                name: "ModelCount",
                table: "ArmyListEntries");

            migrationBuilder.CreateIndex(
                name: "IX_Factions_GameSystemId",
                table: "Factions",
                column: "GameSystemId");
        }
    }
}
