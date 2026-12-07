using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PulseForms.Realtime.Migrations
{
    /// <inheritdoc />
    public partial class NotificationReceiptsAndCorrelation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CorrelationId",
                schema: "realtime",
                table: "NotificationDeliveries",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReceivedAt",
                schema: "realtime",
                table: "NotificationDeliveries",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CorrelationId",
                schema: "realtime",
                table: "NotificationDeliveries");

            migrationBuilder.DropColumn(
                name: "ReceivedAt",
                schema: "realtime",
                table: "NotificationDeliveries");
        }
    }
}
