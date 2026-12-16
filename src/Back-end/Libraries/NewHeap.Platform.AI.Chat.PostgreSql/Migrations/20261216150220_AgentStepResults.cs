using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.PostgreSql.Migrations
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
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ResultJson",
                schema: "nhai",
                table: "AssistantRun",
                type: "character varying(100000)",
                maxLength: 100000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ResultSchemaJson",
                schema: "nhai",
                table: "AssistantAgentSkillDefinition",
                type: "character varying(8000)",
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
