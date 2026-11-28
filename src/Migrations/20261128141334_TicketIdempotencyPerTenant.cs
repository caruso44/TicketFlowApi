using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TicketFlowApi.Migrations
{
    /// <inheritdoc />
    public partial class TicketIdempotencyPerTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tickets_IdempotencyKey",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_TenantId",
                table: "Tickets");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_TenantId_IdempotencyKey",
                table: "Tickets",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Tickets_TenantId_IdempotencyKey",
                table: "Tickets");

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_IdempotencyKey",
                table: "Tickets",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_TenantId",
                table: "Tickets",
                column: "TenantId");
        }
    }
}
