using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class AgentStepResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EndSignalPending",
                schema: "nhai",
                table: "AssistantRun",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ResultJson",
                schema: "nhai",
                table: "AssistantRun",
                type: "nvarchar(max)",
                maxLength: 100000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResultSchemaJson",
                schema: "nhai",
                table: "AssistantAgentSkillDefinition",
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssistantRun_EndSignalPending_EndedAt",
                schema: "nhai",
                table: "AssistantRun",
                columns: new[] { "EndSignalPending", "EndedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AssistantRun_EndSignalPending_EndedAt",
                schema: "nhai",
                table: "AssistantRun");

            migrationBuilder.DropColumn(
                name: "EndSignalPending",
                schema: "nhai",
                table: "AssistantRun");

            migrationBuilder.DropColumn(
                name: "ResultJson",
                schema: "nhai",
                table: "AssistantRun");

            migrationBuilder.DropColumn(
                name: "ResultSchemaJson",
                schema: "nhai",
                table: "AssistantAgentSkillDefinition");
        }
    }
}
