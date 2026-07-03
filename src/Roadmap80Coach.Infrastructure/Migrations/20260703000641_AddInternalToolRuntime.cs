using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Roadmap80Coach.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddInternalToolRuntime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tool_invocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reasoning_session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    draft_proposal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    command_proposal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    raw_input_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tool_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    tool_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    capability = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    actor = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    input_json = table.Column<string>(type: "jsonb", nullable: false),
                    input_summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    duration_ms = table.Column<long>(type: "bigint", nullable: true),
                    diagnostics_json = table.Column<string>(type: "jsonb", nullable: true),
                    error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tool_invocations", x => x.id);
                    table.ForeignKey(
                        name: "fk_tool_invocations_command_proposals_command_proposal_id",
                        column: x => x.command_proposal_id,
                        principalTable: "command_proposals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tool_invocations_draft_proposals_draft_proposal_id",
                        column: x => x.draft_proposal_id,
                        principalTable: "draft_proposals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tool_invocations_raw_inputs_raw_input_id",
                        column: x => x.raw_input_id,
                        principalTable: "raw_inputs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tool_invocations_reasoning_sessions_reasoning_session_id",
                        column: x => x.reasoning_session_id,
                        principalTable: "reasoning_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tool_results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tool_invocation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    success = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    output_json = table.Column<string>(type: "jsonb", nullable: false),
                    output_summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    observations_json = table.Column<string>(type: "jsonb", nullable: true),
                    created_object_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    created_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_object_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    updated_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    validation_errors_json = table.Column<string>(type: "jsonb", nullable: true),
                    warnings_json = table.Column<string>(type: "jsonb", nullable: true),
                    diagnostics_json = table.Column<string>(type: "jsonb", nullable: true),
                    error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tool_results", x => x.id);
                    table.ForeignKey(
                        name: "fk_tool_results_tool_invocations_tool_invocation_id",
                        column: x => x.tool_invocation_id,
                        principalTable: "tool_invocations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_tool_invocations_command_proposal_id",
                table: "tool_invocations",
                column: "command_proposal_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_invocations_draft_proposal_id",
                table: "tool_invocations",
                column: "draft_proposal_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_invocations_raw_input_id",
                table: "tool_invocations",
                column: "raw_input_id");

            migrationBuilder.CreateIndex(
                name: "ix_tool_invocations_reasoning_session_id_sequence",
                table: "tool_invocations",
                columns: new[] { "reasoning_session_id", "sequence" });

            migrationBuilder.CreateIndex(
                name: "ix_tool_invocations_started_at_utc",
                table: "tool_invocations",
                column: "started_at_utc");

            migrationBuilder.CreateIndex(
                name: "ix_tool_invocations_status",
                table: "tool_invocations",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "ix_tool_invocations_tool_name",
                table: "tool_invocations",
                column: "tool_name");

            migrationBuilder.CreateIndex(
                name: "ix_tool_results_tool_invocation_id",
                table: "tool_results",
                column: "tool_invocation_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tool_results");

            migrationBuilder.DropTable(
                name: "tool_invocations");
        }
    }
}
