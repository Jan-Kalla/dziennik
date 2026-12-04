using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using GradebookApp.ViewModels;

namespace GradebookApp.Services
{
    public class GradebookDataService : IDisposable
    {
        private readonly AppDbContext _dbContext;

        public GradebookDataService()
        {
            _dbContext = new AppDbContext();
        }
        
        public WorkStatisticsResult CalculateStatistics(int? classId, List<int>? workIds, bool includeFailedRetakes = false, bool includeStillFailedRetakes = false)
        {
            var result = new WorkStatisticsResult();
            
            var recordsQuery = _dbContext.StudentWorkRecords.Include(r => r.Student).Where(r => r.IsRetakeActive);
            if (classId.HasValue) recordsQuery = recordsQuery.Where(r => r.Student.SchoolClassId == classId.Value);
            if (workIds != null && workIds.Any()) recordsQuery = recordsQuery.Where(r => workIds.Contains(r.WrittenWorkId));
            
            var records = recordsQuery.ToList();
            if (!records.Any()) return result;

            var fetchedWorkIds = records.Select(r => r.WrittenWorkId).Distinct().ToList();
            var works = _dbContext.WrittenWorks.Include(w => w.Tasks).Where(w => fetchedWorkIds.Contains(w.Id)).ToDictionary(w => w.Id);

            var studentIds = records.Select(r => r.StudentId).Distinct().ToList();
            var scoresQuery = _dbContext.StudentTaskScores.Include(s => s.WrittenWorkTask).AsQueryable();
            if (classId.HasValue) scoresQuery = scoresQuery.Where(s => s.Student.SchoolClassId == classId.Value);
            else scoresQuery = scoresQuery.Where(s => studentIds.Contains(s.StudentId));
            if (workIds != null && workIds.Any()) scoresQuery = scoresQuery.Where(s => workIds.Contains(s.WrittenWorkTask.WrittenWorkId));
            
            var scores = scoresQuery.ToList();

            double totalPercentagePointsGain = 0, gainFrom1 = 0, gainFrom2 = 0;
            int studentsWithValidRetakeScores = 0, studentsGainFrom1 = 0, studentsGainFrom2 = 0;
            int actualGradedRetakesCount = 0; 

            foreach (var record in records)
            {
                if (!works.TryGetValue(record.WrittenWorkId, out var work) || work.MaxFinalPoints <= 0) continue;

                var studentScores = scores.Where(s => s.StudentId == record.StudentId && s.WrittenWorkTask.WrittenWorkId == work.Id).ToList();
                
                bool hasRetakeScores = studentScores.Any(s => s.RetakePointsLevel1.HasValue || s.RetakePointsLevel2.HasValue || s.RetakePointsLevel3.HasValue);
                if (!hasRetakeScores) continue;

                actualGradedRetakesCount++;

                var baseTasks = work.Tasks.AsEnumerable();
                var retakeTasks = work.Tasks.AsEnumerable();

                if (work.HasGroups)
                {
                    if (!string.IsNullOrEmpty(record.Group)) baseTasks = work.Tasks.Where(t => t.GroupName == record.Group);
                    
                    if (!string.IsNullOrEmpty(record.RetakeGroup)) retakeTasks = work.Tasks.Where(t => t.GroupName == record.RetakeGroup);
                    else if (!string.IsNullOrEmpty(record.Group)) retakeTasks = work.Tasks.Where(t => t.GroupName == record.Group);
                }

                double baseScore = GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, baseTasks, studentScores, false);
                double retakeScore = GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, retakeTasks, studentScores, true);

                double basePercentage = (baseScore / work.MaxFinalPoints) * 100.0;
                double retakePercentage = (retakeScore / work.MaxFinalPoints) * 100.0;
                
                double pointGain = retakeScore > baseScore ? retakeScore - baseScore : 0;
                double pctGain = (pointGain / work.MaxFinalPoints) * 100.0;

                bool isBase1 = basePercentage < 40.0; 
                bool isSuccess = retakeScore > baseScore; 
                bool isStillFailed = retakePercentage < 40.0;

                if (isBase1)
                {
                    // PRZYWRÓCONA LOGIKA kategoryzująca poprawnie podział z jedynek
                    if (isSuccess && !isStillFailed) result.SuccessfulRetakesFrom1To2Plus++;
                    else if (isSuccess && isStillFailed) result.SuccessfulRetakesFrom1To1++;
                    else result.FailedRetakesFrom1++;

                    bool includeInAverage = false;
                    if (isSuccess && !isStillFailed) includeInAverage = true; 
                    if (isSuccess && isStillFailed && includeStillFailedRetakes) includeInAverage = true; 
                    if (!isSuccess && includeFailedRetakes) includeInAverage = true; 

                    if (includeInAverage)
                    {
                        gainFrom1 += pctGain; studentsGainFrom1++; 
                        totalPercentagePointsGain += pctGain; studentsWithValidRetakeScores++;
                    }
                }
                else
                {
                    if (isSuccess) result.SuccessfulRetakesFrom2Plus++; 
                    else result.FailedRetakesFrom2Plus++;
                    
                    if (isSuccess || (!isSuccess && includeFailedRetakes))
                    {
                        gainFrom2 += pctGain; studentsGainFrom2++; 
                        totalPercentagePointsGain += pctGain; studentsWithValidRetakeScores++;
                    }
                }
            }

            result.TotalRetakes = actualGradedRetakesCount; 
            if (studentsWithValidRetakeScores > 0) result.AveragePercentagePointGain = totalPercentagePointsGain / studentsWithValidRetakeScores;
            if (studentsGainFrom1 > 0) result.AveragePercentagePointGainFrom1 = gainFrom1 / studentsGainFrom1;
            if (studentsGainFrom2 > 0) result.AveragePercentagePointGainFrom2Plus = gainFrom2 / studentsGainFrom2;

