using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.SqlServer.Migrations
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
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorId",
                schema: "nhai",
                table: "AssistantQueuedInput",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorName",
                schema: "nhai",
                table: "AssistantQueuedInput",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Channel",
                schema: "nhai",
                table: "AssistantMessage",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorId",
                schema: "nhai",
                table: "AssistantMessage",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalAuthorName",
                schema: "nhai",
                table: "AssistantMessage",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsContext",
                schema: "nhai",
                table: "AssistantMessage",
                type: "bit",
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
