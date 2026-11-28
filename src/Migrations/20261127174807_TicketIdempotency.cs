using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlowApi.Migrations
{
    /// <inheritdoc />
    public partial class TicketIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "Tickets",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ProcessedAt",
                table: "Tickets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_IdempotencyKey",
                table: "Tickets",
                column: "IdempotencyKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tickets_IdempotencyKey",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "ProcessedAt",
                table: "Tickets");
        }
    }
}
