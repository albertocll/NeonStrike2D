using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NeonStrike2D.Backend.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTwoFactor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "TwoFactorEnabled",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "PasswordResetCodes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "password-reset");

            migrationBuilder.CreateIndex(
                name: "IX_PasswordResetCodes_EmailHash_Purpose",
                table: "PasswordResetCodes",
                columns: new[] { "EmailHash", "Purpose" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PasswordResetCodes_EmailHash_Purpose",
                table: "PasswordResetCodes");

            migrationBuilder.DropColumn(
                name: "TwoFactorEnabled",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "PasswordResetCodes");
        }
    }
}
