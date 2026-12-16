using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class WebhookTriggersAsData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SubjectField",
                schema: "nhai",
                table: "AssistantAgentTriggerDefinition",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SubjectType",
                schema: "nhai",
                table: "AssistantAgentTriggerDefinition",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssistantAgentWebhookSecret",
                schema: "nhai",
                columns: table => new
                {
                    TriggerId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ProtectedSecret = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    PreviousProtectedSecret = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PreviousValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    FetchedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    FetchedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    RotatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ConcurrencyStamp = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssistantAgentWebhookSecret", x => x.TriggerId);
                });

            migrationBuilder.CreateTable(
                name: "AssistantWebhookDelivery",
                schema: "nhai",
                columns: table => new
                {
                    TriggerId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DeliveryId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssistantWebhookDelivery", x => new { x.TriggerId, x.DeliveryId });
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssistantWebhookDelivery_TriggerId_ReceivedAt",
                schema: "nhai",
                table: "AssistantWebhookDelivery",
                columns: new[] { "TriggerId", "ReceivedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssistantAgentWebhookSecret",
                schema: "nhai");

            migrationBuilder.DropTable(
                name: "AssistantWebhookDelivery",
                schema: "nhai");

            migrationBuilder.DropColumn(
                name: "SubjectField",
                schema: "nhai",
                table: "AssistantAgentTriggerDefinition");

            migrationBuilder.DropColumn(
                name: "SubjectType",
                schema: "nhai",
                table: "AssistantAgentTriggerDefinition");
        }
    }
}
