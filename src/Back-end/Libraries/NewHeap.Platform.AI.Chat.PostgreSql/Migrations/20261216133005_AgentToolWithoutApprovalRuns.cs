using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NewHeap.Platform.AI.Chat.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class AgentToolWithoutApprovalRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WithoutApprovalMark",
                schema: "nhai",
                table: "AssistantApproval",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxRunsPerDay",
                schema: "nhai",
                table: "AssistantAgentToolSwitch",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReasonCode",
                schema: "nhai",
                table: "AssistantAgentToolSwitch",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleScriptsHash",
                schema: "nhai",
                table: "AssistantAgentToolSwitch",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssistantWithoutApprovalRun",
                schema: "nhai",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AgentId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ToolId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    SwitchVersion = table.Column<int>(type: "integer", nullable: false),
                    Source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RuleScriptHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    RuleScriptVersion = table.Column<int>(type: "integer", nullable: true),
                    ExecutedByApplication = table.Column<bool>(type: "boolean", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    InvocationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovalId = table.Column<Guid>(type: "uuid", nullable: true),
                    RunId = table.Column<Guid>(type: "uuid", nullable: true),
                    RanAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    OutcomeCode = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssistantWithoutApprovalRun", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssistantWithoutApprovalRun_AssistantAgent_AgentId",
                        column: x => x.AgentId,
                        principalSchema: "nhai",
                        principalTable: "AssistantAgent",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssistantWithoutApprovalRun_AgentId_ToolId_Day_Number",
                schema: "nhai",
                table: "AssistantWithoutApprovalRun",
                columns: new[] { "AgentId", "ToolId", "Day", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssistantWithoutApprovalRun_AgentId_ToolId_SwitchVersion_Cl~",
                schema: "nhai",
                table: "AssistantWithoutApprovalRun",
                columns: new[] { "AgentId", "ToolId", "SwitchVersion", "ClosedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AssistantWithoutApprovalRun_ApprovalId",
                schema: "nhai",
                table: "AssistantWithoutApprovalRun",
                column: "ApprovalId");

            migrationBuilder.CreateIndex(
                name: "IX_AssistantWithoutApprovalRun_Day_AgentId",
                schema: "nhai",
                table: "AssistantWithoutApprovalRun",
                columns: new[] { "Day", "AgentId" });

            migrationBuilder.CreateIndex(
                name: "IX_AssistantWithoutApprovalRun_InvocationId",
                schema: "nhai",
                table: "AssistantWithoutApprovalRun",
                column: "InvocationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssistantWithoutApprovalRun",
                schema: "nhai");

            migrationBuilder.DropColumn(
                name: "WithoutApprovalMark",
                schema: "nhai",
                table: "AssistantApproval");

            migrationBuilder.DropColumn(
                name: "MaxRunsPerDay",
                schema: "nhai",
                table: "AssistantAgentToolSwitch");

            migrationBuilder.DropColumn(
                name: "ReasonCode",
                schema: "nhai",
                table: "AssistantAgentToolSwitch");

            migrationBuilder.DropColumn(
                name: "RuleScriptsHash",
                schema: "nhai",
                table: "AssistantAgentToolSwitch");
        }
    }
}
