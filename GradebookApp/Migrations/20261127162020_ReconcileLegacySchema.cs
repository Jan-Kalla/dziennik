using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GradebookApp.Migrations
{
    /// <inheritdoc />
    public partial class ReconcileLegacySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Bezpieczne uzgodnienie historycznego rozjazdu między snapshotem EF Core a bazą SQLite
            // (tabele poniżej mogły zostać wcześniej utworzone przez GradebookDataService.ApplyMigrations).
            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS ""CurriculumNodes"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CurriculumNodes"" PRIMARY KEY AUTOINCREMENT,
                    ""Name"" TEXT NOT NULL,
                    ""Hours"" INTEGER NULL,
                    ""Level"" INTEGER NOT NULL,
                    ""ParentId"" INTEGER NULL,
                    ""OrderIndex"" INTEGER NOT NULL DEFAULT 0,
                    ""IsExpanded"" INTEGER NOT NULL DEFAULT 1,
                    ""TasksPdfPath"" TEXT NULL,
                    ""AnswersPdfPath"" TEXT NULL,
                    ""QuizzesPdfPath"" TEXT NULL
                );
            ");

            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS ""LessonTemplateItems"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_LessonTemplateItems"" PRIMARY KEY AUTOINCREMENT,
                    ""TimeSlot"" TEXT NOT NULL,
                    ""DayOfWeek"" INTEGER NOT NULL,
                    ""ClassName"" TEXT NOT NULL
                );
            ");

            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS ""NonWorkingDayRules"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_NonWorkingDayRules"" PRIMARY KEY AUTOINCREMENT,
                    ""RuleType"" INTEGER NOT NULL,
                    ""Name"" TEXT NOT NULL,
                    ""StartDate"" TEXT NULL,
                    ""EndDate"" TEXT NULL,
                    ""Month"" INTEGER NULL,
                    ""Day"" INTEGER NULL,
                    ""EndMonth"" INTEGER NULL,
                    ""EndDay"" INTEGER NULL,
                    ""DayOfWeek"" INTEGER NULL
                );
            ");

            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS ""TopicFiles"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_TopicFiles"" PRIMARY KEY AUTOINCREMENT,
                    ""CurriculumNodeId"" INTEGER NOT NULL,
                    ""FileType"" TEXT NOT NULL,
                    ""FileName"" TEXT NOT NULL,
                    ""FilePath"" TEXT NOT NULL,
                    CONSTRAINT ""FK_TopicFiles_CurriculumNodes_CurriculumNodeId"" FOREIGN KEY (""CurriculumNodeId"") REFERENCES ""CurriculumNodes"" (""Id"") ON DELETE CASCADE
                );
            ");

            migrationBuilder.Sql(@"
                CREATE INDEX IF NOT EXISTS ""IX_TopicFiles_CurriculumNodeId"" ON ""TopicFiles"" (""CurriculumNodeId"");
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No-op: chroni istniejące tabele utworzone przed uzgodnieniem snapshotu EF Core.
        }
    }
}
