using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Roadmap80Coach.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCommandProposalPlannerSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "planner_source",
                table: "command_proposals",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "rule_based");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "planner_source",
                table: "command_proposals");
        }
    }
}
