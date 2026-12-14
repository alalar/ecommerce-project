using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Api.Migrations
{
    /// <inheritdoc />
    public partial class CheckoutReservationsAndIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GatewayEventId",
                table: "PaymentLogs",
                type: "TEXT",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "OrderHeaders",
                type: "TEXT",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PaymentReviewRequired",
                table: "OrderHeaders",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RequestHash",
                table: "OrderHeaders",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReservationExpiresAtUtc",
                table: "OrderHeaders",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrderNumberCounters",
                columns: table => new
                {
                    Year = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    LastSequence = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderNumberCounters", x => x.Year);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentLogs_PaymentGateway_GatewayEventId",
                table: "PaymentLogs",
                columns: new[] { "PaymentGateway", "GatewayEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderHeaders_IdempotencyKey",
                table: "OrderHeaders",
                column: "IdempotencyKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderNumberCounters");

            migrationBuilder.DropIndex(
                name: "IX_PaymentLogs_PaymentGateway_GatewayEventId",
                table: "PaymentLogs");

            migrationBuilder.DropIndex(
                name: "IX_OrderHeaders_IdempotencyKey",
                table: "OrderHeaders");

            migrationBuilder.DropColumn(
                name: "GatewayEventId",
                table: "PaymentLogs");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "OrderHeaders");

            migrationBuilder.DropColumn(
                name: "PaymentReviewRequired",
                table: "OrderHeaders");

            migrationBuilder.DropColumn(
                name: "RequestHash",
                table: "OrderHeaders");

            migrationBuilder.DropColumn(
                name: "ReservationExpiresAtUtc",
                table: "OrderHeaders");
        }
    }
}
