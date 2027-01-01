using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NeonStrike2D.Backend.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMatchStatsToGameResult : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CollectiblesCollected",
                table: "GameResults",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DurationSeconds",
                table: "GameResults",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "EnemiesKilled",
                table: "GameResults",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CollectiblesCollected",
                table: "GameResults");

            migrationBuilder.DropColumn(
                name: "DurationSeconds",
                table: "GameResults");

            migrationBuilder.DropColumn(
                name: "EnemiesKilled",
                table: "GameResults");
        }
    }
}
