using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradebookApp.Migrations
{
    /// <inheritdoc />
    public partial class AddAtlasHearth2AndBestiary2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ConsecutiveCleanPasses",
                table: "StudentErrorTraps",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "LifetimeErrors",
                table: "StudentErrorTraps",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RelapseCount",
                table: "StudentErrorTraps",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<double>(
                name: "ThreatScore",
                table: "StudentErrorTraps",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<bool>(
                name: "WasEverActive",
                table: "StudentErrorTraps",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<double>(
                name: "EmberLevel",
                table: "StudentEmbers",
                type: "REAL",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AddColumn<DateTime>(
                name: "LastEvaluatedAt",
                table: "StudentEmbers",
                type: "TEXT",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "LastFuelAt",
                table: "StudentEmbers",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "OptimalHoursTotal",
                table: "StudentEmbers",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<bool>(
                name: "ReachedOptimalSinceZero",
                table: "StudentEmbers",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<double>(
                name: "TotalHearthPoints",
                table: "StudentEmbers",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "WeeklyHearthPoints",
                table: "StudentEmbers",
                type: "REAL",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<DateTime>(
                name: "WeeklyHearthWeekStart",
                table: "StudentEmbers",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ConsecutiveCleanPasses",
                table: "StudentErrorTraps");

            migrationBuilder.DropColumn(
                name: "LifetimeErrors",
                table: "StudentErrorTraps");

            migrationBuilder.DropColumn(
                name: "RelapseCount",
                table: "StudentErrorTraps");

            migrationBuilder.DropColumn(
                name: "ThreatScore",
                table: "StudentErrorTraps");

            migrationBuilder.DropColumn(
                name: "WasEverActive",
                table: "StudentErrorTraps");

            migrationBuilder.DropColumn(
                name: "LastEvaluatedAt",
                table: "StudentEmbers");

            migrationBuilder.DropColumn(
                name: "LastFuelAt",
                table: "StudentEmbers");

            migrationBuilder.DropColumn(
                name: "OptimalHoursTotal",
                table: "StudentEmbers");

            migrationBuilder.DropColumn(
                name: "ReachedOptimalSinceZero",
                table: "StudentEmbers");

            migrationBuilder.DropColumn(
                name: "TotalHearthPoints",
                table: "StudentEmbers");

            migrationBuilder.DropColumn(
                name: "WeeklyHearthPoints",
                table: "StudentEmbers");

            migrationBuilder.DropColumn(
                name: "WeeklyHearthWeekStart",
                table: "StudentEmbers");

            migrationBuilder.AlterColumn<int>(
                name: "EmberLevel",
                table: "StudentEmbers",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(double),
                oldType: "REAL");
        }
    }
}
