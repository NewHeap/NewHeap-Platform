using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class AgentRunSettingsMemorySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MemorySchemaJson",
                schema: "nhai",
                table: "AssistantAgentRunConfiguration",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MemorySchemaVersion",
                schema: "nhai",
                table: "AssistantAgentRunConfiguration",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MemorySchemaJson",
                schema: "nhai",
                table: "AssistantAgentRunConfiguration");

            migrationBuilder.DropColumn(
                name: "MemorySchemaVersion",
                schema: "nhai",
                table: "AssistantAgentRunConfiguration");
        }
    }
}
