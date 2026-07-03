using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Roadmap80Coach.Infrastructure.Migrations
{
    public partial class AddDraftProposals : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "draft_proposals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    raw_input_id = table.Column<Guid>(type: "uuid", nullable: true),
                    command_proposal_id = table.Column<Guid>(type: "uuid", nullable: true),
                    capability = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    target = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    structured_fields_json = table.Column<string>(type: "jsonb", nullable: false),
                    narrative = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    resolved_context_json = table.Column<string>(type: "jsonb", nullable: true),
                    completion_diagnostics_json = table.Column<string>(type: "jsonb", nullable: true),
                    validation_result_json = table.Column<string>(type: "jsonb", nullable: true),
                    reasoning_trace_json = table.Column<string>(type: "jsonb", nullable: false),
                    iteration_count = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_draft_proposals", x => x.id);
                    table.ForeignKey(
                        name: "fk_draft_proposals_command_proposals_command_proposal_id",
                        column: x => x.command_proposal_id,
                        principalTable: "command_proposals",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_draft_proposals_raw_inputs_raw_input_id",
                        column: x => x.raw_input_id,
                        principalTable: "raw_inputs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_draft_proposals_command_proposal_id",
                table: "draft_proposals",
                column: "command_proposal_id");

            migrationBuilder.CreateIndex(
                name: "ix_draft_proposals_raw_input_id",
                table: "draft_proposals",
                column: "raw_input_id");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "draft_proposals");
        }
    }
}
