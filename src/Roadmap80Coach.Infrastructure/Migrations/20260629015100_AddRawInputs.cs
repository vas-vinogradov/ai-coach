using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Roadmap80Coach.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRawInputs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "raw_input_id",
                table: "command_proposals",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "raw_inputs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    raw_message = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    received_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_raw_inputs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_command_proposals_raw_input_id",
                table: "command_proposals",
                column: "raw_input_id");

            migrationBuilder.AddForeignKey(
                name: "fk_command_proposals_raw_inputs_raw_input_id",
                table: "command_proposals",
                column: "raw_input_id",
                principalTable: "raw_inputs",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_command_proposals_raw_inputs_raw_input_id",
                table: "command_proposals");

            migrationBuilder.DropTable(
                name: "raw_inputs");

            migrationBuilder.DropIndex(
                name: "ix_command_proposals_raw_input_id",
                table: "command_proposals");

            migrationBuilder.DropColumn(
                name: "raw_input_id",
                table: "command_proposals");
        }
    }
}
