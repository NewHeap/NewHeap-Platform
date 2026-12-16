using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.SqlServer.Migrations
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
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MemorySchemaVersion",
                schema: "nhai",
                table: "AssistantAgentRunConfiguration",
                type: "int",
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
