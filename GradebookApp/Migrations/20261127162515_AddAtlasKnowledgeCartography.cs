using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradebookApp.Migrations
{
    /// <inheritdoc />
    public partial class AddAtlasKnowledgeCartography : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClassRankingSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SchoolClassId = table.Column<int>(type: "INTEGER", nullable: false),
                    AllowedPrivacyMode = table.Column<int>(type: "INTEGER", nullable: false),
                    IsRankingEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassRankingSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ClassRankingSettings_Classes_SchoolClassId",
                        column: x => x.SchoolClassId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentRankingSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    PrivacyMode = table.Column<int>(type: "INTEGER", nullable: false),
                    DisplayAlias = table.Column<string>(type: "TEXT", nullable: true),
                    OptInConsentAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentRankingSettings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentRankingSettings_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UnitRegions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    IconKey = table.Column<string>(type: "TEXT", nullable: true),
                    ColorHex = table.Column<string>(type: "TEXT", nullable: true),
                    SchoolClassId = table.Column<int>(type: "INTEGER", nullable: true),
                    CurriculumNodeId = table.Column<int>(type: "INTEGER", nullable: true),
                    SummaryWrittenWorkId = table.Column<int>(type: "INTEGER", nullable: true),
                    FreezeAtDate = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsFrozen = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitRegions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UnitRegions_Classes_SchoolClassId",
                        column: x => x.SchoolClassId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UnitRegions_CurriculumNodes_CurriculumNodeId",
                        column: x => x.CurriculumNodeId,
                        principalTable: "CurriculumNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UnitRegions_WrittenWorks_SummaryWrittenWorkId",
                        column: x => x.SummaryWrittenWorkId,
                        principalTable: "WrittenWorks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "WeeklyProgressSnapshots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    SchoolClassId = table.Column<int>(type: "INTEGER", nullable: false),
                    WeekStartDate = table.Column<DateTime>(type: "TEXT", nullable: false),
                    MissionsCompletedCount = table.Column<int>(type: "INTEGER", nullable: false),
                    TasksSolvedCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CompetenciesMasteredCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AverageIndependenceScore = table.Column<double>(type: "REAL", nullable: false),
                    TotalPracticeSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    WeeklyPoints = table.Column<double>(type: "REAL", nullable: false),
                    BronzeMedalsCount = table.Column<int>(type: "INTEGER", nullable: false),
                    SilverMedalsCount = table.Column<int>(type: "INTEGER", nullable: false),
                    GoldMedalsCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeeklyProgressSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WeeklyProgressSnapshots_Classes_SchoolClassId",
                        column: x => x.SchoolClassId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WeeklyProgressSnapshots_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ChapterZones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UnitRegionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    CurriculumNodeId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChapterZones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChapterZones_CurriculumNodes_CurriculumNodeId",
                        column: x => x.CurriculumNodeId,
                        principalTable: "CurriculumNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ChapterZones_UnitRegions_UnitRegionId",
                        column: x => x.UnitRegionId,
                        principalTable: "UnitRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TopicOutposts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ChapterZoneId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    EstimatedMinutes = table.Column<int>(type: "INTEGER", nullable: true),
                    CurriculumNodeId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TopicOutposts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TopicOutposts_ChapterZones_ChapterZoneId",
                        column: x => x.ChapterZoneId,
                        principalTable: "ChapterZones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TopicOutposts_CurriculumNodes_CurriculumNodeId",
                        column: x => x.CurriculumNodeId,
                        principalTable: "CurriculumNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Competencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Code = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    TopicOutpostId = table.Column<int>(type: "INTEGER", nullable: false),
                    DifficultyLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    IsExamPriority = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Competencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Competencies_TopicOutposts_TopicOutpostId",
                        column: x => x.TopicOutpostId,
                        principalTable: "TopicOutposts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PdfMaterials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    LocalFilePath = table.Column<string>(type: "TEXT", nullable: true),
                    CloudStorageUrl = table.Column<string>(type: "TEXT", nullable: true),
                    PageCount = table.Column<int>(type: "INTEGER", nullable: true),
                    UnitRegionId = table.Column<int>(type: "INTEGER", nullable: true),
                    ChapterZoneId = table.Column<int>(type: "INTEGER", nullable: true),
                    TopicOutpostId = table.Column<int>(type: "INTEGER", nullable: true),
                    CompetencyId = table.Column<int>(type: "INTEGER", nullable: true),
                    SchoolClassId = table.Column<int>(type: "INTEGER", nullable: true),
                    TopicFileId = table.Column<int>(type: "INTEGER", nullable: true),
                    IsPublished = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PdfMaterials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PdfMaterials_ChapterZones_ChapterZoneId",
                        column: x => x.ChapterZoneId,
                        principalTable: "ChapterZones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PdfMaterials_Classes_SchoolClassId",
                        column: x => x.SchoolClassId,
                        principalTable: "Classes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PdfMaterials_Competencies_CompetencyId",
                        column: x => x.CompetencyId,
                        principalTable: "Competencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PdfMaterials_TopicFiles_TopicFileId",
                        column: x => x.TopicFileId,
                        principalTable: "TopicFiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PdfMaterials_TopicOutposts_TopicOutpostId",
                        column: x => x.TopicOutpostId,
                        principalTable: "TopicOutposts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PdfMaterials_UnitRegions_UnitRegionId",
                        column: x => x.UnitRegionId,
                        principalTable: "UnitRegions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "StudentCompetencyStates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    CompetencyId = table.Column<int>(type: "INTEGER", nullable: false),
                    Stage = table.Column<int>(type: "INTEGER", nullable: false),
                    HighestMedal = table.Column<int>(type: "INTEGER", nullable: false),
                    IndependenceScore = table.Column<double>(type: "REAL", nullable: false),
                    LastPracticedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NextReviewAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    IsFrozen = table.Column<bool>(type: "INTEGER", nullable: false),
                    FrozenAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentCompetencyStates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentCompetencyStates_Competencies_CompetencyId",
                        column: x => x.CompetencyId,
                        principalTable: "Competencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentCompetencyStates_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WorkTemplateTaskCompetencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WorkTemplateTaskId = table.Column<int>(type: "INTEGER", nullable: false),
                    CompetencyId = table.Column<int>(type: "INTEGER", nullable: false),
                    DifficultyLevel = table.Column<int>(type: "INTEGER", nullable: true),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTemplateTaskCompetencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTemplateTaskCompetencies_Competencies_CompetencyId",
                        column: x => x.CompetencyId,
                        principalTable: "Competencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WorkTemplateTaskCompetencies_WorkTemplateTasks_WorkTemplateTaskId",
                        column: x => x.WorkTemplateTaskId,
                        principalTable: "WorkTemplateTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WrittenWorkTaskCompetencies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    WrittenWorkTaskId = table.Column<int>(type: "INTEGER", nullable: false),
                    CompetencyId = table.Column<int>(type: "INTEGER", nullable: false),
                    DifficultyLevel = table.Column<int>(type: "INTEGER", nullable: true),
                    IsPrimary = table.Column<bool>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WrittenWorkTaskCompetencies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WrittenWorkTaskCompetencies_Competencies_CompetencyId",
                        column: x => x.CompetencyId,
                        principalTable: "Competencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WrittenWorkTaskCompetencies_WrittenWorkTasks_WrittenWorkTaskId",
                        column: x => x.WrittenWorkTaskId,
                        principalTable: "WrittenWorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Missions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    MissionType = table.Column<int>(type: "INTEGER", nullable: false),
                    DifficultyLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    TopicOutpostId = table.Column<int>(type: "INTEGER", nullable: false),
                    CompetencyId = table.Column<int>(type: "INTEGER", nullable: false),
                    PdfMaterialId = table.Column<int>(type: "INTEGER", nullable: true),
                    PageFrom = table.Column<int>(type: "INTEGER", nullable: true),
                    PageTo = table.Column<int>(type: "INTEGER", nullable: true),
                    IsOnExam = table.Column<bool>(type: "INTEGER", nullable: false),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    IsPublished = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Missions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Missions_Competencies_CompetencyId",
                        column: x => x.CompetencyId,
                        principalTable: "Competencies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Missions_PdfMaterials_PdfMaterialId",
                        column: x => x.PdfMaterialId,
                        principalTable: "PdfMaterials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Missions_TopicOutposts_TopicOutpostId",
                        column: x => x.TopicOutpostId,
                        principalTable: "TopicOutposts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MissionTasks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MissionId = table.Column<int>(type: "INTEGER", nullable: false),
                    OrderIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    TaskFormat = table.Column<int>(type: "INTEGER", nullable: false),
                    Prompt = table.Column<string>(type: "TEXT", nullable: false),
                    PdfTaskReference = table.Column<string>(type: "TEXT", nullable: true),
                    ExpectedAnswer = table.Column<string>(type: "TEXT", nullable: true),
                    NumericTolerance = table.Column<double>(type: "REAL", nullable: true),
                    PayloadJson = table.Column<string>(type: "TEXT", nullable: true),
                    HintLevel1_Direction = table.Column<string>(type: "TEXT", nullable: true),
                    HintLevel2_FormulaOrStep = table.Column<string>(type: "TEXT", nullable: true),
                    HintLevel3_WorkedExample = table.Column<string>(type: "TEXT", nullable: true),
                    MaxPoints = table.Column<double>(type: "REAL", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MissionTasks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MissionTasks_Missions_MissionId",
                        column: x => x.MissionId,
                        principalTable: "Missions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StudentTaskAttempts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SyncId = table.Column<Guid>(type: "TEXT", nullable: false),
                    StudentId = table.Column<int>(type: "INTEGER", nullable: false),
                    MissionId = table.Column<int>(type: "INTEGER", nullable: false),
                    MissionTaskId = table.Column<int>(type: "INTEGER", nullable: false),
                    AttemptNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    SubmittedAnswerJson = table.Column<string>(type: "TEXT", nullable: true),
                    IsCorrect = table.Column<bool>(type: "INTEGER", nullable: false),
                    Score = table.Column<double>(type: "REAL", nullable: false),
                    LanternLevelUsed = table.Column<int>(type: "INTEGER", nullable: false),
                    TriggeredErrorTag = table.Column<string>(type: "TEXT", nullable: true),
                    DurationSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    AttemptedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentTaskAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StudentTaskAttempts_MissionTasks_MissionTaskId",
                        column: x => x.MissionTaskId,
                        principalTable: "MissionTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentTaskAttempts_Missions_MissionId",
                        column: x => x.MissionId,
                        principalTable: "Missions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentTaskAttempts_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ChapterZones_CurriculumNodeId",
                table: "ChapterZones",
                column: "CurriculumNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_ChapterZones_SyncId",
                table: "ChapterZones",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChapterZones_UnitRegionId_OrderIndex",
                table: "ChapterZones",
                columns: new[] { "UnitRegionId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassRankingSettings_SchoolClassId",
                table: "ClassRankingSettings",
                column: "SchoolClassId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassRankingSettings_SyncId",
                table: "ClassRankingSettings",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Competencies_Code",
                table: "Competencies",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Competencies_SyncId",
                table: "Competencies",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Competencies_TopicOutpostId_DifficultyLevel",
                table: "Competencies",
                columns: new[] { "TopicOutpostId", "DifficultyLevel" });

            migrationBuilder.CreateIndex(
                name: "IX_Missions_CompetencyId_DifficultyLevel",
                table: "Missions",
                columns: new[] { "CompetencyId", "DifficultyLevel" });

            migrationBuilder.CreateIndex(
                name: "IX_Missions_PdfMaterialId",
                table: "Missions",
                column: "PdfMaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_Missions_SyncId",
                table: "Missions",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Missions_TopicOutpostId_OrderIndex",
                table: "Missions",
                columns: new[] { "TopicOutpostId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_MissionTasks_MissionId_OrderIndex",
                table: "MissionTasks",
                columns: new[] { "MissionId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_MissionTasks_SyncId",
                table: "MissionTasks",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PdfMaterials_ChapterZoneId",
                table: "PdfMaterials",
                column: "ChapterZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_PdfMaterials_CompetencyId",
                table: "PdfMaterials",
                column: "CompetencyId");

            migrationBuilder.CreateIndex(
                name: "IX_PdfMaterials_SchoolClassId_UnitRegionId",
                table: "PdfMaterials",
                columns: new[] { "SchoolClassId", "UnitRegionId" });

            migrationBuilder.CreateIndex(
                name: "IX_PdfMaterials_SyncId",
                table: "PdfMaterials",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PdfMaterials_TopicFileId",
                table: "PdfMaterials",
                column: "TopicFileId");

            migrationBuilder.CreateIndex(
                name: "IX_PdfMaterials_TopicOutpostId",
                table: "PdfMaterials",
                column: "TopicOutpostId");

            migrationBuilder.CreateIndex(
                name: "IX_PdfMaterials_UnitRegionId",
                table: "PdfMaterials",
                column: "UnitRegionId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentCompetencyStates_CompetencyId",
                table: "StudentCompetencyStates",
                column: "CompetencyId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentCompetencyStates_StudentId_CompetencyId",
                table: "StudentCompetencyStates",
                columns: new[] { "StudentId", "CompetencyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentCompetencyStates_StudentId_NextReviewAt",
                table: "StudentCompetencyStates",
                columns: new[] { "StudentId", "NextReviewAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentCompetencyStates_SyncId",
                table: "StudentCompetencyStates",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentRankingSettings_StudentId",
                table: "StudentRankingSettings",
                column: "StudentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentRankingSettings_SyncId",
                table: "StudentRankingSettings",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentTaskAttempts_MissionId",
                table: "StudentTaskAttempts",
                column: "MissionId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTaskAttempts_MissionTaskId",
                table: "StudentTaskAttempts",
                column: "MissionTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentTaskAttempts_StudentId_MissionId_AttemptedAt",
                table: "StudentTaskAttempts",
                columns: new[] { "StudentId", "MissionId", "AttemptedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentTaskAttempts_SyncId",
                table: "StudentTaskAttempts",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentTaskAttempts_TriggeredErrorTag",
                table: "StudentTaskAttempts",
                column: "TriggeredErrorTag");

            migrationBuilder.CreateIndex(
                name: "IX_TopicOutposts_ChapterZoneId_OrderIndex",
                table: "TopicOutposts",
                columns: new[] { "ChapterZoneId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_TopicOutposts_CurriculumNodeId",
                table: "TopicOutposts",
                column: "CurriculumNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_TopicOutposts_SyncId",
                table: "TopicOutposts",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UnitRegions_CurriculumNodeId",
                table: "UnitRegions",
                column: "CurriculumNodeId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitRegions_SchoolClassId_OrderIndex",
                table: "UnitRegions",
                columns: new[] { "SchoolClassId", "OrderIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_UnitRegions_SummaryWrittenWorkId",
                table: "UnitRegions",
                column: "SummaryWrittenWorkId");

            migrationBuilder.CreateIndex(
                name: "IX_UnitRegions_SyncId",
                table: "UnitRegions",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyProgressSnapshots_SchoolClassId_WeekStartDate",
                table: "WeeklyProgressSnapshots",
                columns: new[] { "SchoolClassId", "WeekStartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyProgressSnapshots_StudentId_WeekStartDate",
                table: "WeeklyProgressSnapshots",
                columns: new[] { "StudentId", "WeekStartDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WeeklyProgressSnapshots_SyncId",
                table: "WeeklyProgressSnapshots",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTemplateTaskCompetencies_CompetencyId",
                table: "WorkTemplateTaskCompetencies",
                column: "CompetencyId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTemplateTaskCompetencies_SyncId",
                table: "WorkTemplateTaskCompetencies",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTemplateTaskCompetencies_WorkTemplateTaskId_CompetencyId",
                table: "WorkTemplateTaskCompetencies",
                columns: new[] { "WorkTemplateTaskId", "CompetencyId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WrittenWorkTaskCompetencies_CompetencyId",
                table: "WrittenWorkTaskCompetencies",
                column: "CompetencyId");

            migrationBuilder.CreateIndex(
                name: "IX_WrittenWorkTaskCompetencies_SyncId",
                table: "WrittenWorkTaskCompetencies",
                column: "SyncId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WrittenWorkTaskCompetencies_WrittenWorkTaskId_CompetencyId",
                table: "WrittenWorkTaskCompetencies",
                columns: new[] { "WrittenWorkTaskId", "CompetencyId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassRankingSettings");

            migrationBuilder.DropTable(
                name: "StudentCompetencyStates");

            migrationBuilder.DropTable(
                name: "StudentRankingSettings");

            migrationBuilder.DropTable(
                name: "StudentTaskAttempts");

            migrationBuilder.DropTable(
                name: "WeeklyProgressSnapshots");

            migrationBuilder.DropTable(
                name: "WorkTemplateTaskCompetencies");

            migrationBuilder.DropTable(
                name: "WrittenWorkTaskCompetencies");

            migrationBuilder.DropTable(
                name: "MissionTasks");

            migrationBuilder.DropTable(
                name: "Missions");

            migrationBuilder.DropTable(
                name: "PdfMaterials");

            migrationBuilder.DropTable(
                name: "Competencies");

            migrationBuilder.DropTable(
                name: "TopicOutposts");

            migrationBuilder.DropTable(
                name: "ChapterZones");

            migrationBuilder.DropTable(
                name: "UnitRegions");
        }
    }
}