            return result;
        }
        // Zaktualizowana metoda ApplyMigrations (tworzy tabelę w locie i uzupełnia brakujące kolumny)
        public void ApplyMigrations() 
        {
            try 
            { 
                _dbContext.Database.Migrate(); 
            } 
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ApplyMigrations] Database.Migrate warning: {ex.Message}");
            }

            // 1. Aktualizacja tabeli StudentWorkRecords (pola próśb o poprawę, terminów i chęci poprawy)
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"RequestedSlotDate\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"RequestedSlotTime\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"RequestedStudentNote\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"WantsToRetake\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"IsAbsent\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"Group\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"CustomDateWritten\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"CustomDateEntered\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"IsRetakeActive\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"RetakeGroup\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"RetakeDeadline\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"RetakeDateWritten\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentWorkRecords\" ADD COLUMN \"RetakeDateEntered\" TEXT NULL;"); } catch { }

            // 2. Aktualizacja tabeli WrittenWorks oraz WrittenWorkTasks (prace indywidualne i grupy)
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"WrittenWorks\" ADD COLUMN \"IsIndividual\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"WrittenWorks\" ADD COLUMN \"IndividualStudentId\" INTEGER NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"WrittenWorks\" ADD COLUMN \"HasGroups\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"WrittenWorks\" ADD COLUMN \"DateWritten\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"WrittenWorks\" ADD COLUMN \"DateEntered\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"WrittenWorkTasks\" ADD COLUMN \"GroupName\" TEXT NULL;"); } catch { }

            // 3. Tabele zaplanowanych popraw
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""PlannedRetakes"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PlannedRetakes"" PRIMARY KEY AUTOINCREMENT,
                    ""WrittenWorkId"" INTEGER NOT NULL,
                    ""Date"" TEXT NOT NULL,
                    ""Time"" TEXT NOT NULL,
                    CONSTRAINT ""FK_PlannedRetakes_WrittenWorks_WrittenWorkId"" FOREIGN KEY (""WrittenWorkId"") REFERENCES ""WrittenWorks"" (""Id"") ON DELETE CASCADE
                );
            ");
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""PlannedRetakeStudents"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PlannedRetakeStudents"" PRIMARY KEY AUTOINCREMENT,
                    ""PlannedRetakeId"" INTEGER NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    CONSTRAINT ""FK_PlannedRetakeStudents_PlannedRetakes_PlannedRetakeId"" FOREIGN KEY (""PlannedRetakeId"") REFERENCES ""PlannedRetakes"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_PlannedRetakeStudents_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE
                );
            ");

            // 4. Tabele szablonów prac pisemnych
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""WorkTemplates"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WorkTemplates"" PRIMARY KEY AUTOINCREMENT,
                    ""Title"" TEXT NOT NULL,
                    ""WorkType"" TEXT NOT NULL,
                    ""MaxFinalPoints"" REAL NOT NULL,
                    ""HasGroups"" INTEGER NOT NULL DEFAULT 0
                );
            ");
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""WorkTemplateTasks"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WorkTemplateTasks"" PRIMARY KEY AUTOINCREMENT,
                    ""TaskNumber"" INTEGER NOT NULL,
                    ""MaxPointsLevel1"" REAL NULL,
                    ""MaxPointsLevel2"" REAL NULL,
                    ""MaxPointsLevel3"" REAL NULL,
                    ""GroupName"" TEXT NULL,
                    ""WorkTemplateId"" INTEGER NOT NULL,
                    CONSTRAINT ""FK_WorkTemplateTasks_WorkTemplates_WorkTemplateId"" FOREIGN KEY (""WorkTemplateId"") REFERENCES ""WorkTemplates"" (""Id"") ON DELETE CASCADE
                );
            ");

            // 5. Rozkład materiału
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""CurriculumNodes"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_CurriculumNodes"" PRIMARY KEY AUTOINCREMENT,
                    ""Name"" TEXT NOT NULL,
                    ""Hours"" INTEGER NULL,
                    ""Level"" INTEGER NOT NULL,
                    ""ParentId"" INTEGER NULL,
                    ""OrderIndex"" INTEGER NOT NULL DEFAULT 0
                );
            ");
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"CurriculumNodes\" ADD COLUMN \"TasksPdfPath\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"CurriculumNodes\" ADD COLUMN \"AnswersPdfPath\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"CurriculumNodes\" ADD COLUMN \"QuizzesPdfPath\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"CurriculumNodes\" ADD COLUMN \"OrderIndex\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"CurriculumNodes\" ADD COLUMN \"IsExpanded\" INTEGER NOT NULL DEFAULT 1;"); } catch { }

            // 6. Szablony planu lekcji
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""LessonTemplateItems"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_LessonTemplateItems"" PRIMARY KEY AUTOINCREMENT,
                    ""TimeSlot"" TEXT NOT NULL,
                    ""DayOfWeek"" INTEGER NOT NULL,
                    ""ClassName"" TEXT NOT NULL
                );
            ");

            // 7. Zrealizowane materiały planu lekcji
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""LessonScheduleItems"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_LessonScheduleItems"" PRIMARY KEY AUTOINCREMENT,
                    ""TimeSlot"" TEXT NOT NULL,
                    ""Date"" TEXT NOT NULL DEFAULT '0001-01-01 00:00:00',
                    ""Material"" TEXT NOT NULL DEFAULT '',
                    ""Notes"" TEXT NULL
                );
            ");
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"LessonScheduleItems\" ADD COLUMN \"Date\" TEXT NOT NULL DEFAULT '0001-01-01 00:00:00';"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"LessonScheduleItems\" DROP COLUMN \"ClassName\";"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"LessonScheduleItems\" DROP COLUMN \"DayOfWeek\";"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"LessonScheduleItems\" ADD COLUMN \"Notes\" TEXT NULL;"); } catch { }

            // 8. Tabela plików PDF
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""TopicFiles"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_TopicFiles"" PRIMARY KEY AUTOINCREMENT,
                    ""CurriculumNodeId"" INTEGER NOT NULL,
                    ""FileType"" TEXT NOT NULL,
                    ""FileName"" TEXT NOT NULL,
                    ""FilePath"" TEXT NOT NULL,
                    CONSTRAINT ""FK_TopicFiles_CurriculumNodes_CurriculumNodeId"" FOREIGN KEY (""CurriculumNodeId"") REFERENCES ""CurriculumNodes"" (""Id"") ON DELETE CASCADE
                );
            ");

            // 9. Dni wolne i reguły kalendarza szkolnego
            _dbContext.Database.ExecuteSqlRaw(@"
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
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"NonWorkingDayRules\" ADD COLUMN \"EndMonth\" INTEGER NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"NonWorkingDayRules\" ADD COLUMN \"EndDay\" INTEGER NULL;"); } catch { }

            // Usunięcie Wniebowzięcia NMP (15 sierpnia) z istniejących baz
            try
            {
                var oldNmp = _dbContext.NonWorkingDayRules.FirstOrDefault(r => r.RuleType == NonWorkingDayType.RecurringYearly && r.Month == 8 && r.Day == 15);
                if (oldNmp != null)
                {
                    _dbContext.NonWorkingDayRules.Remove(oldNmp);
                    _dbContext.SaveChanges();
                    SchoolCalendarService.InvalidateCache();
                }
            }
            catch { }

            // AUTOMATYCZNA MIGRACJA: Przeniesienie Twoich starych plików PDF do nowego, lepszego systemu!
            try
            {
                var nodesToMigrate = _dbContext.CurriculumNodes.Where(n => n.TasksPdfPath != null || n.AnswersPdfPath != null || n.QuizzesPdfPath != null).ToList();
                foreach (var n in nodesToMigrate)
                {
                    if (!string.IsNullOrEmpty(n.TasksPdfPath)) {
                        _dbContext.TopicFiles.Add(new TopicFile { CurriculumNodeId = n.Id, FileType = "Task", FileName = "Zadania.pdf", FilePath = n.TasksPdfPath });
                        n.TasksPdfPath = null;
                    }
                    if (!string.IsNullOrEmpty(n.AnswersPdfPath)) {
                        _dbContext.TopicFiles.Add(new TopicFile { CurriculumNodeId = n.Id, FileType = "Answer", FileName = "Odpowiedzi.pdf", FilePath = n.AnswersPdfPath });
                        n.AnswersPdfPath = null;
                    }
                    if (!string.IsNullOrEmpty(n.QuizzesPdfPath)) {
                        _dbContext.TopicFiles.Add(new TopicFile { CurriculumNodeId = n.Id, FileType = "Quiz", FileName = "Kartkówka.pdf", FilePath = n.QuizzesPdfPath });
                        n.QuizzesPdfPath = null;
                    }
                }
                if (nodesToMigrate.Any()) _dbContext.SaveChanges();
            }
            catch { }

            // 10. Tabele modułu "Kartografia Wiedzy / Atlas" (Etap 1 - idempotentne zabezpieczenie startowe)
            EnsureAtlasTablesCreated();
        }

        private void EnsureAtlasTablesCreated()
        {
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""UnitRegions"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_UnitRegions"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""Name"" TEXT NOT NULL,
                    ""Description"" TEXT NULL,
                    ""OrderIndex"" INTEGER NOT NULL DEFAULT 0,
                    ""IconKey"" TEXT NULL,
                    ""ColorHex"" TEXT NULL,
                    ""SchoolClassId"" INTEGER NULL,
                    ""CurriculumNodeId"" INTEGER NULL,
                    ""SummaryWrittenWorkId"" INTEGER NULL,
                    ""FreezeAtDate"" TEXT NULL,
                    ""IsFrozen"" INTEGER NOT NULL DEFAULT 0,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_UnitRegions_Classes_SchoolClassId"" FOREIGN KEY (""SchoolClassId"") REFERENCES ""Classes"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_UnitRegions_CurriculumNodes_CurriculumNodeId"" FOREIGN KEY (""CurriculumNodeId"") REFERENCES ""CurriculumNodes"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_UnitRegions_WrittenWorks_SummaryWrittenWorkId"" FOREIGN KEY (""SummaryWrittenWorkId"") REFERENCES ""WrittenWorks"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_UnitRegions_SyncId"" ON ""UnitRegions"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_UnitRegions_SchoolClassId_OrderIndex"" ON ""UnitRegions"" (""SchoolClassId"", ""OrderIndex"");

                CREATE TABLE IF NOT EXISTS ""ChapterZones"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ChapterZones"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""UnitRegionId"" INTEGER NOT NULL,
                    ""Name"" TEXT NOT NULL,
                    ""Description"" TEXT NULL,
                    ""OrderIndex"" INTEGER NOT NULL DEFAULT 0,
                    ""CurriculumNodeId"" INTEGER NULL,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_ChapterZones_UnitRegions_UnitRegionId"" FOREIGN KEY (""UnitRegionId"") REFERENCES ""UnitRegions"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_ChapterZones_CurriculumNodes_CurriculumNodeId"" FOREIGN KEY (""CurriculumNodeId"") REFERENCES ""CurriculumNodes"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ChapterZones_SyncId"" ON ""ChapterZones"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_ChapterZones_UnitRegionId_OrderIndex"" ON ""ChapterZones"" (""UnitRegionId"", ""OrderIndex"");

                CREATE TABLE IF NOT EXISTS ""TopicOutposts"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_TopicOutposts"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""ChapterZoneId"" INTEGER NOT NULL,
                    ""Name"" TEXT NOT NULL,
                    ""Description"" TEXT NULL,
                    ""OrderIndex"" INTEGER NOT NULL DEFAULT 0,
                    ""EstimatedMinutes"" INTEGER NULL,
                    ""CurriculumNodeId"" INTEGER NULL,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_TopicOutposts_ChapterZones_ChapterZoneId"" FOREIGN KEY (""ChapterZoneId"") REFERENCES ""ChapterZones"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_TopicOutposts_CurriculumNodes_CurriculumNodeId"" FOREIGN KEY (""CurriculumNodeId"") REFERENCES ""CurriculumNodes"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_TopicOutposts_SyncId"" ON ""TopicOutposts"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_TopicOutposts_ChapterZoneId_OrderIndex"" ON ""TopicOutposts"" (""ChapterZoneId"", ""OrderIndex"");

                CREATE TABLE IF NOT EXISTS ""Competencies"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Competencies"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""Code"" TEXT NOT NULL,
                    ""Name"" TEXT NOT NULL,
                    ""Description"" TEXT NULL,
                    ""TopicOutpostId"" INTEGER NOT NULL,
                    ""DifficultyLevel"" INTEGER NOT NULL DEFAULT 1,
                    ""IsExamPriority"" INTEGER NOT NULL DEFAULT 0,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_Competencies_TopicOutposts_TopicOutpostId"" FOREIGN KEY (""TopicOutpostId"") REFERENCES ""TopicOutposts"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Competencies_SyncId"" ON ""Competencies"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Competencies_Code"" ON ""Competencies"" (""Code"");
                CREATE INDEX IF NOT EXISTS ""IX_Competencies_TopicOutpostId_DifficultyLevel"" ON ""Competencies"" (""TopicOutpostId"", ""DifficultyLevel"");

                CREATE TABLE IF NOT EXISTS ""WrittenWorkTaskCompetencies"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WrittenWorkTaskCompetencies"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""WrittenWorkTaskId"" INTEGER NOT NULL,
                    ""CompetencyId"" INTEGER NOT NULL,
                    ""DifficultyLevel"" INTEGER NULL,
                    ""IsPrimary"" INTEGER NOT NULL DEFAULT 0,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_WrittenWorkTaskCompetencies_WrittenWorkTasks_WrittenWorkTaskId"" FOREIGN KEY (""WrittenWorkTaskId"") REFERENCES ""WrittenWorkTasks"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_WrittenWorkTaskCompetencies_Competencies_CompetencyId"" FOREIGN KEY (""CompetencyId"") REFERENCES ""Competencies"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WrittenWorkTaskCompetencies_SyncId"" ON ""WrittenWorkTaskCompetencies"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WrittenWorkTaskCompetencies_WrittenWorkTaskId_CompetencyId"" ON ""WrittenWorkTaskCompetencies"" (""WrittenWorkTaskId"", ""CompetencyId"");

                CREATE TABLE IF NOT EXISTS ""WorkTemplateTaskCompetencies"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WorkTemplateTaskCompetencies"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""WorkTemplateTaskId"" INTEGER NOT NULL,
                    ""CompetencyId"" INTEGER NOT NULL,
                    ""DifficultyLevel"" INTEGER NULL,
                    ""IsPrimary"" INTEGER NOT NULL DEFAULT 0,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_WorkTemplateTaskCompetencies_WorkTemplateTasks_WorkTemplateTaskId"" FOREIGN KEY (""WorkTemplateTaskId"") REFERENCES ""WorkTemplateTasks"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_WorkTemplateTaskCompetencies_Competencies_CompetencyId"" FOREIGN KEY (""CompetencyId"") REFERENCES ""Competencies"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WorkTemplateTaskCompetencies_SyncId"" ON ""WorkTemplateTaskCompetencies"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WorkTemplateTaskCompetencies_WorkTemplateTaskId_CompetencyId"" ON ""WorkTemplateTaskCompetencies"" (""WorkTemplateTaskId"", ""CompetencyId"");

                CREATE TABLE IF NOT EXISTS ""PdfMaterials"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PdfMaterials"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""Title"" TEXT NOT NULL,
                    ""FileName"" TEXT NOT NULL,
                    ""LocalFilePath"" TEXT NULL,
                    ""CloudStorageUrl"" TEXT NULL,
                    ""PageCount"" INTEGER NULL,
                    ""UnitRegionId"" INTEGER NULL,
                    ""ChapterZoneId"" INTEGER NULL,
                    ""TopicOutpostId"" INTEGER NULL,
                    ""CompetencyId"" INTEGER NULL,
                    ""SchoolClassId"" INTEGER NULL,
                    ""TopicFileId"" INTEGER NULL,
                    ""IsPublished"" INTEGER NOT NULL DEFAULT 1,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_PdfMaterials_UnitRegions_UnitRegionId"" FOREIGN KEY (""UnitRegionId"") REFERENCES ""UnitRegions"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_PdfMaterials_ChapterZones_ChapterZoneId"" FOREIGN KEY (""ChapterZoneId"") REFERENCES ""ChapterZones"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_PdfMaterials_TopicOutposts_TopicOutpostId"" FOREIGN KEY (""TopicOutpostId"") REFERENCES ""TopicOutposts"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_PdfMaterials_Competencies_CompetencyId"" FOREIGN KEY (""CompetencyId"") REFERENCES ""Competencies"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_PdfMaterials_Classes_SchoolClassId"" FOREIGN KEY (""SchoolClassId"") REFERENCES ""Classes"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_PdfMaterials_TopicFiles_TopicFileId"" FOREIGN KEY (""TopicFileId"") REFERENCES ""TopicFiles"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PdfMaterials_SyncId"" ON ""PdfMaterials"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_PdfMaterials_SchoolClassId_UnitRegionId"" ON ""PdfMaterials"" (""SchoolClassId"", ""UnitRegionId"");

                CREATE TABLE IF NOT EXISTS ""Missions"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_Missions"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""Title"" TEXT NOT NULL,
                    ""Description"" TEXT NULL,
                    ""MissionType"" INTEGER NOT NULL,
                    ""DifficultyLevel"" INTEGER NOT NULL,
                    ""TopicOutpostId"" INTEGER NOT NULL,
                    ""CompetencyId"" INTEGER NOT NULL,
                    ""PdfMaterialId"" INTEGER NULL,
                    ""PageFrom"" INTEGER NULL,
                    ""PageTo"" INTEGER NULL,
                    ""IsOnExam"" INTEGER NOT NULL DEFAULT 0,
                    ""OrderIndex"" INTEGER NOT NULL DEFAULT 0,
                    ""IsPublished"" INTEGER NOT NULL DEFAULT 0,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_Missions_TopicOutposts_TopicOutpostId"" FOREIGN KEY (""TopicOutpostId"") REFERENCES ""TopicOutposts"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_Missions_Competencies_CompetencyId"" FOREIGN KEY (""CompetencyId"") REFERENCES ""Competencies"" (""Id"") ON DELETE RESTRICT,
                    CONSTRAINT ""FK_Missions_PdfMaterials_PdfMaterialId"" FOREIGN KEY (""PdfMaterialId"") REFERENCES ""PdfMaterials"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_Missions_SyncId"" ON ""Missions"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_Missions_TopicOutpostId_OrderIndex"" ON ""Missions"" (""TopicOutpostId"", ""OrderIndex"");
                CREATE INDEX IF NOT EXISTS ""IX_Missions_CompetencyId_DifficultyLevel"" ON ""Missions"" (""CompetencyId"", ""DifficultyLevel"");

                CREATE TABLE IF NOT EXISTS ""MissionTasks"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_MissionTasks"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""MissionId"" INTEGER NOT NULL,
                    ""OrderIndex"" INTEGER NOT NULL DEFAULT 0,
                    ""TaskFormat"" INTEGER NOT NULL,
                    ""Prompt"" TEXT NOT NULL,
                    ""PdfTaskReference"" TEXT NULL,
                    ""ExpectedAnswer"" TEXT NULL,
                    ""NumericTolerance"" REAL NULL,
                    ""PayloadJson"" TEXT NULL,
                    ""HintLevel1_Direction"" TEXT NULL,
                    ""HintLevel2_FormulaOrStep"" TEXT NULL,
                    ""HintLevel3_WorkedExample"" TEXT NULL,
                    ""MaxPoints"" REAL NOT NULL DEFAULT 1.0,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_MissionTasks_Missions_MissionId"" FOREIGN KEY (""MissionId"") REFERENCES ""Missions"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_MissionTasks_SyncId"" ON ""MissionTasks"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_MissionTasks_MissionId_OrderIndex"" ON ""MissionTasks"" (""MissionId"", ""OrderIndex"");

                CREATE TABLE IF NOT EXISTS ""StudentCompetencyStates"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_StudentCompetencyStates"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""CompetencyId"" INTEGER NOT NULL,
                    ""Stage"" INTEGER NOT NULL DEFAULT 0,
                    ""HighestMedal"" INTEGER NOT NULL DEFAULT 0,
                    ""IndependenceScore"" REAL NOT NULL DEFAULT 0.0,
                    ""LastPracticedAt"" TEXT NULL,
                    ""NextReviewAt"" TEXT NULL,
                    ""IsFrozen"" INTEGER NOT NULL DEFAULT 0,
                    ""FrozenAt"" TEXT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_StudentCompetencyStates_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_StudentCompetencyStates_Competencies_CompetencyId"" FOREIGN KEY (""CompetencyId"") REFERENCES ""Competencies"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentCompetencyStates_SyncId"" ON ""StudentCompetencyStates"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentCompetencyStates_StudentId_CompetencyId"" ON ""StudentCompetencyStates"" (""StudentId"", ""CompetencyId"");
                CREATE INDEX IF NOT EXISTS ""IX_StudentCompetencyStates_StudentId_NextReviewAt"" ON ""StudentCompetencyStates"" (""StudentId"", ""NextReviewAt"");

                CREATE TABLE IF NOT EXISTS ""StudentTaskAttempts"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_StudentTaskAttempts"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""MissionId"" INTEGER NOT NULL,
                    ""MissionTaskId"" INTEGER NOT NULL,
                    ""AttemptNumber"" INTEGER NOT NULL DEFAULT 1,
                    ""SubmittedAnswerJson"" TEXT NULL,
                    ""IsCorrect"" INTEGER NOT NULL DEFAULT 0,
                    ""Score"" REAL NOT NULL DEFAULT 0.0,
                    ""LanternLevelUsed"" INTEGER NOT NULL DEFAULT 0,
                    ""TriggeredErrorTag"" TEXT NULL,
                    ""DurationSeconds"" INTEGER NOT NULL DEFAULT 0,
                    ""AttemptedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_StudentTaskAttempts_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_StudentTaskAttempts_Missions_MissionId"" FOREIGN KEY (""MissionId"") REFERENCES ""Missions"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_StudentTaskAttempts_MissionTasks_MissionTaskId"" FOREIGN KEY (""MissionTaskId"") REFERENCES ""MissionTasks"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentTaskAttempts_SyncId"" ON ""StudentTaskAttempts"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_StudentTaskAttempts_StudentId_MissionId_AttemptedAt"" ON ""StudentTaskAttempts"" (""StudentId"", ""MissionId"", ""AttemptedAt"");
                CREATE INDEX IF NOT EXISTS ""IX_StudentTaskAttempts_TriggeredErrorTag"" ON ""StudentTaskAttempts"" (""TriggeredErrorTag"");

                CREATE TABLE IF NOT EXISTS ""ClassRankingSettings"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ClassRankingSettings"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""SchoolClassId"" INTEGER NOT NULL,
                    ""AllowedPrivacyMode"" INTEGER NOT NULL DEFAULT 1,
                    ""IsRankingEnabled"" INTEGER NOT NULL DEFAULT 1,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_ClassRankingSettings_Classes_SchoolClassId"" FOREIGN KEY (""SchoolClassId"") REFERENCES ""Classes"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ClassRankingSettings_SyncId"" ON ""ClassRankingSettings"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ClassRankingSettings_SchoolClassId"" ON ""ClassRankingSettings"" (""SchoolClassId"");

                CREATE TABLE IF NOT EXISTS ""StudentRankingSettings"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_StudentRankingSettings"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""PrivacyMode"" INTEGER NOT NULL DEFAULT 0,
                    ""DisplayAlias"" TEXT NULL,
                    ""OptInConsentAt"" TEXT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_StudentRankingSettings_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentRankingSettings_SyncId"" ON ""StudentRankingSettings"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentRankingSettings_StudentId"" ON ""StudentRankingSettings"" (""StudentId"");

                CREATE TABLE IF NOT EXISTS ""WeeklyProgressSnapshots"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_WeeklyProgressSnapshots"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""SchoolClassId"" INTEGER NOT NULL,
                    ""WeekStartDate"" TEXT NOT NULL,
                    ""MissionsCompletedCount"" INTEGER NOT NULL DEFAULT 0,
                    ""TasksSolvedCount"" INTEGER NOT NULL DEFAULT 0,
                    ""CompetenciesMasteredCount"" INTEGER NOT NULL DEFAULT 0,
                    ""AverageIndependenceScore"" REAL NOT NULL DEFAULT 0.0,
                    ""TotalPracticeSeconds"" INTEGER NOT NULL DEFAULT 0,
                    ""WeeklyPoints"" REAL NOT NULL DEFAULT 0.0,
                    ""BronzeMedalsCount"" INTEGER NOT NULL DEFAULT 0,
                    ""SilverMedalsCount"" INTEGER NOT NULL DEFAULT 0,
                    ""GoldMedalsCount"" INTEGER NOT NULL DEFAULT 0,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_WeeklyProgressSnapshots_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_WeeklyProgressSnapshots_Classes_SchoolClassId"" FOREIGN KEY (""SchoolClassId"") REFERENCES ""Classes"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WeeklyProgressSnapshots_SyncId"" ON ""WeeklyProgressSnapshots"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_WeeklyProgressSnapshots_StudentId_WeekStartDate"" ON ""WeeklyProgressSnapshots"" (""StudentId"", ""WeekStartDate"");
                CREATE INDEX IF NOT EXISTS ""IX_WeeklyProgressSnapshots_SchoolClassId_WeekStartDate"" ON ""WeeklyProgressSnapshots"" (""SchoolClassId"", ""WeekStartDate"");
            ");

            // Etap 2: nowe kolumny w istniejących tabelach Atlasu (idempotentnie)
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"UnitRegions\" ADD COLUMN \"EnforceLinearOrder\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"ChapterZones\" ADD COLUMN \"EnforceLinearOrder\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"MissionTasks\" ADD COLUMN \"MicroCheckJson\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentTaskAttempts\" ADD COLUMN \"AppBlurCount\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentTaskAttempts\" ADD COLUMN \"MicroCheckPassed\" INTEGER NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentTaskAttempts\" ADD COLUMN \"PaceAnomalyFlag\" INTEGER NOT NULL DEFAULT 0;"); } catch { }

            // Etap 2: 6 nowych tabel (wyjątki ścieżki, Żar, Bestiariusz, Margines, Rekonesans, Telemetria Anty-AI)
            _dbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS ""StudentPathOverrides"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_StudentPathOverrides"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""UnitRegionId"" INTEGER NULL,
                    ""ChapterZoneId"" INTEGER NULL,
                    ""BypassLinearOrder"" INTEGER NOT NULL DEFAULT 1,
                    ""Reason"" TEXT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_StudentPathOverrides_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_StudentPathOverrides_UnitRegions_UnitRegionId"" FOREIGN KEY (""UnitRegionId"") REFERENCES ""UnitRegions"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_StudentPathOverrides_ChapterZones_ChapterZoneId"" FOREIGN KEY (""ChapterZoneId"") REFERENCES ""ChapterZones"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentPathOverrides_SyncId"" ON ""StudentPathOverrides"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_StudentPathOverrides_StudentId_UnitRegionId_ChapterZoneId"" ON ""StudentPathOverrides"" (""StudentId"", ""UnitRegionId"", ""ChapterZoneId"");

                CREATE TABLE IF NOT EXISTS ""StudentEmbers"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_StudentEmbers"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""EmberLevel"" REAL NOT NULL DEFAULT 0.0,
                    ""LastHonestSessionAt"" TEXT NULL,
                    ""ActiveDaysCount"" INTEGER NOT NULL DEFAULT 0,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_StudentEmbers_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentEmbers_SyncId"" ON ""StudentEmbers"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentEmbers_StudentId"" ON ""StudentEmbers"" (""StudentId"");

                CREATE TABLE IF NOT EXISTS ""StudentErrorTraps"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_StudentErrorTraps"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""ErrorTag"" TEXT NOT NULL,
                    ""DisplayLabel"" TEXT NOT NULL,
                    ""CompetencyId"" INTEGER NULL,
                    ""OccurrencesCount"" INTEGER NOT NULL DEFAULT 1,
                    ""TamingStreak"" INTEGER NOT NULL DEFAULT 0,
                    ""IsTamed"" INTEGER NOT NULL DEFAULT 0,
                    ""LastTriggeredAt"" TEXT NOT NULL,
                    ""LastTamedAttemptAt"" TEXT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_StudentErrorTraps_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_StudentErrorTraps_Competencies_CompetencyId"" FOREIGN KEY (""CompetencyId"") REFERENCES ""Competencies"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentErrorTraps_SyncId"" ON ""StudentErrorTraps"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentErrorTraps_StudentId_ErrorTag"" ON ""StudentErrorTraps"" (""StudentId"", ""ErrorTag"");

                CREATE TABLE IF NOT EXISTS ""PdfMarginPins"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_PdfMarginPins"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""PdfMaterialId"" INTEGER NOT NULL,
                    ""SchoolClassId"" INTEGER NULL,
                    ""StudentAnonHash"" TEXT NOT NULL,
                    ""PageNumber"" INTEGER NOT NULL DEFAULT 1,
                    ""XPercent"" REAL NOT NULL,
                    ""YPercent"" REAL NOT NULL,
                    ""ParagraphAnchor"" TEXT NULL,
                    ""NoteCategory"" INTEGER NOT NULL DEFAULT 0,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_PdfMarginPins_PdfMaterials_PdfMaterialId"" FOREIGN KEY (""PdfMaterialId"") REFERENCES ""PdfMaterials"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_PdfMarginPins_Classes_SchoolClassId"" FOREIGN KEY (""SchoolClassId"") REFERENCES ""Classes"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_PdfMarginPins_SyncId"" ON ""PdfMarginPins"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_PdfMarginPins_PdfMaterialId_PageNumber"" ON ""PdfMarginPins"" (""PdfMaterialId"", ""PageNumber"");
                CREATE INDEX IF NOT EXISTS ""IX_PdfMarginPins_PdfMaterialId_StudentAnonHash_PageNumber"" ON ""PdfMarginPins"" (""PdfMaterialId"", ""StudentAnonHash"", ""PageNumber"");

                CREATE TABLE IF NOT EXISTS ""RetakeRecons"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_RetakeRecons"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""WrittenWorkId"" INTEGER NOT NULL,
                    ""WeakCompetenciesJson"" TEXT NOT NULL DEFAULT '[]',
                    ""Status"" INTEGER NOT NULL DEFAULT 0,
                    ""CompletedMissionsCount"" INTEGER NOT NULL DEFAULT 0,
                    ""RequiredMissionsCount"" INTEGER NOT NULL DEFAULT 0,
                    ""CreatedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_RetakeRecons_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_RetakeRecons_WrittenWorks_WrittenWorkId"" FOREIGN KEY (""WrittenWorkId"") REFERENCES ""WrittenWorks"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_RetakeRecons_SyncId"" ON ""RetakeRecons"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_RetakeRecons_StudentId_WrittenWorkId"" ON ""RetakeRecons"" (""StudentId"", ""WrittenWorkId"");
                CREATE INDEX IF NOT EXISTS ""IX_RetakeRecons_Status"" ON ""RetakeRecons"" (""Status"");

                CREATE TABLE IF NOT EXISTS ""StudentTelemetryFlags"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_StudentTelemetryFlags"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""MissionId"" INTEGER NULL,
                    ""WrittenWorkId"" INTEGER NULL,
                    ""FlagType"" INTEGER NOT NULL,
                    ""Severity"" INTEGER NOT NULL DEFAULT 1,
                    ""DetailsJson"" TEXT NULL,
                    ""IsReviewedByTeacher"" INTEGER NOT NULL DEFAULT 0,
                    ""DetectedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_StudentTelemetryFlags_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_StudentTelemetryFlags_Missions_MissionId"" FOREIGN KEY (""MissionId"") REFERENCES ""Missions"" (""Id"") ON DELETE SET NULL,
                    CONSTRAINT ""FK_StudentTelemetryFlags_WrittenWorks_WrittenWorkId"" FOREIGN KEY (""WrittenWorkId"") REFERENCES ""WrittenWorks"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_StudentTelemetryFlags_SyncId"" ON ""StudentTelemetryFlags"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_StudentTelemetryFlags_StudentId_IsReviewedByTeacher_DetectedAt"" ON ""StudentTelemetryFlags"" (""StudentId"", ""IsReviewedByTeacher"", ""DetectedAt"");

                CREATE TABLE IF NOT EXISTS ""ArenaSessions"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ArenaSessions"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""StudentId"" INTEGER NOT NULL,
                    ""UnitRegionId"" INTEGER NOT NULL,
                    ""ChapterZoneId"" INTEGER NULL,
                    ""Mode"" INTEGER NOT NULL DEFAULT 1,
                    ""TimerEnabled"" INTEGER NOT NULL DEFAULT 0,
                    ""TimeLimitSeconds"" INTEGER NULL,
                    ""DurationSeconds"" INTEGER NOT NULL DEFAULT 0,
                    ""TotalTasks"" INTEGER NOT NULL DEFAULT 0,
                    ""CorrectTasks"" INTEGER NOT NULL DEFAULT 0,
                    ""ScorePercent"" REAL NOT NULL DEFAULT 0.0,
                    ""IndependenceScore"" REAL NOT NULL DEFAULT 0.0,
                    ""BreakdownJson"" TEXT NOT NULL DEFAULT '{{}}',
                    ""IsFrozenPractice"" INTEGER NOT NULL DEFAULT 0,
                    ""CompletedAt"" TEXT NOT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_ArenaSessions_Students_StudentId"" FOREIGN KEY (""StudentId"") REFERENCES ""Students"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_ArenaSessions_UnitRegions_UnitRegionId"" FOREIGN KEY (""UnitRegionId"") REFERENCES ""UnitRegions"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_ArenaSessions_ChapterZones_ChapterZoneId"" FOREIGN KEY (""ChapterZoneId"") REFERENCES ""ChapterZones"" (""Id"") ON DELETE SET NULL
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ArenaSessions_SyncId"" ON ""ArenaSessions"" (""SyncId"");
                CREATE INDEX IF NOT EXISTS ""IX_ArenaSessions_StudentId_UnitRegionId_CompletedAt"" ON ""ArenaSessions"" (""StudentId"", ""UnitRegionId"", ""CompletedAt"");

                CREATE TABLE IF NOT EXISTS ""ClassExpeditions"" (
                    ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ClassExpeditions"" PRIMARY KEY AUTOINCREMENT,
                    ""SyncId"" TEXT NOT NULL,
                    ""SchoolClassId"" INTEGER NOT NULL,
                    ""UnitRegionId"" INTEGER NOT NULL,
                    ""Title"" TEXT NOT NULL,
                    ""TargetPercent"" INTEGER NOT NULL DEFAULT 80,
                    ""DeadlineAt"" TEXT NULL,
                    ""IsEnabled"" INTEGER NOT NULL DEFAULT 1,
                    ""RewardBadgeLabel"" TEXT NULL,
                    ""UpdatedAt"" TEXT NOT NULL,
                    CONSTRAINT ""FK_ClassExpeditions_Classes_SchoolClassId"" FOREIGN KEY (""SchoolClassId"") REFERENCES ""Classes"" (""Id"") ON DELETE CASCADE,
                    CONSTRAINT ""FK_ClassExpeditions_UnitRegions_UnitRegionId"" FOREIGN KEY (""UnitRegionId"") REFERENCES ""UnitRegions"" (""Id"") ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ClassExpeditions_SyncId"" ON ""ClassExpeditions"" (""SyncId"");
                CREATE UNIQUE INDEX IF NOT EXISTS ""IX_ClassExpeditions_SchoolClassId_UnitRegionId"" ON ""ClassExpeditions"" (""SchoolClassId"", ""UnitRegionId"");
            ");

            // Żar 2.0 (Model Paleniska) + Bestiariusz 2.0 (ThreatScore i pamięć nawrotów) — idempotentne kolumny SQLite
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentEmbers\" ADD COLUMN \"LastFuelAt\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentEmbers\" ADD COLUMN \"LastEvaluatedAt\" TEXT NOT NULL DEFAULT '1970-01-01 00:00:00';"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentEmbers\" ADD COLUMN \"ReachedOptimalSinceZero\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentEmbers\" ADD COLUMN \"WeeklyHearthPoints\" REAL NOT NULL DEFAULT 0.0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentEmbers\" ADD COLUMN \"WeeklyHearthWeekStart\" TEXT NULL;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentEmbers\" ADD COLUMN \"TotalHearthPoints\" REAL NOT NULL DEFAULT 0.0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentEmbers\" ADD COLUMN \"OptimalHoursTotal\" REAL NOT NULL DEFAULT 0.0;"); } catch { }

            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentErrorTraps\" ADD COLUMN \"ThreatScore\" REAL NOT NULL DEFAULT 0.0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentErrorTraps\" ADD COLUMN \"LifetimeErrors\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentErrorTraps\" ADD COLUMN \"RelapseCount\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentErrorTraps\" ADD COLUMN \"ConsecutiveCleanPasses\" INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { _dbContext.Database.ExecuteSqlRaw("ALTER TABLE \"StudentErrorTraps\" ADD COLUMN \"WasEverActive\" INTEGER NOT NULL DEFAULT 0;"); } catch { }

            // Jednorazowe uzupełnienie wartości bazowych dla istniejących wierszy
            try
            {
                _dbContext.Database.ExecuteSqlRaw(@"
                    UPDATE ""StudentEmbers""
                    SET ""LastFuelAt"" = COALESCE(""LastFuelAt"", ""LastHonestSessionAt""),
                        ""LastEvaluatedAt"" = CASE WHEN ""LastEvaluatedAt"" = '1970-01-01 00:00:00' OR ""LastEvaluatedAt"" IS NULL THEN ""UpdatedAt"" ELSE ""LastEvaluatedAt"" END,
                        ""ReachedOptimalSinceZero"" = CASE WHEN ""EmberLevel"" >= 70 THEN 1 ELSE ""ReachedOptimalSinceZero"" END
                    WHERE ""LastEvaluatedAt"" = '1970-01-01 00:00:00' OR ""LastEvaluatedAt"" IS NULL;

                    UPDATE ""StudentErrorTraps""
                    SET ""LifetimeErrors"" = CASE WHEN ""LifetimeErrors"" = 0 THEN ""OccurrencesCount"" ELSE ""LifetimeErrors"" END,
                        ""ConsecutiveCleanPasses"" = CASE WHEN ""ConsecutiveCleanPasses"" = 0 THEN ""TamingStreak"" ELSE ""ConsecutiveCleanPasses"" END,
                        ""WasEverActive"" = CASE WHEN ""OccurrencesCount"" >= 2 OR ""IsTamed"" = 1 THEN 1 ELSE ""WasEverActive"" END,
                        ""ThreatScore"" = CASE
                            WHEN ""ThreatScore"" > 0 THEN ""ThreatScore""
                            WHEN ""IsTamed"" = 1 THEN 10.0
                            WHEN ""OccurrencesCount"" >= 2 THEN MIN(100.0, 22.0 + (""OccurrencesCount"" - 1) * 20.0)
                            WHEN ""OccurrencesCount"" = 1 THEN 22.0
                            ELSE 0.0
                        END
                    WHERE ""LifetimeErrors"" = 0 AND ""OccurrencesCount"" > 0;
                ");
            }
            catch { }
        }

        // --- ZAKTUALIZOWANA LOGIKA ROZKŁADU MATERIAŁU ---
        
        public List<CurriculumNode> GetAllCurriculumNodes()
        {
            _dbContext.ChangeTracker.Clear();
            // Musimy "Dołączyć" (Include) nową tabelę plików do zapytań o tematy
            return _dbContext.CurriculumNodes.Include(n => n.Files).ToList();
        }

        public void AddTopicFile(int nodeId, string fileType, string fileName, string path)
        {
            var f = new TopicFile { CurriculumNodeId = nodeId, FileType = fileType, FileName = fileName, FilePath = path };
            _dbContext.TopicFiles.Add(f);
            _dbContext.SaveChanges();
        }

        public void DeleteTopicFile(int fileId)
        {
            var f = _dbContext.TopicFiles.Find(fileId);
            if (f != null) { _dbContext.TopicFiles.Remove(f); _dbContext.SaveChanges(); }
        }

        public void UpdateTopicFilePath(int fileId, string newPath)
        {
            var f = _dbContext.TopicFiles.Find(fileId);
            if (f != null && f.FilePath != newPath)
            {
                f.FilePath = newPath;
                _dbContext.SaveChanges();
            }
        }

        // PRZYWRÓCONA METODA: Niezbędna do edycji nazw i godzin tematów
        public void UpdateCurriculumNode(int id, string newName, int? newHours)
        {
            var tracked = _dbContext.CurriculumNodes.Find(id);
            if (tracked != null)
            {
                tracked.Name = newName; tracked.Hours = newHours;
                _dbContext.SaveChanges();
            }
        }

        // POBIERANIE SZABLONU (Dni Tygodnia)
        public List<LessonTemplateItem> GetLessonTemplates()
        {
            _dbContext.ChangeTracker.Clear();
            return _dbContext.LessonTemplateItems.ToList();
        }

        // ZAPISYWANIE SZABLONU (Gdy użytkownik edytuje klasy/godziny)
        public void SaveLessonTemplates(List<LessonTemplateItem> templates)
        {
            _dbContext.LessonTemplateItems.RemoveRange(_dbContext.LessonTemplateItems);
            _dbContext.LessonTemplateItems.AddRange(templates);
            _dbContext.SaveChanges();
        }

        // POBIERANIE ZREALIZOWANYCH MATERIAŁÓW DLA DANEGO TYGODNIA
        public List<LessonScheduleItem> GetScheduleForWeek(DateTime mondayDate)
        {
            _dbContext.ChangeTracker.Clear();
            DateTime sundayDate = mondayDate.AddDays(6);
            return _dbContext.LessonScheduleItems
                             .Where(i => i.Date >= mondayDate && i.Date <= sundayDate)
                             .ToList();
        }

        // ZAPISYWANIE ZREALIZOWANYCH MATERIAŁÓW
        public void SaveScheduleMaterials(List<LessonScheduleItem> items)
        {
            if (!items.Any()) return;
            
            var dates = items.Select(i => i.Date).Distinct().ToList();
            var existing = _dbContext.LessonScheduleItems.Where(i => dates.Contains(i.Date)).ToList();
            
            _dbContext.LessonScheduleItems.RemoveRange(existing);
            // Zapisz element, jeśli ma wpisany materiał LUB ma wpisane uwagi
            _dbContext.LessonScheduleItems.AddRange(items.Where(i => !string.IsNullOrWhiteSpace(i.Material) || !string.IsNullOrWhiteSpace(i.Notes)));
            _dbContext.SaveChanges();
        }

        // POBIERANIE CAŁEJ HISTORII DLA ZNAKÓW WODNYCH
        public List<LessonScheduleItem> GetAllScheduleMaterials()
        {
            _dbContext.ChangeTracker.Clear();
            // Pobieramy wszystko, co nie jest w całości puste
            return _dbContext.LessonScheduleItems.Where(i => i.Material != "" || i.Notes != null).ToList();
        }

        public CurriculumNode AddCurriculumNode(string name, int? hours, int level, int? parentId)
        {
            // Nowy element dostaje najwyższy indeks, aby trafić na sam koniec listy
            int maxOrder = _dbContext.CurriculumNodes.Where(n => n.ParentId == parentId).Select(n => (int?)n.OrderIndex).Max() ?? 0;
            
            var node = new CurriculumNode { Name = name, Hours = hours, Level = level, ParentId = parentId, OrderIndex = maxOrder + 1 };
            _dbContext.CurriculumNodes.Add(node);
            _dbContext.SaveChanges();
            return node;
        }

        // NOWOŚĆ: Logika zamiany kolejności tematów/rozdziałów
        public void MoveCurriculumNode(int id, bool moveUp)
        {
            var node = _dbContext.CurriculumNodes.Find(id);
            if (node == null) return;

            var siblings = _dbContext.CurriculumNodes
                .Where(n => n.ParentId == node.ParentId)
                .OrderBy(n => n.OrderIndex).ThenBy(n => n.Id)
                .ToList();

            // Normalizacja starych rekordów, które miały OrderIndex = 0
            for (int i = 0; i < siblings.Count; i++) siblings[i].OrderIndex = i;

            int currentIndex = siblings.FindIndex(n => n.Id == id);
            
            if (moveUp && currentIndex > 0)
            {
                siblings[currentIndex].OrderIndex--;
                siblings[currentIndex - 1].OrderIndex++;
            }
            else if (!moveUp && currentIndex < siblings.Count - 1)
            {
                siblings[currentIndex].OrderIndex++;
                siblings[currentIndex + 1].OrderIndex--;
            }

            _dbContext.SaveChanges();
        }

        public void DeleteCurriculumNode(int id)
        {
            var nodes = _dbContext.CurriculumNodes.ToList();
            DeleteNodeRecursive(id, nodes);
            _dbContext.SaveChanges();
        }

        private void DeleteNodeRecursive(int id, List<CurriculumNode> allNodes)
        {
            var children = allNodes.Where(n => n.ParentId == id).ToList();
            foreach (var child in children) DeleteNodeRecursive(child.Id, allNodes);
            
            var node = _dbContext.CurriculumNodes.Find(id);
            if (node != null) _dbContext.CurriculumNodes.Remove(node);
        }

        public void UpdateCurriculumNodeExpanded(int id, bool isExpanded)
        {
            try
            {
                _dbContext.Database.ExecuteSqlRaw(
                    "UPDATE \"CurriculumNodes\" SET \"IsExpanded\" = {0} WHERE \"Id\" = {1}",
                    isExpanded ? 1 : 0, id);
            }
            catch { }
        }

        public List<string> GetOrderedCurriculumTopics()
        {
            var allNodes = GetAllCurriculumNodes();
            var roots = allNodes.Where(n => n.ParentId == null).OrderBy(n => n.OrderIndex).ThenBy(n => n.Id).ToList();
            var result = new List<string>();

            void Traverse(CurriculumNode node)
            {
                var children = allNodes.Where(n => n.ParentId == node.Id).OrderBy(n => n.OrderIndex).ThenBy(n => n.Id).ToList();
                bool hasChildren = children.Any();
                bool isLeaf = !hasChildren && (node.Level == 2 || node.Hours.HasValue);

                if (isLeaf && node.Hours.HasValue && node.Hours.Value > 0)
                {
                    result.Add(node.Name);
                }

                foreach (var child in children)
                {
                    Traverse(child);
                }
            }

            foreach (var root in roots)
            {
                Traverse(root);
            }

            return result;
        }

        public string? GetLastRealizedTopicForClass(string className, DateTime currentDate, string currentTimeSlot)
        {
            if (string.IsNullOrWhiteSpace(className)) return null;

            var allTopics = GetOrderedCurriculumTopics();
            if (!allTopics.Any()) return null;

            var classTemplates = GetLessonTemplates()
                .Where(t => t.ClassName.Equals(className.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

            var allHist = GetAllScheduleMaterials()
                .OrderByDescending(h => h.Date)
                .ToList();

            foreach (var item in allHist)
            {
                // Must be in the past or earlier on the same day
                if (item.Date > currentDate) continue;
                if (item.Date == currentDate && !string.IsNullOrWhiteSpace(currentTimeSlot) && item.TimeSlot == currentTimeSlot) continue;

                // Verify that this schedule item was for this class
                bool isForClass = classTemplates.Any(t => t.DayOfWeek == item.Date.DayOfWeek && t.TimeSlot == item.TimeSlot);
                if (!isForClass) continue;

                if (string.IsNullOrWhiteSpace(item.Material)) continue;

                string mat = item.Material.Trim();
                string topicCandidate = mat;
                if (mat.Contains(":"))
                {
                    topicCandidate = mat.Substring(0, mat.IndexOf(':')).Trim();
                }

                var matchingTopic = allTopics.FirstOrDefault(t => t.Equals(topicCandidate, StringComparison.OrdinalIgnoreCase));
                if (matchingTopic != null)
                {
                    return matchingTopic;
                }
            }

            return null;
        }

        public void Dispose() => _dbContext.Dispose();

        // --- NOWOŚĆ: LOGIKA PLANU ZAJĘĆ (WIDOK DZIENNY/TYGODNIOWY) ---

        public List<LessonScheduleItem> GetFullSchedule()
        {
            _dbContext.ChangeTracker.Clear();
            return _dbContext.LessonScheduleItems.ToList();
        }

        public List<SchoolClass> GetAllClasses() => _dbContext.Classes.ToList();

        public SchoolClass AddClass(string className)
        {
            var newClass = new SchoolClass { Name = className };
            _dbContext.Classes.Add(newClass); _dbContext.SaveChanges(); return newClass;
        }

        public void UpdateClassName(SchoolClass schoolClass, string newName)
        {
            var tracked = _dbContext.Classes.Find(schoolClass.Id);
            if (tracked != null) { tracked.Name = newName; _dbContext.SaveChanges(); }
        }

        public void DeleteClass(SchoolClass schoolClass)
        {
            var tracked = _dbContext.Classes.Find(schoolClass.Id);
            if (tracked != null) { _dbContext.Classes.Remove(tracked); _dbContext.SaveChanges(); }
        }

        public List<WorkTemplate> GetAllTemplates() =>
            _dbContext.WorkTemplates
                .Include(t => t.Tasks)
                    .ThenInclude(tt => tt.TaskCompetencies)
                        .ThenInclude(tc => tc.Competency)
                .ToList();
        
        public void AddTemplate(WorkTemplate template)
        {
            _dbContext.WorkTemplates.Add(template); _dbContext.SaveChanges();
        }

        public void UpdateTemplate(WorkTemplate template, List<WorkTemplateTask> generatedTasks, string newTitle, double maxPoints, string type, bool hasGroups)
        {
            var tracked = _dbContext.WorkTemplates.Include(t => t.Tasks).FirstOrDefault(t => t.Id == template.Id);
            if (tracked == null) return;

            foreach (var oldTask in tracked.Tasks.ToList())
            {
                string oldGrp = string.IsNullOrEmpty(oldTask.GroupName) ? "A" : oldTask.GroupName;
                var match = generatedTasks.FirstOrDefault(t => (string.IsNullOrEmpty(t.GroupName) ? "A" : t.GroupName) == oldGrp && t.TaskNumber == oldTask.TaskNumber);
                
                if (match != null)
                {
                    oldTask.MaxPointsLevel1 = match.MaxPointsLevel1; oldTask.MaxPointsLevel2 = match.MaxPointsLevel2; oldTask.MaxPointsLevel3 = match.MaxPointsLevel3;
                    oldTask.GroupName = match.GroupName;
                    generatedTasks.Remove(match);
                }
                else _dbContext.WorkTemplateTasks.Remove(oldTask);
            }
            foreach (var newTask in generatedTasks) tracked.Tasks.Add(newTask);
            
            tracked.Title = newTitle; tracked.MaxFinalPoints = maxPoints; tracked.WorkType = type; tracked.HasGroups = hasGroups;
            _dbContext.SaveChanges();
        }

        public void DeleteTemplate(int templateId)
        {
            var tracked = _dbContext.WorkTemplates.Include(t => t.Tasks).FirstOrDefault(t => t.Id == templateId);
            if (tracked != null) { _dbContext.WorkTemplateTasks.RemoveRange(tracked.Tasks); _dbContext.WorkTemplates.Remove(tracked); _dbContext.SaveChanges(); }
        }

        public List<CalendarEventViewModel> GetGlobalCalendarEvents(bool upcomingOnly, bool includeAllWorks)
        {
            _dbContext.ChangeTracker.Clear(); 
            var events = new List<CalendarEventViewModel>();
            var today = DateTime.Today;

            var retakesQuery = _dbContext.PlannedRetakes.Include(r => r.WrittenWork).ThenInclude(w => w.SchoolClass).Include(r => r.Attendees).AsQueryable();
            if (upcomingOnly) retakesQuery = retakesQuery.Where(r => r.Date >= today);
            
            foreach(var r in retakesQuery.ToList()) {
                if (r.WrittenWork == null) continue;
                events.Add(new CalendarEventViewModel {
                    EventId = r.Id, WorkId = r.WrittenWorkId, IsRetake = true, SortDate = r.Date,
                    DateDisplay = r.Date.ToString("dd.MM.yyyy"), TimeDisplay = string.IsNullOrEmpty(r.Time) ? "-" : r.Time,
                    WorkType = r.WrittenWork.WorkType ?? "", Title = r.WrittenWork.Title ?? "", ClassName = r.WrittenWork.SchoolClass?.Name ?? "",
                    AttendeeIds = r.Attendees?.Select(a => a.StudentId).ToList() ?? new List<int>(), AttendeesCountDisplay = (r.Attendees?.Count ?? 0).ToString()
                });
            }

            if (includeAllWorks)
            {
                var worksQuery = _dbContext.WrittenWorks.Include(w => w.SchoolClass).ThenInclude(c => c.Students).Where(w => !w.IsIndividual).AsQueryable();
                if (upcomingOnly) worksQuery = worksQuery.Where(w => w.DateWritten >= today);

                foreach(var w in worksQuery.ToList()) {
                    if (w.SchoolClass == null) continue;
                    events.Add(new CalendarEventViewModel {
                        EventId = w.Id, WorkId = w.Id, IsRetake = false, SortDate = w.DateWritten ?? DateTime.MinValue,
                        DateDisplay = w.DateWritten?.ToString("dd.MM.yyyy") ?? "Brak", TimeDisplay = "-",
                        WorkType = w.WorkType ?? "", Title = w.Title ?? "", ClassName = w.SchoolClass.Name ?? "", 
                        AttendeesCountDisplay = (w.SchoolClass.Students?.Count ?? 0).ToString()
                    });
                }
            }
            // Sortowanie: 1. Data, 2. Godzina (Puste na koniec), 3. Tytuł
            return events
                .OrderBy(e => e.SortDate)
                .ThenBy(e => string.IsNullOrEmpty(e.TimeDisplay) || e.TimeDisplay == "-")
                .ThenBy(e => e.TimeDisplay)
                .ThenBy(e => e.Title)
                .ToList();
        }

        public List<PlannedRetake> GetPlannedRetakesForDate(DateTime date)
        {
            _dbContext.ChangeTracker.Clear();
            var d = date.Date;
            return _dbContext.PlannedRetakes
                .Include(r => r.WrittenWork)
                    .ThenInclude(w => w.SchoolClass)
                .Include(r => r.Attendees)
                    .ThenInclude(a => a.Student)
                .Where(r => r.Date.Date == d)
                .ToList();
        }

        

        public List<Student> GetStudentsByClass(int classId)
        {
            _dbContext.ChangeTracker.Clear();
            return _dbContext.Students.Where(s => s.SchoolClassId == classId).Include(s => s.WrittenWorks).ToList();
        }

        public List<WrittenWork> GetWorksByClass(int classId)
        {
            _dbContext.ChangeTracker.Clear();
            return _dbContext.WrittenWorks.Where(w => w.SchoolClassId == classId).Include(w => w.Tasks).ToList();
        }

        public Student AddStudent(string firstName, string lastName, int classId, int journalNumber)
        {
            var student = new Student { FirstName = firstName, LastName = lastName, SchoolClassId = classId, JournalNumber = journalNumber };
            _dbContext.Students.Add(student); _dbContext.SaveChanges(); return student;
        }

        public void UpdateStudent(Student student)
        {
            var tracked = _dbContext.Students.Find(student.Id);
            if (tracked != null)
            {
                tracked.FirstName = student.FirstName; tracked.LastName = student.LastName; 
                tracked.JournalNumber = student.JournalNumber; tracked.AveragePercentage = student.AveragePercentage;
                _dbContext.SaveChanges();
            }
        }

        public void DeleteStudent(Student student)
        {
            var tracked = _dbContext.Students.Find(student.Id);
            if (tracked != null) { _dbContext.Students.Remove(tracked); _dbContext.SaveChanges(); }
        }

        public void RecalculateClassAverages(int classId)
        {
            var allStudents = GetStudentsByClass(classId);
            var classWorks = GetWorksByClass(classId);
            var allScores = _dbContext.StudentTaskScores.Where(s => s.Student.SchoolClassId == classId).ToList();
            var allRecords = _dbContext.StudentWorkRecords.Where(r => r.Student.SchoolClassId == classId).ToList();

            foreach (var student in allStudents)
            {
                var studentScores = allScores.Where(s => s.StudentId == student.Id).ToList();
                var studentRecords = allRecords.Where(r => r.StudentId == student.Id).ToList();
                double totalEarnedP = 0, totalPossibleM = 0;

                foreach (var work in classWorks)
                {
                    var workScores = studentScores.Where(s => work.Tasks.Any(t => t.Id == s.WrittenWorkTaskId)).ToList();
                    var workRecord = studentRecords.FirstOrDefault(r => r.WrittenWorkId == work.Id);
                    
                    bool hasBaseScores = workScores.Any(s => s.PointsLevel1.HasValue || s.PointsLevel2.HasValue || s.PointsLevel3.HasValue);
                    bool hasRetakeScores = workScores.Any(s => s.RetakePointsLevel1.HasValue || s.RetakePointsLevel2.HasValue || s.RetakePointsLevel3.HasValue);

                    if (workRecord != null && workRecord.IsAbsent) continue;

                    // NOWOŚĆ: To samo filtrowanie dla ogólnego przeliczania klasy
                    var baseTasks = work.Tasks;
                    var retakeTasks = work.Tasks;

                    if (work.HasGroups && workRecord != null)
                    {
                        if (!string.IsNullOrEmpty(workRecord.Group))
                            baseTasks = work.Tasks.Where(t => t.GroupName == workRecord.Group).ToList();
                        
                        if (!string.IsNullOrEmpty(workRecord.RetakeGroup))
                            retakeTasks = work.Tasks.Where(t => t.GroupName == workRecord.RetakeGroup).ToList();
                        else if (!string.IsNullOrEmpty(workRecord.Group))
                            retakeTasks = work.Tasks.Where(t => t.GroupName == workRecord.Group).ToList();
                    }

                    double baseSum = (hasBaseScores || hasRetakeScores) ? GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, baseTasks, workScores, false) : 0;
                    double retakeSum = (hasBaseScores || hasRetakeScores) ? GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, retakeTasks, workScores, true) : 0;

                    if (workRecord != null && workRecord.IsRetakeActive && hasRetakeScores && retakeSum > baseSum)
                    { totalEarnedP += retakeSum; totalPossibleM += work.MaxFinalPoints; }
                    else if (hasBaseScores)
                    { totalEarnedP += baseSum; totalPossibleM += work.MaxFinalPoints; }
                }

                double average = totalPossibleM > 0 ? Math.Round((totalEarnedP / totalPossibleM) * 100, 0, MidpointRounding.AwayFromZero) : 0;
                if (student.AveragePercentage != average)
                {
                    var tracked = _dbContext.Students.Find(student.Id);
                    if(tracked != null) { tracked.AveragePercentage = average; _dbContext.SaveChanges(); }
                }
            }
        }

        public int GetGradedStudentsCountForWork(int classId, WrittenWork work)
        {
            var taskIds = work.Tasks.Select(t => t.Id).ToList();
            var absentIds = _dbContext.StudentWorkRecords.Where(r => r.WrittenWorkId == work.Id && r.IsAbsent).Select(r => r.StudentId).ToList();
            return _dbContext.StudentTaskScores
                .Where(s => taskIds.Contains(s.WrittenWorkTaskId) && !absentIds.Contains(s.StudentId) && 
                            (s.PointsLevel1 != null || s.PointsLevel2 != null || s.PointsLevel3 != null || s.RetakePointsLevel1 != null || s.RetakePointsLevel2 != null || s.RetakePointsLevel3 != null))
                .Select(s => s.StudentId).Distinct().Count();
        }

        /// <summary>
        /// Oblicza średnią punktów i procentów dla prac pisemnych w danej klasie.
        /// Zwraca słownik: workId -> (displayString, avgPoints, avgPercentage, gradedCount).
        /// </summary>
        public Dictionary<int, (string display, double? avgPoints, double? avgPercentage, int gradedCount)> GetClassWorksAverages(int classId, List<WrittenWork> works)
        {
            var result = new Dictionary<int, (string display, double? avgPoints, double? avgPercentage, int gradedCount)>();
            if (works == null || !works.Any()) return result;

            var students = _dbContext.Students.Where(s => s.SchoolClassId == classId).ToList();
            var studentIds = students.Select(s => s.Id).ToList();
            var workIds = works.Select(w => w.Id).ToList();

            var allRecords = _dbContext.StudentWorkRecords
                .Where(r => workIds.Contains(r.WrittenWorkId) && studentIds.Contains(r.StudentId))
                .ToList();

            var allTaskIds = works.SelectMany(w => w.Tasks.Select(t => t.Id)).ToList();
            var allScores = _dbContext.StudentTaskScores
                .Where(s => allTaskIds.Contains(s.WrittenWorkTaskId) && studentIds.Contains(s.StudentId))
                .ToList();

            foreach (var work in works)
            {
                var taskIds = work.Tasks.Select(t => t.Id).ToList();
                if (!taskIds.Any() || !students.Any())
                {
                    result[work.Id] = ("Brak ocen", null, null, 0);
                    continue;
                }

                var workRecords = allRecords.Where(r => r.WrittenWorkId == work.Id).ToList();
                var workScores = allScores.Where(s => taskIds.Contains(s.WrittenWorkTaskId)).ToList();

                double totalPoints = 0;
                int gradedCount = 0;

                foreach (var student in students)
                {
                    var record = workRecords.FirstOrDefault(r => r.StudentId == student.Id);
                    if (record != null && record.IsAbsent)
                    {
                        continue; // Uczeń nieobecny (NB)
                    }

                    var studentScores = workScores.Where(s => s.StudentId == student.Id).ToList();
                    bool hasBase = studentScores.Any(s => s.PointsLevel1.HasValue || s.PointsLevel2.HasValue || s.PointsLevel3.HasValue);
                    bool hasRetake = studentScores.Any(s => s.RetakePointsLevel1.HasValue || s.RetakePointsLevel2.HasValue || s.RetakePointsLevel3.HasValue);

                    if (!hasBase && !hasRetake)
                    {
                        continue; // Uczeń nieoceniony
                    }

                    var baseTasks = work.Tasks;
                    var retakeTasks = work.Tasks;

                    if (work.HasGroups && record != null)
                    {
                        if (!string.IsNullOrEmpty(record.Group))
                            baseTasks = work.Tasks.Where(t => t.GroupName == record.Group).ToList();

                        if (!string.IsNullOrEmpty(record.RetakeGroup))
                            retakeTasks = work.Tasks.Where(t => t.GroupName == record.RetakeGroup).ToList();
                        else if (!string.IsNullOrEmpty(record.Group))
                            retakeTasks = work.Tasks.Where(t => t.GroupName == record.Group).ToList();
                    }

                    double baseSum = hasBase ? GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, baseTasks, studentScores, false) : 0;
                    double retakeSum = hasRetake ? GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, retakeTasks, studentScores, true) : 0;

                    bool useRetake = record != null && record.IsRetakeActive && hasRetake && retakeSum > baseSum;
                    double finalScore = useRetake ? retakeSum : (hasBase ? baseSum : retakeSum);

                    totalPoints += finalScore;
                    gradedCount++;
                }

                if (gradedCount == 0)
                {
                    result[work.Id] = ("Brak ocen", null, null, 0);
                }
                else
                {
                    double avgPoints = totalPoints / gradedCount;
                    double avgPercentage = work.MaxFinalPoints > 0 ? (avgPoints / work.MaxFinalPoints) * 100.0 : 0;

                    string pointsFormatted = Math.Round(avgPoints, 2).ToString("0.##");
                    string maxPointsFormatted = work.MaxFinalPoints.ToString("0.##");
                    int percentRounded = (int)Math.Round(avgPercentage, 0, MidpointRounding.AwayFromZero);

                    string display = $"{percentRounded}%";
                    result[work.Id] = (display, avgPoints, avgPercentage, gradedCount);
                }
            }

            return result;
        }

        // NOWOŚĆ: Błyskawiczne sprawdzenie, czy w ogóle są jakieś oceny z danej pracy
        public bool HasWorkAnyScores(int workId)
        {
            return _dbContext.StudentTaskScores.Any(s => 
                s.WrittenWorkTask.WrittenWorkId == workId && 
                (s.PointsLevel1 != null || s.PointsLevel2 != null || s.PointsLevel3 != null || 
                 s.RetakePointsLevel1 != null || s.RetakePointsLevel2 != null || s.RetakePointsLevel3 != null));
        }

        public List<PlannedRetake> GetCalendarRetakes(int classId, bool upcomingOnly)
        {
            _dbContext.ChangeTracker.Clear();
            var query = _dbContext.PlannedRetakes.Include(r => r.WrittenWork).Include(r => r.Attendees).ThenInclude(a => a.Student)
                .Where(r => r.WrittenWork.SchoolClassId == classId);
            
            if (upcomingOnly) query = query.Where(r => r.Date >= DateTime.Today);
            return query.ToList();
        }

        public void DeletePlannedRetake(int retakeId)
        {
            var retake = _dbContext.PlannedRetakes
                .Include(r => r.Attendees).ThenInclude(a => a.Student)
                .Include(r => r.WrittenWork).ThenInclude(w => w.SchoolClass)
                .FirstOrDefault(r => r.Id == retakeId);
            if (retake != null) 
            { 
                long workId = retake.WrittenWorkId;
                string? className = retake.WrittenWork?.SchoolClass?.Name;
                string workTitle = retake.WrittenWork?.Title ?? "poprawy";
                var jNums = retake.Attendees
                    .Where(a => a.Student != null)
                    .Select(a => a.Student.JournalNumber)
                    .ToList();

                _dbContext.PlannedRetakeStudents.RemoveRange(retake.Attendees);
                _dbContext.PlannedRetakes.Remove(retake); 
                _dbContext.SaveChanges(); 

                // Natychmiastowe usunięcie zaplanowanych terminów z chmury Supabase
                if (!string.IsNullOrEmpty(className) && jNums.Any())
                {
                    try
                    {
                        var syncService = new CloudSyncService();
                        if (syncService.IsConfigured)
                        {
                            _ = System.Threading.Tasks.Task.Run(() => syncService.CancelOrDeleteRetakeSignupsInCloudAsync(workId, className, jNums, workTitle));
                        }
                    }
                    catch { }
                }
            }
        }

        public void RemoveStudentFromRetake(int retakeId, int studentId)
        {
            var retake = _dbContext.PlannedRetakes
                .Include(r => r.WrittenWork).ThenInclude(w => w.SchoolClass)
                .FirstOrDefault(r => r.Id == retakeId);
            var attendee = _dbContext.PlannedRetakeStudents.FirstOrDefault(a => a.PlannedRetakeId == retakeId && a.StudentId == studentId);
            var student = _dbContext.Students.Find(studentId);

            if (attendee != null) 
            { 
                _dbContext.PlannedRetakeStudents.Remove(attendee); 
                _dbContext.SaveChanges(); 

                // Usunięcie zgłoszenia tego konkretnego ucznia z chmury Supabase
                if (retake?.WrittenWork?.SchoolClass != null && student != null)
                {
                    try
                    {
                        var syncService = new CloudSyncService();
                        if (syncService.IsConfigured)
                        {
                            _ = System.Threading.Tasks.Task.Run(() => syncService.CancelOrDeleteRetakeSignupsInCloudAsync(
                                retake.WrittenWorkId,
                                retake.WrittenWork.SchoolClass.Name,
                                new List<int> { student.JournalNumber },
                                retake.WrittenWork.Title ?? "poprawy"
                            ));
                        }
                    }
                    catch { }
                }
            }
        }

        public List<RetakeStudentDetailViewModel> GetRetakeStudentDetails(int workId, List<int> attendeeIds)
        {
            var details = new List<RetakeStudentDetailViewModel>();
            var students = _dbContext.Students.Where(s => attendeeIds.Contains(s.Id)).ToList();
            var records = _dbContext.StudentWorkRecords.Where(r => r.WrittenWorkId == workId && attendeeIds.Contains(r.StudentId)).ToList();
            var allScores = _dbContext.StudentTaskScores.Where(s => s.WrittenWorkTask.WrittenWorkId == workId && attendeeIds.Contains(s.StudentId)).ToList();

            foreach (var student in students)
            {
                var record = records.FirstOrDefault(r => r.StudentId == student.Id);
                var scores = allScores.Where(s => s.StudentId == student.Id).ToList();

                string group = "-";
                if (record != null)
                {
                    if (record.IsAbsent) group = "NB";
                    else group = string.IsNullOrEmpty(record.Group) ? "-" : record.Group;
                }

                details.Add(new RetakeStudentDetailViewModel { StudentId = student.Id, StudentName = student.FullName, OriginalGroup = group });
            }
            return details.OrderBy(d => d.StudentName).ToList();
        }

        public WrittenWork AddWork(WrittenWork work)
        {
            _dbContext.WrittenWorks.Add(work); _dbContext.SaveChanges(); return work;
        }

        public WrittenWork? GetWorkById(int workId) => _dbContext.WrittenWorks.Find(workId);
        
        public WrittenWork? GetWorkByIdWithTasks(int workId)
        {
            _dbContext.ChangeTracker.Clear();
            return _dbContext.WrittenWorks
                .Include(w => w.Tasks)
                    .ThenInclude(t => t.TaskCompetencies)
                        .ThenInclude(tc => tc.Competency)
                .FirstOrDefault(w => w.Id == workId);
        }

        public void UpdateWorkAndTasks(WrittenWork work, List<WrittenWorkTask> generatedTasks, string newTitle, double maxPoints, string type, bool hasGroups, DateTime? dateWritten, DateTime? dateEntered)
        {
            var trackedWork = _dbContext.WrittenWorks.Include(w => w.Tasks).FirstOrDefault(w => w.Id == work.Id);
            if (trackedWork == null) return;

            foreach (var oldTask in trackedWork.Tasks.ToList())
            {
                string oldGrp = string.IsNullOrEmpty(oldTask.GroupName) ? "A" : oldTask.GroupName;
                
                var match = generatedTasks.FirstOrDefault(t => 
                    (string.IsNullOrEmpty(t.GroupName) ? "A" : t.GroupName) == oldGrp && 
                    t.TaskNumber == oldTask.TaskNumber);

                if (match != null)
                {
                    oldTask.MaxPointsLevel1 = match.MaxPointsLevel1; 
                    oldTask.MaxPointsLevel2 = match.MaxPointsLevel2; 
                    oldTask.MaxPointsLevel3 = match.MaxPointsLevel3;
                    oldTask.GroupName = match.GroupName; 
                    generatedTasks.Remove(match); 
                }
                else 
                {
                    _dbContext.WrittenWorkTasks.Remove(oldTask); 
                }
            }
            
            foreach (var newTask in generatedTasks) 
            {
                trackedWork.Tasks.Add(newTask);
            }
            
            trackedWork.Title = newTitle; trackedWork.MaxFinalPoints = maxPoints; trackedWork.WorkType = type; trackedWork.HasGroups = hasGroups; trackedWork.DateWritten = dateWritten; trackedWork.DateEntered = dateEntered;

            var allTaskIds = trackedWork.Tasks.Where(t => t.Id != 0).Select(t => t.Id).ToList();
            if (allTaskIds.Any())
            {
                var allScores = _dbContext.StudentTaskScores.Where(s => allTaskIds.Contains(s.WrittenWorkTaskId)).ToList();
                foreach(var t in trackedWork.Tasks.Where(t => t.Id != 0))
                {
                    var tScores = allScores.Where(s => s.WrittenWorkTaskId == t.Id).ToList();
                    foreach(var s in tScores)
                    {
                        if (t.MaxPointsLevel1 == 0 || t.MaxPointsLevel1 == null) { s.PointsLevel1 = null; s.RetakePointsLevel1 = null; }
                        if (t.MaxPointsLevel2 == 0 || t.MaxPointsLevel2 == null) { s.PointsLevel2 = null; s.RetakePointsLevel2 = null; }
                        if (t.MaxPointsLevel3 == 0 || t.MaxPointsLevel3 == null) { s.PointsLevel3 = null; s.RetakePointsLevel3 = null; }
                    }
                }
            }

            _dbContext.SaveChanges();
        }

        public void DeleteWork(WrittenWork work)
        {
            var tracked = _dbContext.WrittenWorks.Find(work.Id);
            if (tracked != null) { _dbContext.WrittenWorks.Remove(tracked); _dbContext.SaveChanges(); }
        }

        public Student? GetStudentById(int studentId)
        {
            _dbContext.ChangeTracker.Clear();
            return _dbContext.Students.Include(s => s.SchoolClass).FirstOrDefault(s => s.Id == studentId);
        }

        public (List<StudentWorkViewModel> WorksList, double Average) GetStudentWorksAndRecalculateAverage(Student dbStudent)
        {
            var classWorks = _dbContext.WrittenWorks.Include(w => w.Tasks).Where(w => w.SchoolClassId == dbStudent.SchoolClassId && (!w.IsIndividual || w.IndividualStudentId == dbStudent.Id)).ToList();
            var studentScores = _dbContext.StudentTaskScores.Where(s => s.StudentId == dbStudent.Id).ToList();
            var studentRecords = _dbContext.StudentWorkRecords.Where(r => r.StudentId == dbStudent.Id).ToList();
            var worksList = new List<StudentWorkViewModel>();
            double totalEarnedP = 0, totalPossibleM = 0;

            foreach (var work in classWorks)
            {
                var workScores = studentScores.Where(s => work.Tasks.Any(t => t.Id == s.WrittenWorkTaskId)).ToList();
                var workRecord = studentRecords.FirstOrDefault(r => r.WrittenWorkId == work.Id);
                
                bool hasBase = workScores.Any(s => s.PointsLevel1.HasValue || s.PointsLevel2.HasValue || s.PointsLevel3.HasValue);
                bool hasRetake = workScores.Any(s => s.RetakePointsLevel1.HasValue || s.RetakePointsLevel2.HasValue || s.RetakePointsLevel3.HasValue);

                string scoreText = "Brak ocen", groupText = "-"; 
                bool useRetake = false;
                
                if (workRecord != null && workRecord.IsAbsent) 
                {
                    scoreText = "NB"; 
                }
                else 
                {
                    // NOWOŚĆ: Filtrowanie zadań po przypisanej grupie ucznia (A, B, itd.)
                    var baseTasks = work.Tasks;
                    var retakeTasks = work.Tasks;

                    if (work.HasGroups && workRecord != null)
                    {
                        if (!string.IsNullOrEmpty(workRecord.Group))
                            baseTasks = work.Tasks.Where(t => t.GroupName == workRecord.Group).ToList();
                        
                        if (!string.IsNullOrEmpty(workRecord.RetakeGroup))
                            retakeTasks = work.Tasks.Where(t => t.GroupName == workRecord.RetakeGroup).ToList();
                        else if (!string.IsNullOrEmpty(workRecord.Group))
                            retakeTasks = work.Tasks.Where(t => t.GroupName == workRecord.Group).ToList();
                    }

                    // Obliczenia używają teraz przefiltrowanej liczby zadań!
                    double baseSum = (hasBase || hasRetake) ? GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, baseTasks, workScores, false) : 0;
                    double retakeSum = (hasBase || hasRetake) ? GradeCalculator.CalculateWorkScore(work.MaxFinalPoints, retakeTasks, workScores, true) : 0;
                    
                    useRetake = workRecord != null && workRecord.IsRetakeActive && hasRetake && retakeSum > baseSum;

                    if (useRetake) { scoreText = $"{retakeSum:0} / {work.MaxFinalPoints:0} pkt (popr.)"; totalEarnedP += retakeSum; totalPossibleM += work.MaxFinalPoints; }
                    else if (hasBase) { scoreText = $"{baseSum:0} / {work.MaxFinalPoints:0} pkt"; totalEarnedP += baseSum; totalPossibleM += work.MaxFinalPoints; }
                }

                if (workRecord != null) groupText = (useRetake && !string.IsNullOrWhiteSpace(workRecord.RetakeGroup)) ? workRecord.RetakeGroup : (!string.IsNullOrWhiteSpace(workRecord.Group) ? workRecord.Group : "-");

                bool isRetakeDone = workRecord != null && workRecord.IsRetakeActive && hasRetake;
                DateTime? baseDate = workRecord?.CustomDateEntered ?? work.DateEntered;
                DateTime? defaultDeadline = baseDate.HasValue ? SchoolCalendarService.AddWorkingDays(baseDate.Value, 10) : null;
                string deadlineStr = isRetakeDone ? "Poprawiono" : (workRecord?.RetakeDeadline ?? defaultDeadline)?.ToString("dd.MM.yyyy") ?? "-";

                worksList.Add(new StudentWorkViewModel { WorkId = work.Id, WorkType = work.WorkType, WorkTitle = work.Title, DeadlineDisplay = deadlineStr, ScoreDisplay = scoreText, GroupDisplay = groupText });
            }

            double average = totalPossibleM > 0 ? Math.Round((totalEarnedP / totalPossibleM) * 100, 0, MidpointRounding.AwayFromZero) : 0;
            if (dbStudent.AveragePercentage != average) 
            { 
                var tracked = _dbContext.Students.Find(dbStudent.Id);
                if(tracked != null) { tracked.AveragePercentage = average; _dbContext.SaveChanges(); }
            }

            return (worksList, average);
        }

        public WrittenWork AddIndividualWork(int studentId, int classId, string title, string type, double maxPoints, DateTime? written, DateTime? entered, List<WrittenWorkTask> tasks)
        {
            var newWork = new WrittenWork { Title = title, WorkType = type, MaxFinalPoints = maxPoints, DateWritten = written, DateEntered = entered, SchoolClassId = classId, Tasks = tasks, IsIndividual = true, IndividualStudentId = studentId };
            _dbContext.WrittenWorks.Add(newWork); _dbContext.SaveChanges(); return newWork;
        }

        public void SaveActivityScore(int studentId, WrittenWork work)
        {
            _dbContext.StudentWorkRecords.Add(new StudentWorkRecord { StudentId = studentId, WrittenWorkId = work.Id, CustomDateWritten = work.DateWritten, CustomDateEntered = work.DateEntered ?? DateTime.Today });
            _dbContext.StudentTaskScores.Add(new StudentTaskScore { StudentId = studentId, WrittenWorkTaskId = work.Tasks.First().Id, PointsLevel3 = work.MaxFinalPoints });
            _dbContext.SaveChanges();
        }

        public List<StudentTaskScore> GetStudentScores(int studentId) => _dbContext.StudentTaskScores.Where(s => s.StudentId == studentId).ToList();
        
        public StudentWorkRecord? GetWorkRecord(int studentId, int workId) => _dbContext.StudentWorkRecords.FirstOrDefault(r => r.StudentId == studentId && r.WrittenWorkId == workId);

        /// <summary>
        /// Pobiera ostatnio użyte daty poprawy (napisania i wpisania) dla danej pracy pisemnej z bazy danych.
        /// </summary>
        public (DateTime? writtenDate, DateTime? enteredDate) GetLastUsedRetakeDatesForWork(int workId)
        {
            var record = _dbContext.StudentWorkRecords
                .Where(r => r.WrittenWorkId == workId && (r.RetakeDateWritten != null || r.RetakeDateEntered != null))
                .OrderByDescending(r => r.Id)
                .Select(r => new { r.RetakeDateWritten, r.RetakeDateEntered })
                .FirstOrDefault();

            return (record?.RetakeDateWritten, record?.RetakeDateEntered);
        }

        public void SaveStudentWorkRecordAndScores(StudentWorkRecord updatedRecord, List<StudentTaskScore> generatedScores, bool isRetakeActive)
        {
            var existingRecord = _dbContext.StudentWorkRecords.FirstOrDefault(r => r.StudentId == updatedRecord.StudentId && r.WrittenWorkId == updatedRecord.WrittenWorkId);
            if (existingRecord == null) _dbContext.StudentWorkRecords.Add(updatedRecord);
            else
            {
                existingRecord.Group = updatedRecord.Group; existingRecord.CustomDateWritten = updatedRecord.CustomDateWritten; existingRecord.CustomDateEntered = updatedRecord.CustomDateEntered;
                existingRecord.IsAbsent = updatedRecord.IsAbsent; existingRecord.RetakeGroup = updatedRecord.RetakeGroup; existingRecord.IsRetakeActive = updatedRecord.IsRetakeActive;
                existingRecord.RetakeDeadline = updatedRecord.RetakeDeadline; existingRecord.RetakeDateWritten = updatedRecord.RetakeDateWritten; existingRecord.RetakeDateEntered = updatedRecord.RetakeDateEntered;
            }

            foreach (var score in generatedScores)
            {
                var existingScore = _dbContext.StudentTaskScores.FirstOrDefault(s => s.StudentId == score.StudentId && s.WrittenWorkTaskId == score.WrittenWorkTaskId);
                if (existingScore == null) _dbContext.StudentTaskScores.Add(score);
                else
                {
                    if (score.PointsLevel1 != null || score.PointsLevel2 != null || score.PointsLevel3 != null)
                    {
                        existingScore.PointsLevel1 = score.PointsLevel1; existingScore.PointsLevel2 = score.PointsLevel2; existingScore.PointsLevel3 = score.PointsLevel3;
                    }
                    if (isRetakeActive)
                    {
                        existingScore.RetakePointsLevel1 = score.RetakePointsLevel1; existingScore.RetakePointsLevel2 = score.RetakePointsLevel2; existingScore.RetakePointsLevel3 = score.RetakePointsLevel3;
                    }
                    else
                    {
                        existingScore.RetakePointsLevel1 = null; existingScore.RetakePointsLevel2 = null; existingScore.RetakePointsLevel3 = null;
                    }
                }
            }
            _dbContext.SaveChanges();
        }
        // NOWOŚĆ: Masowe przesuwanie terminów popraw
        public int ShiftRetakeDeadlines(int workId, int classId, int days)
        {
            var work = _dbContext.WrittenWorks.Find(workId);
            if (work == null) return 0;

            var students = _dbContext.Students.Where(s => s.SchoolClassId == classId).ToList();
            var records = _dbContext.StudentWorkRecords.Where(r => r.WrittenWorkId == workId).ToList();
            int updatedCount = 0;

            foreach (var student in students)
            {
                var record = records.FirstOrDefault(r => r.StudentId == student.Id);
                
                // Odczytujemy bazową datę wpisania (indywidualną lub globalną)
                DateTime? baseEntered = record?.CustomDateEntered ?? work.DateEntered;
                if (!baseEntered.HasValue) continue; // Jeśli ocena nie została jeszcze w ogóle wpisana, nie ma z czego liczyć terminu

                // Jeśli uczeń nie ma jeszcze rekordu, tworzymy go, by móc wymusić nową datę
                if (record == null)
                {
                    record = new StudentWorkRecord { StudentId = student.Id, WrittenWorkId = workId };
                    _dbContext.StudentWorkRecords.Add(record);
                }

                // Pobieramy obecny termin poprawy (z bazy) lub wyliczamy domyślne 10 dni roboczych
                DateTime currentDeadline = record.RetakeDeadline ?? SchoolCalendarService.AddWorkingDays(baseEntered.Value, 10);
                
                // Nadpisujemy nową datę do bazy danych, przesuwając o dni robocze
                record.RetakeDeadline = SchoolCalendarService.AddWorkingDays(currentDeadline, days);
                updatedCount++;
            }
            
            _dbContext.SaveChanges();
            return updatedCount;
        }

        // --- ZARZĄDZANIE KALENDARZEM DNI WOLNYCH I NIEROBOCZYCH ---

        public List<NonWorkingDayRule> GetAllCalendarRules()
        {
            _dbContext.ChangeTracker.Clear();
            return _dbContext.NonWorkingDayRules.ToList();
        }

        public void AddCalendarRule(NonWorkingDayRule rule)
        {
            _dbContext.NonWorkingDayRules.Add(rule);
            _dbContext.SaveChanges();
            SchoolCalendarService.InvalidateCache();
        }

        public void DeleteCalendarRule(int ruleId)
        {
            var rule = _dbContext.NonWorkingDayRules.Find(ruleId);
            if (rule != null)
            {
                _dbContext.NonWorkingDayRules.Remove(rule);
                _dbContext.SaveChanges();
                SchoolCalendarService.InvalidateCache();
            }
        }

        public void SetWeeklyNonWorkingDay(DayOfWeek dow, bool isNonWorking)
        {
            var existing = _dbContext.NonWorkingDayRules.FirstOrDefault(r => r.RuleType == NonWorkingDayType.WeeklyDay && r.DayOfWeek == dow);
            if (isNonWorking && existing == null)
            {
                _dbContext.NonWorkingDayRules.Add(new NonWorkingDayRule
                {
                    RuleType = NonWorkingDayType.WeeklyDay,
                    DayOfWeek = dow,
                    Name = $"Wolny każdy {SchoolCalendarService.GetPolishDayName(dow).ToLower()}"
                });
                _dbContext.SaveChanges();
                SchoolCalendarService.InvalidateCache();
            }
            else if (!isNonWorking && existing != null)
            {
                _dbContext.NonWorkingDayRules.Remove(existing);
                _dbContext.SaveChanges();
                SchoolCalendarService.InvalidateCache();
            }
        }

        public int SeedStandardPolishHolidays()
        {
            var oldHoliday = _dbContext.NonWorkingDayRules.FirstOrDefault(r => r.RuleType == NonWorkingDayType.RecurringYearly && r.Month == 8 && r.Day == 15);
            if (oldHoliday != null)
            {
                _dbContext.NonWorkingDayRules.Remove(oldHoliday);
            }

            var existingHolidays = _dbContext.NonWorkingDayRules.Where(r => r.RuleType == NonWorkingDayType.RecurringYearly).ToList();
            var stdHolidays = SchoolCalendarService.GetStandardPolishHolidays();
            int addedCount = 0;

            foreach (var h in stdHolidays)
            {
                if (!existingHolidays.Any(e => e.Month == h.Month && e.Day == h.Day))
                {
                    _dbContext.NonWorkingDayRules.Add(h);
                    addedCount++;
                }
            }

            if (addedCount > 0 || oldHoliday != null)
            {
                _dbContext.SaveChanges();
                SchoolCalendarService.InvalidateCache();
            }
            return addedCount;
        }
    }
    
}