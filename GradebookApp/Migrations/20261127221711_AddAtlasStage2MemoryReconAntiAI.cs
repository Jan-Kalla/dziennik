using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradebookApp.Migrations
{
    /// <inheritdoc />
    public partial class AddAtlasStage2MemoryReconAntiAI : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EnforceLinearOrder",
                table: "UnitRegions",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AppBlurCount",
                table: "StudentTaskAttempts",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "MicroCheckPassed",
                table: "StudentTaskAttempts",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PaceAnomalyFlag",
                table: "StudentTaskAttempts",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MicroCheckJson",
                table: "MissionTasks",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EnforceLinearOrder",
                table: "ChapterZones",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "PdfMarginPins",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PdfMaterialId = table.Column<int>(type: "INTEGER", nullable: false),
                    SchoolClassId = table.Column<int>(type: "INTEGER", nullable: true),
                    StudentAnonHash = table.Column<string>(type: "TEXT", nullable: false),
                    PageNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    XPercent = table.Column<double>(type: "REAL", nullable: false),
                    YPercent = table.Column<double>(type: "REAL", nullable: false),
                    ParagraphAnchor = table.Column<string>(type: "TEXT", nullable: true),
                    NoteCategory = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PdfMarginPins", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PdfMarginPins_Classes_SchoolClassId",
                        column: x => x.SchoolClassId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PdfMarginPins_PdfMaterials_PdfMaterialId",
                        column: x => x.PdfMaterialId,
                        principalTable: "PdfMaterials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RetakeRecons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    WrittenWorkId = table.Column<int>(type: "INTEGER", nullable: false),
                    WeakCompetenciesJson = table.Column<string>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    CompletedMissionsCount = table.Column<int>(type: "INTEGER", nullable: false),
                    RequiredMissionsCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RetakeRecons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RetakeRecons_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RetakeRecons_WrittenWorks_WrittenWorkId",
                        column: x => x.WrittenWorkId,
                        principalTable: "WrittenWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentEmbers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    EmberLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    LastHonestSessionAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ActiveDaysCount = table.Column<int>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentEmbers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentEmbers_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentErrorTraps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    ErrorTag = table.Column<string>(type: "TEXT", nullable: false),
                    DisplayLabel = table.Column<string>(type: "TEXT", nullable: false),
                    CompetencyId = table.Column<int>(type: "INTEGER", nullable: true),
                    OccurrencesCount = table.Column<int>(type: "INTEGER", nullable: false),
                    TamingStreak = table.Column<int>(type: "INTEGER", nullable: false),
                    IsTamed = table.Column<bool>(type: "INTEGER", nullable: false),
                    LastTriggeredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    LastTamedAttemptAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentErrorTraps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentErrorTraps_Competencies_CompetencyId",
                        column: x => x.CompetencyId,
                        principalTable: "Competencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_StudentErrorTraps_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentPathOverrides",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    UnitRegionId = table.Column<int>(type: "INTEGER", nullable: true),
                    ChapterZoneId = table.Column<int>(type: "INTEGER", nullable: true),
                    BypassLinearOrder = table.Column<bool>(type: "INTEGER", nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentPathOverrides", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentPathOverrides_ChapterZones_ChapterZoneId",
                        column: x => x.ChapterZoneId,
                        principalTable: "ChapterZones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_StudentPathOverrides_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentPathOverrides_UnitRegions_UnitRegionId",
                        column: x => x.UnitRegionId,
                        principalTable: "UnitRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "StudentTelemetryFlags",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    MissionId = table.Column<int>(type: "INTEGER", nullable: true),
                    WrittenWorkId = table.Column<int>(type: "INTEGER", nullable: true),
                    FlagType = table.Column<int>(type: "INTEGER", nullable: false),
                    Severity = table.Column<int>(type: "INTEGER", nullable: false),
                    DetailsJson = table.Column<string>(type: "TEXT", nullable: true),
                    IsReviewedByTeacher = table.Column<bool>(type: "INTEGER", nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentTelemetryFlags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentTelemetryFlags_Missions_MissionId",
                        column: x => x.MissionId,
                        principalTable: "Missions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_StudentTelemetryFlags_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentTelemetryFlags_WrittenWorks_WrittenWorkId",
                        column: x => x.WrittenWorkId,
                        principalTable: "WrittenWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PdfMarginPins_PdfMaterialId_PageNumber",
                table: "PdfMarginPins",
                columns: new[] { "PdfMaterialId", "PageNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_PdfMarginPins_PdfMaterialId_StudentAnonHash_PageNumber",
                table: "PdfMarginPins",
                columns: new[] { "PdfMaterialId", "StudentAnonHash", "PageNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_PdfMarginPins_SchoolClassId",
                table: "PdfMarginPins",
                column: "SchoolClassId");

            migrationBuilder.CreateIndex(
                name: "IX_PdfMarginPins_SyncId",
                table: "PdfMarginPins",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RetakeRecons_Status",
                table: "RetakeRecons",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_RetakeRecons_StudentId_WrittenWorkId",
                table: "RetakeRecons",
                columns: new[] { "StudentId", "WrittenWorkId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RetakeRecons_SyncId",
                table: "RetakeRecons",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RetakeRecons_WrittenWorkId",
                table: "RetakeRecons",
                column: "WrittenWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentEmbers_StudentId",
                table: "StudentEmbers",
                column: "StudentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentEmbers_SyncId",
                table: "StudentEmbers",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentErrorTraps_CompetencyId",
                table: "StudentErrorTraps",
                column: "CompetencyId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentErrorTraps_StudentId_ErrorTag",
                table: "StudentErrorTraps",
                columns: new[] { "StudentId", "ErrorTag" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentErrorTraps_SyncId",
                table: "StudentErrorTraps",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentPathOverrides_ChapterZoneId",
                table: "StudentPathOverrides",
                column: "ChapterZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentPathOverrides_StudentId_UnitRegionId_ChapterZoneId",
                table: "StudentPathOverrides",
                columns: new[] { "StudentId", "UnitRegionId", "ChapterZoneId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentPathOverrides_SyncId",
                table: "StudentPathOverrides",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentPathOverrides_UnitRegionId",
                table: "StudentPathOverrides",
                column: "UnitRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTelemetryFlags_MissionId",
                table: "StudentTelemetryFlags",
                column: "MissionId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTelemetryFlags_StudentId_IsReviewedByTeacher_DetectedAt",
                table: "StudentTelemetryFlags",
                columns: new[] { "StudentId", "IsReviewedByTeacher", "DetectedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentTelemetryFlags_SyncId",
                table: "StudentTelemetryFlags",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentTelemetryFlags_WrittenWorkId",
                table: "StudentTelemetryFlags",
                column: "WrittenWorkId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PdfMarginPins");

            migrationBuilder.DropTable(
                name: "RetakeRecons");

            migrationBuilder.DropTable(
                name: "StudentEmbers");

            migrationBuilder.DropTable(
                name: "StudentErrorTraps");

            migrationBuilder.DropTable(
                name: "StudentPathOverrides");

            migrationBuilder.DropTable(
                name: "StudentTelemetryFlags");

            migrationBuilder.DropColumn(
                name: "EnforceLinearOrder",
                table: "UnitRegions");

            migrationBuilder.DropColumn(
                name: "AppBlurCount",
                table: "StudentTaskAttempts");

            migrationBuilder.DropColumn(
                name: "MicroCheckPassed",
                table: "StudentTaskAttempts");

            migrationBuilder.DropColumn(
                name: "PaceAnomalyFlag",
                table: "StudentTaskAttempts");

            migrationBuilder.DropColumn(
                name: "MicroCheckJson",
                table: "MissionTasks");

            migrationBuilder.DropColumn(
                name: "EnforceLinearOrder",
                table: "ChapterZones");
        }
    }
}
