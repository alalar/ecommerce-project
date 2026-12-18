using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Api.Migrations
{
    /// <inheritdoc />
    public partial class PaymentAttemptIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentLogs_OrderHeaderId",
                table: "PaymentLogs");

            migrationBuilder.AddColumn<string>(
                name: "PaymentAttemptKey",
                table: "PaymentLogs",
                type: "TEXT",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PaymentAttemptNumber",
                table: "PaymentLogs",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentOperationId",
                table: "PaymentLogs",
                type: "TEXT",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderOrderId",
                table: "PaymentLogs",
                type: "TEXT",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_OrderHeaderId_PaymentGateway_PaymentAttemptNumber",
                table: "PaymentLogs",
                columns: new[] { "OrderHeaderId", "PaymentGateway", "PaymentAttemptNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_OrderHeaderId_PaymentGateway_PaymentOperationId",
                table: "PaymentLogs",
                columns: new[] { "OrderHeaderId", "PaymentGateway", "PaymentOperationId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_OrderHeaderId_PaymentGateway_ProviderOrderId",
                table: "PaymentLogs",
                columns: new[] { "OrderHeaderId", "PaymentGateway", "ProviderOrderId" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_PaymentGateway_PaymentAttemptKey",
                table: "PaymentLogs",
                columns: new[] { "PaymentGateway", "PaymentAttemptKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_PaymentGateway_PaymentOperationId",
                table: "PaymentLogs",
                columns: new[] { "PaymentGateway", "PaymentOperationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PaymentLogs_OrderHeaderId_PaymentGateway_PaymentAttemptNumber",
                table: "PaymentLogs");

            migrationBuilder.DropIndex(
                name: "IX_PaymentLogs_OrderHeaderId_PaymentGateway_PaymentOperationId",
                table: "PaymentLogs");

            migrationBuilder.DropIndex(
                name: "IX_PaymentLogs_OrderHeaderId_PaymentGateway_ProviderOrderId",
                table: "PaymentLogs");

            migrationBuilder.DropIndex(
                name: "IX_PaymentLogs_PaymentGateway_PaymentAttemptKey",
                table: "PaymentLogs");

            migrationBuilder.DropIndex(
                name: "IX_PaymentLogs_PaymentGateway_PaymentOperationId",
                table: "PaymentLogs");

            migrationBuilder.DropColumn(
                name: "PaymentAttemptKey",
                table: "PaymentLogs");

            migrationBuilder.DropColumn(
                name: "PaymentAttemptNumber",
                table: "PaymentLogs");

            migrationBuilder.DropColumn(
                name: "PaymentOperationId",
                table: "PaymentLogs");

            migrationBuilder.DropColumn(
                name: "ProviderOrderId",
                table: "PaymentLogs");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_OrderHeaderId",
                table: "PaymentLogs",
                column: "OrderHeaderId");
        }
    }
}
