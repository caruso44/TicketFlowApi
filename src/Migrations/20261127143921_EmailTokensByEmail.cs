using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlowApi.Migrations
{
    /// <inheritdoc />
    public partial class EmailTokensByEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_EmailTokens_Users_UserId",
                table: "EmailTokens");

            migrationBuilder.DropIndex(
                name: "IX_EmailTokens_UserId",
                table: "EmailTokens");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "EmailTokens");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "EmailTokens",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_EmailTokens_UserId",
                table: "EmailTokens",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_EmailTokens_Users_UserId",
                table: "EmailTokens",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
