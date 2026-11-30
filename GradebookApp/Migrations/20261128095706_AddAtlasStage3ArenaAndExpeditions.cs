using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradebookApp.Migrations
{
    /// <inheritdoc />
    public partial class AddAtlasStage3ArenaAndExpeditions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ArenaSessions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    UnitRegionId = table.Column<int>(type: "INTEGER", nullable: false),
                    ChapterZoneId = table.Column<int>(type: "INTEGER", nullable: true),
                    Mode = table.Column<int>(type: "INTEGER", nullable: false),
                    TimerEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    TimeLimitSeconds = table.Column<int>(type: "INTEGER", nullable: true),
                    DurationSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalTasks = table.Column<int>(type: "INTEGER", nullable: false),
                    CorrectTasks = table.Column<int>(type: "INTEGER", nullable: false),
                    ScorePercent = table.Column<double>(type: "REAL", nullable: false),
                    IndependenceScore = table.Column<double>(type: "REAL", nullable: false),
                    BreakdownJson = table.Column<string>(type: "TEXT", nullable: false),
                    IsFrozenPractice = table.Column<bool>(type: "INTEGER", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArenaSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArenaSessions_ChapterZones_ChapterZoneId",
                        column: x => x.ChapterZoneId,
                        principalTable: "ChapterZones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ArenaSessions_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArenaSessions_UnitRegions_UnitRegionId",
                        column: x => x.UnitRegionId,
                        principalTable: "UnitRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ClassExpeditions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SchoolClassId = table.Column<int>(type: "INTEGER", nullable: false),
                    UnitRegionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    TargetPercent = table.Column<int>(type: "INTEGER", nullable: false),
                    DeadlineAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    RewardBadgeLabel = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassExpeditions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassExpeditions_Classes_SchoolClassId",
                        column: x => x.SchoolClassId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassExpeditions_UnitRegions_UnitRegionId",
                        column: x => x.UnitRegionId,
                        principalTable: "UnitRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaSessions_ChapterZoneId",
                table: "ArenaSessions",
                column: "ChapterZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_ArenaSessions_StudentId_UnitRegionId_CompletedAt",
                table: "ArenaSessions",
                columns: new[] { "StudentId", "UnitRegionId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ArenaSessions_SyncId",
                table: "ArenaSessions",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArenaSessions_UnitRegionId",
                table: "ArenaSessions",
                column: "UnitRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassExpeditions_SchoolClassId_UnitRegionId",
                table: "ClassExpeditions",
                columns: new[] { "SchoolClassId", "UnitRegionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassExpeditions_SyncId",
                table: "ClassExpeditions",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassExpeditions_UnitRegionId",
                table: "ClassExpeditions",
                column: "UnitRegionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArenaSessions");

            migrationBuilder.DropTable(
                name: "ClassExpeditions");
        }
    }
}
