using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Roadmap80Coach.Infrastructure.Persistence;

#nullable disable

namespace Roadmap80Coach.Infrastructure.Migrations
{
    [DbContext(typeof(CoachDbContext))]
    [Migration("20260630033000_AddEntrySoftDelete")]
    public partial class AddEntrySoftDelete : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            AddSoftDeleteColumns(migrationBuilder, "weight_logs", includeUpdatedAt: true);
            AddSoftDeleteColumns(migrationBuilder, "run_logs", includeUpdatedAt: true);
            AddSoftDeleteColumns(migrationBuilder, "meal_logs", includeUpdatedAt: true);
            AddSoftDeleteColumns(migrationBuilder, "capture_logs", includeUpdatedAt: false);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DropSoftDeleteColumns(migrationBuilder, "capture_logs", includeUpdatedAt: false);
            DropSoftDeleteColumns(migrationBuilder, "meal_logs", includeUpdatedAt: true);
            DropSoftDeleteColumns(migrationBuilder, "run_logs", includeUpdatedAt: true);
            DropSoftDeleteColumns(migrationBuilder, "weight_logs", includeUpdatedAt: true);
        }

        private static void AddSoftDeleteColumns(MigrationBuilder migrationBuilder, string table, bool includeUpdatedAt)
        {
            migrationBuilder.AddColumn<string>(
                name: "status",
                table: table,
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "active");

            if (includeUpdatedAt)
            {
                migrationBuilder.AddColumn<DateTimeOffset>(
                    name: "updated_at_utc",
                    table: table,
                    type: "timestamp with time zone",
                    nullable: true);
            }

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at_utc",
                table: table,
                type: "timestamp with time zone",
                nullable: true);
        }

        private static void DropSoftDeleteColumns(MigrationBuilder migrationBuilder, string table, bool includeUpdatedAt)
        {
            migrationBuilder.DropColumn(
                name: "deleted_at_utc",
                table: table);

            if (includeUpdatedAt)
            {
                migrationBuilder.DropColumn(
                    name: "updated_at_utc",
                    table: table);
            }

            migrationBuilder.DropColumn(
                name: "status",
                table: table);
        }
    }
}
