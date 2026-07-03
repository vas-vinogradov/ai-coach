using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Roadmap80Coach.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddReasoningObservability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reasoning_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    raw_input_id = table.Column<Guid>(type: "uuid", nullable: true),
                    command_proposal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    evidence_summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    total_duration_ms = table.Column<long>(type: "bigint", nullable: true),
                    ai_latency_ms = table.Column<long>(type: "bigint", nullable: true),
                    context_resolution_latency_ms = table.Column<long>(type: "bigint", nullable: true),
                    clarification_count = table.Column<int>(type: "integer", nullable: false),
                    proposal_decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    ai_failure_count = table.Column<int>(type: "integer", nullable: false),
                    validation_failure_count = table.Column<int>(type: "integer", nullable: false),
                    diagnostics_json = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reasoning_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_reasoning_sessions_command_proposals_command_proposal_id",
                        column: x => x.command_proposal_id,
                        principalTable: "command_proposals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reasoning_sessions_raw_inputs_raw_input_id",
                        column: x => x.raw_input_id,
                        principalTable: "raw_inputs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reasoning_trace_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reasoning_session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<int>(type: "integer", nullable: false),
                    timestamp_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    stage = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    capability = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    duration_ms = table.Column<long>(type: "bigint", nullable: true),
                    input_summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    output_summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    diagnostics_json = table.Column<string>(type: "jsonb", nullable: true),
                    ai_model = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    input_tokens = table.Column<int>(type: "integer", nullable: true),
                    output_tokens = table.Column<int>(type: "integer", nullable: true),
                    total_tokens = table.Column<int>(type: "integer", nullable: true),
                    latency_ms = table.Column<long>(type: "bigint", nullable: true),
                    confidence = table.Column<decimal>(type: "numeric(5,4)", precision: 5, scale: 4, nullable: true),
                    error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reasoning_trace_events", x => x.id);
                    table.ForeignKey(
                        name: "fk_reasoning_trace_events_reasoning_sessions_reasoning_session",
                        column: x => x.reasoning_session_id,
                        principalTable: "reasoning_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reasoning_sessions_command_proposal_id",
                table: "reasoning_sessions",
                column: "command_proposal_id");

            migrationBuilder.CreateIndex(
                name: "ix_reasoning_sessions_raw_input_id",
                table: "reasoning_sessions",
                column: "raw_input_id");

            migrationBuilder.CreateIndex(
                name: "ix_reasoning_trace_events_reasoning_session_id_sequence",
                table: "reasoning_trace_events",
                columns: new[] { "reasoning_session_id", "sequence" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reasoning_trace_events");

            migrationBuilder.DropTable(
                name: "reasoning_sessions");
        }
    }
}
