using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlowApi.Migrations
{
    /// <inheritdoc />
    public partial class MergeLoginIntoUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PasswordHash",
                table: "Users",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                INSERT INTO "Users" ("Name", "Email", "CreatedAt", "IsAdmin")
                SELECT l."Name", l."Email", l."CreatedAt", false
                FROM "Logins" l
                WHERE NOT EXISTS (SELECT 1 FROM "Users" u WHERE u."Email" = l."Email");

                UPDATE "Users" u SET "PasswordHash" = l."Password"
                FROM "Logins" l WHERE u."Email" = l."Email";
                """);

            migrationBuilder.DropTable(
                name: "Logins");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PasswordHash",
                table: "Users");

            migrationBuilder.CreateTable(
                name: "Logins",
                columns: table => new
                {
                    Email = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Password = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Logins", x => x.Email);
                });
        }
    }
}
