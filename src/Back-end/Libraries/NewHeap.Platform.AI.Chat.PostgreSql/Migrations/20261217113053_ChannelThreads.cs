using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class ChannelThreads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Channel",
                schema: "nhai",
                table: "AssistantQueuedInput",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorId",
                schema: "nhai",
                table: "AssistantQueuedInput",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorName",
                schema: "nhai",
                table: "AssistantQueuedInput",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Channel",
                schema: "nhai",
                table: "AssistantMessage",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorId",
                schema: "nhai",
                table: "AssistantMessage",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorName",
                schema: "nhai",
                table: "AssistantMessage",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsContext",
                schema: "nhai",
                table: "AssistantMessage",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Channel",
                schema: "nhai",
                table: "AssistantQueuedInput");

            migrationBuilder.DropColumn(
                name: "ExternalAuthorId",
                schema: "nhai",
                table: "AssistantQueuedInput");

            migrationBuilder.DropColumn(
                name: "ExternalAuthorName",
                schema: "nhai",
                table: "AssistantQueuedInput");

            migrationBuilder.DropColumn(
                name: "Channel",
                schema: "nhai",
                table: "AssistantMessage");

            migrationBuilder.DropColumn(
                name: "ExternalAuthorId",
                schema: "nhai",
                table: "AssistantMessage");

            migrationBuilder.DropColumn(
                name: "ExternalAuthorName",
                schema: "nhai",
                table: "AssistantMessage");

            migrationBuilder.DropColumn(
                name: "IsContext",
                schema: "nhai",
                table: "AssistantMessage");
        }
    }
}
