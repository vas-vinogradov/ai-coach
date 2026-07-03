using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Roadmap80Coach.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDataOrigins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "weight_logs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "real_user");

            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "run_logs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "real_user");

            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "raw_inputs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "real_user");

            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "meal_logs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "real_user");

            migrationBuilder.AddColumn<string>(
                name: "origin",
                table: "capture_logs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "real_user");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "origin",
                table: "weight_logs");

            migrationBuilder.DropColumn(
                name: "origin",
                table: "run_logs");

            migrationBuilder.DropColumn(
                name: "origin",
                table: "raw_inputs");

            migrationBuilder.DropColumn(
                name: "origin",
                table: "meal_logs");

            migrationBuilder.DropColumn(
                name: "origin",
                table: "capture_logs");
        }
    }
}
