using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace GradebookApp
{
    public class SchoolClass
    {
        public int Id { get; set; } 
        public string Name { get; set; } = string.Empty; 
        public List<Student> Students { get; set; } = new List<Student>();
        public List<WrittenWork> WrittenWorks { get; set; } = new List<WrittenWork>();
    }

    public class Student : INotifyPropertyChanged
    {
        public int Id { get; set; }
        
        private int _journalNumber;
        public int JournalNumber { get => _journalNumber; set { _journalNumber = value; OnPropertyChanged(); } }

        private string _firstName = string.Empty;
        public string FirstName { get => _firstName; set { _firstName = value; OnPropertyChanged(); OnPropertyChanged(nameof(FullName)); } }

        private string _lastName = string.Empty;
        public string LastName { get => _lastName; set { _lastName = value; OnPropertyChanged(); OnPropertyChanged(nameof(FullName)); } }

        public string FullName => $"{FirstName} {LastName}";

        private double _averagePercentage;
        public double AveragePercentage { get => _averagePercentage; set { _averagePercentage = value; OnPropertyChanged(); } }

        public int SchoolClassId { get; set; }
        public SchoolClass SchoolClass { get; set; } = null!;
        public List<WrittenWork> WrittenWorks { get; set; } = new List<WrittenWork>();

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class WrittenWork
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty; 
        public string WorkType { get; set; } = string.Empty; 
        public double MaxFinalPoints { get; set; }
        public DateTime? DateWritten { get; set; } 
        public DateTime? DateEntered { get; set; } 

        public bool IsIndividual { get; set; } 
        public int? IndividualStudentId { get; set; }

        public bool HasGroups { get; set; }

        public int SchoolClassId { get; set; }
        public SchoolClass SchoolClass { get; set; } = null!;

        public List<Student> Students { get; set; } = new List<Student>();
        public List<WrittenWorkTask> Tasks { get; set; } = new List<WrittenWorkTask>(); 
    }

    public class WrittenWorkTask
    {
        public int Id { get; set; }
        public int TaskNumber { get; set; } 
        public double? MaxPointsLevel1 { get; set; }
        public double? MaxPointsLevel2 { get; set; }
        public double? MaxPointsLevel3 { get; set; }

        public string? GroupName { get; set; }

        public int WrittenWorkId { get; set; }
        public WrittenWork WrittenWork { get; set; } = null!;

        public List<WrittenWorkTaskCompetency> TaskCompetencies { get; set; } = new List<WrittenWorkTaskCompetency>();
    }

    public class StudentWorkRecord
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;
        public int WrittenWorkId { get; set; }
        public WrittenWork WrittenWork { get; set; } = null!;
        
        public bool IsAbsent { get; set; }
        
        public string? Group { get; set; } 
        public DateTime? CustomDateWritten { get; set; }
        public DateTime? CustomDateEntered { get; set; }
        
        public bool IsRetakeActive { get; set; }
        public string? RetakeGroup { get; set; } 
        public DateTime? RetakeDeadline { get; set; }
        public DateTime? RetakeDateWritten { get; set; }
        public DateTime? RetakeDateEntered { get; set; }
        public bool WantsToRetake { get; set; }
        public string? RequestedSlotDate { get; set; }
        public string? RequestedSlotTime { get; set; }
        public string? RequestedStudentNote { get; set; }
    }

    public class StudentTaskScore
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;
        public int WrittenWorkTaskId { get; set; }
        public WrittenWorkTask WrittenWorkTask { get; set; } = null!;
        
        public double? PointsLevel1 { get; set; }
        public double? PointsLevel2 { get; set; }
        public double? PointsLevel3 { get; set; }
        
        public double? RetakePointsLevel1 { get; set; }
        public double? RetakePointsLevel2 { get; set; }
        public double? RetakePointsLevel3 { get; set; }
    }

    public class PlannedRetake
    {
        public int Id { get; set; }
        public int WrittenWorkId { get; set; }
        public WrittenWork WrittenWork { get; set; } = null!;
        public DateTime Date { get; set; }
        public string Time { get; set; } = string.Empty;
        public List<PlannedRetakeStudent> Attendees { get; set; } = new List<PlannedRetakeStudent>();
    }

    public class PlannedRetakeStudent
    {
        public int Id { get; set; }
        public int PlannedRetakeId { get; set; }
        public PlannedRetake PlannedRetake { get; set; } = null!;
        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;
    }

    // Nowe klasy Szablonów:
    public class WorkTemplate
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string WorkType { get; set; } = string.Empty;
        public double MaxFinalPoints { get; set; }
        public bool HasGroups { get; set; }
        public List<WorkTemplateTask> Tasks { get; set; } = new List<WorkTemplateTask>();
    }

    public class WorkTemplateTask
    {
        public int Id { get; set; }
        public int TaskNumber { get; set; }
        public double? MaxPointsLevel1 { get; set; }
        public double? MaxPointsLevel2 { get; set; }
        public double? MaxPointsLevel3 { get; set; }
        public string? GroupName { get; set; }
        
        public int WorkTemplateId { get; set; }
        public WorkTemplate WorkTemplate { get; set; } = null!;

        public List<WorkTemplateTaskCompetency> TaskCompetencies { get; set; } = new List<WorkTemplateTaskCompetency>();
    }

    // Ten model reprezentuje sztywny plan zajęć w szkole (Godziny i Klasy)
    public class LessonTemplateItem
    {
        public int Id { get; set; }
        public string TimeSlot { get; set; } = string.Empty;
        public DayOfWeek DayOfWeek { get; set; }
        public string ClassName { get; set; } = string.Empty;
    }

    // Ten model przechowuje to, co faktycznie zrealizowano danego konkretnego dnia
    public class LessonScheduleItem
    {
        public int Id { get; set; }
        public string TimeSlot { get; set; } = string.Empty;
        public DateTime Date { get; set; } // Zmieniono na konkretną datę!
        public string Material { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }

    public class CurriculumNode
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int? Hours { get; set; }
        public int Level { get; set; } // 0 = Dział, 1 = Rozdział, 2 = Temat
        public int? ParentId { get; set; }
        public int OrderIndex { get; set; }
        public bool IsExpanded { get; set; } = true;
        
        // NOWE: Ścieżki do plików PDF (Mogą być puste, stąd znak zapytania)
        public string? TasksPdfPath { get; set; }
        public string? AnswersPdfPath { get; set; }
        public string? QuizzesPdfPath { get; set; }

        public List<TopicFile> Files { get; set; } = new List<TopicFile>();
    }

    public class TopicFile
    {
        public int Id { get; set; }
        public int CurriculumNodeId { get; set; }
        public CurriculumNode CurriculumNode { get; set; } = null!;
        public string FileType { get; set; } = string.Empty; // "Task", "Answer", "Quiz"
        public string FileName { get; set; } = string.Empty; // Oryginalna nazwa widoczna dla Ciebie
        public string FilePath { get; set; } = string.Empty; // Ścieżka na dysku
    }

    public enum NonWorkingDayType
    {
        SingleDay = 0,          // Konkretna data (np. 14.10.2026)
        RecurringYearly = 1,    // Co roku ten sam dzień i miesiąc (np. 11 listopada)
        WeeklyDay = 2,          // Stały dzień tygodnia (np. każdy piątek)
        DateRange = 3,          // Zakres dat (np. ferie zimowe w konkretnym roku)
        RecurringDateRange = 4  // Zakres powtarzający się co roku (np. przerwa świąteczna 23.12 - 01.01)
    }

    public class NonWorkingDayRule
    {
        public int Id { get; set; }
        public NonWorkingDayType RuleType { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int? Month { get; set; }
        public int? Day { get; set; }
        public int? EndMonth { get; set; }
        public int? EndDay { get; set; }
        public DayOfWeek? DayOfWeek { get; set; }
    }

    public class AppDbContext : DbContext
    {
        public DbSet<SchoolClass> Classes { get; set; }
        public DbSet<Student> Students { get; set; }
        public DbSet<WrittenWork> WrittenWorks { get; set; }
        public DbSet<WrittenWorkTask> WrittenWorkTasks { get; set; }
        public DbSet<StudentTaskScore> StudentTaskScores { get; set; }
        public DbSet<StudentWorkRecord> StudentWorkRecords { get; set; } 
        public DbSet<PlannedRetake> PlannedRetakes { get; set; }
        public DbSet<PlannedRetakeStudent> PlannedRetakeStudents { get; set; }
        
        public DbSet<WorkTemplate> WorkTemplates { get; set; }
        public DbSet<WorkTemplateTask> WorkTemplateTasks { get; set; }
        public DbSet<LessonTemplateItem> LessonTemplateItems { get; set; }
        public DbSet<LessonScheduleItem> LessonScheduleItems { get; set; }
        public DbSet<CurriculumNode> CurriculumNodes { get; set; }
        public DbSet<TopicFile> TopicFiles { get; set; }
        public DbSet<NonWorkingDayRule> NonWorkingDayRules { get; set; }

        // Moduł "Kartografia Wiedzy / Atlas" (Etap 1)
        public DbSet<UnitRegion> UnitRegions { get; set; }
        public DbSet<ChapterZone> ChapterZones { get; set; }
        public DbSet<TopicOutpost> TopicOutposts { get; set; }
        public DbSet<Competency> Competencies { get; set; }
        public DbSet<WrittenWorkTaskCompetency> WrittenWorkTaskCompetencies { get; set; }
        public DbSet<WorkTemplateTaskCompetency> WorkTemplateTaskCompetencies { get; set; }
        public DbSet<PdfMaterial> PdfMaterials { get; set; }
        public DbSet<Mission> Missions { get; set; }
        public DbSet<MissionTask> MissionTasks { get; set; }
        public DbSet<StudentCompetencyState> StudentCompetencyStates { get; set; }
        public DbSet<StudentTaskAttempt> StudentTaskAttempts { get; set; }
        public DbSet<ClassRankingSettings> ClassRankingSettings { get; set; }
        public DbSet<StudentRankingSettings> StudentRankingSettings { get; set; }
        public DbSet<WeeklyProgressSnapshot> WeeklyProgressSnapshots { get; set; }

        // Moduł "Kartografia Wiedzy / Atlas" (Etap 2: Pamięć, Margines, Rekonesans, Anty-AI v2)
        public DbSet<StudentPathOverride> StudentPathOverrides { get; set; }
        public DbSet<StudentEmber> StudentEmbers { get; set; }
        public DbSet<StudentErrorTrap> StudentErrorTraps { get; set; }
        public DbSet<PdfMarginPin> PdfMarginPins { get; set; }
        public DbSet<RetakeRecon> RetakeRecons { get; set; }
        public DbSet<StudentTelemetryFlag> StudentTelemetryFlags { get; set; }

        // Moduł "Kartografia Wiedzy / Atlas" (Etap 3: Arena Bossa, Ekspedycja Klasowa Co-op)
        public DbSet<ArenaSession> ArenaSessions { get; set; }
        public DbSet<ClassExpedition> ClassExpeditions { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // UnitRegion (Dział / Region)
            modelBuilder.Entity<UnitRegion>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.SchoolClassId, x.OrderIndex });
                e.HasOne(x => x.SchoolClass)
                    .WithMany()
                    .HasForeignKey(x => x.SchoolClassId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.CurriculumNode)
                    .WithMany()
                    .HasForeignKey(x => x.CurriculumNodeId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.SummaryWrittenWork)
                    .WithMany()
                    .HasForeignKey(x => x.SummaryWrittenWorkId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // ChapterZone (Rozdział / Strefa)
            modelBuilder.Entity<ChapterZone>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.UnitRegionId, x.OrderIndex });
                e.HasOne(x => x.UnitRegion)
                    .WithMany(u => u.ChapterZones)
                    .HasForeignKey(x => x.UnitRegionId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.CurriculumNode)
                    .WithMany()
                    .HasForeignKey(x => x.CurriculumNodeId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // TopicOutpost (Temat / Posterunek)
            modelBuilder.Entity<TopicOutpost>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.ChapterZoneId, x.OrderIndex });
                e.HasOne(x => x.ChapterZone)
                    .WithMany(c => c.TopicOutposts)
                    .HasForeignKey(x => x.ChapterZoneId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.CurriculumNode)
                    .WithMany()
                    .HasForeignKey(x => x.CurriculumNodeId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Competency (wspólny klucz łączący prace pisemne, materiały/misje i postęp ucznia)
            modelBuilder.Entity<Competency>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.Code).IsUnique();
                e.HasIndex(x => new { x.TopicOutpostId, x.DifficultyLevel });
                e.HasOne(x => x.TopicOutpost)
                    .WithMany(t => t.Competencies)
                    .HasForeignKey(x => x.TopicOutpostId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Relacja M:N: WrittenWorkTask <-> Competency
            modelBuilder.Entity<WrittenWorkTaskCompetency>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.WrittenWorkTaskId, x.CompetencyId }).IsUnique();
                e.HasOne(x => x.WrittenWorkTask)
                    .WithMany(t => t.TaskCompetencies)
                    .HasForeignKey(x => x.WrittenWorkTaskId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Competency)
                    .WithMany(c => c.WrittenWorkTasks)
                    .HasForeignKey(x => x.CompetencyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Relacja M:N: WorkTemplateTask <-> Competency
            modelBuilder.Entity<WorkTemplateTaskCompetency>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.WorkTemplateTaskId, x.CompetencyId }).IsUnique();
                e.HasOne(x => x.WorkTemplateTask)
                    .WithMany(t => t.TaskCompetencies)
                    .HasForeignKey(x => x.WorkTemplateTaskId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Competency)
                    .WithMany(c => c.WorkTemplateTasks)
                    .HasForeignKey(x => x.CompetencyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // PdfMaterial
            modelBuilder.Entity<PdfMaterial>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.SchoolClassId, x.UnitRegionId });
                e.HasOne(x => x.UnitRegion)
                    .WithMany(u => u.PdfMaterials)
                    .HasForeignKey(x => x.UnitRegionId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.ChapterZone)
                    .WithMany(c => c.PdfMaterials)
                    .HasForeignKey(x => x.ChapterZoneId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.TopicOutpost)
                    .WithMany(t => t.PdfMaterials)
                    .HasForeignKey(x => x.TopicOutpostId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.Competency)
                    .WithMany(c => c.PdfMaterials)
                    .HasForeignKey(x => x.CompetencyId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.SchoolClass)
                    .WithMany()
                    .HasForeignKey(x => x.SchoolClassId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.TopicFile)
                    .WithMany()
                    .HasForeignKey(x => x.TopicFileId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Mission (Typ A / B / C)
            modelBuilder.Entity<Mission>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.TopicOutpostId, x.OrderIndex });
                e.HasIndex(x => new { x.CompetencyId, x.DifficultyLevel });
                e.HasOne(x => x.TopicOutpost)
                    .WithMany(t => t.Missions)
                    .HasForeignKey(x => x.TopicOutpostId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Competency)
                    .WithMany(c => c.Missions)
                    .HasForeignKey(x => x.CompetencyId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.PdfMaterial)
                    .WithMany(p => p.Missions)
                    .HasForeignKey(x => x.PdfMaterialId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // MissionTask (+ 3-poziomowa Latarnia)
            modelBuilder.Entity<MissionTask>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.MissionId, x.OrderIndex });
                e.HasOne(x => x.Mission)
                    .WithMany(m => m.Tasks)
                    .HasForeignKey(x => x.MissionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // StudentCompetencyState
            modelBuilder.Entity<StudentCompetencyState>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.CompetencyId }).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.NextReviewAt });
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Competency)
                    .WithMany(c => c.StudentStates)
                    .HasForeignKey(x => x.CompetencyId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // StudentTaskAttempt
            modelBuilder.Entity<StudentTaskAttempt>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.MissionId, x.AttemptedAt });
                e.HasIndex(x => x.TriggeredErrorTag);
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Mission)
                    .WithMany()
                    .HasForeignKey(x => x.MissionId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.MissionTask)
                    .WithMany(t => t.Attempts)
                    .HasForeignKey(x => x.MissionTaskId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ClassRankingSettings (polityka RODO per klasa)
            modelBuilder.Entity<ClassRankingSettings>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.SchoolClassId).IsUnique();
                e.HasOne(x => x.SchoolClass)
                    .WithMany()
                    .HasForeignKey(x => x.SchoolClassId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // StudentRankingSettings (wybór 1 z 3 wariantów RODO per uczeń)
            modelBuilder.Entity<StudentRankingSettings>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.StudentId).IsUnique();
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // WeeklyProgressSnapshot
            modelBuilder.Entity<WeeklyProgressSnapshot>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.WeekStartDate }).IsUnique();
                e.HasIndex(x => new { x.SchoolClassId, x.WeekStartDate });
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.SchoolClass)
                    .WithMany()
                    .HasForeignKey(x => x.SchoolClassId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Etap 2: StudentPathOverride (wyjątki liniowej kolejności per uczeń)
            modelBuilder.Entity<StudentPathOverride>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.UnitRegionId, x.ChapterZoneId });
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.UnitRegion)
                    .WithMany()
                    .HasForeignKey(x => x.UnitRegionId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.ChapterZone)
                    .WithMany()
                    .HasForeignKey(x => x.ChapterZoneId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Etap 2: StudentEmber (Niepękający Żar)
            modelBuilder.Entity<StudentEmber>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.StudentId).IsUnique();
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Etap 2: StudentErrorTrap (Bestiariusz pomyłek)
            modelBuilder.Entity<StudentErrorTrap>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.ErrorTag }).IsUnique();
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Competency)
                    .WithMany()
                    .HasForeignKey(x => x.CompetencyId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Etap 2: PdfMarginPin (Margines — anonimowe pinezki na PDF)
            modelBuilder.Entity<PdfMarginPin>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.PdfMaterialId, x.PageNumber });
                e.HasIndex(x => new { x.PdfMaterialId, x.StudentAnonHash, x.PageNumber });
                e.HasOne(x => x.PdfMaterial)
                    .WithMany()
                    .HasForeignKey(x => x.PdfMaterialId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.SchoolClass)
                    .WithMany()
                    .HasForeignKey(x => x.SchoolClassId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Etap 2: RetakeRecon (Rekonesans Poprawkowy / Operacja Powrót)
            modelBuilder.Entity<RetakeRecon>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.WrittenWorkId }).IsUnique();
                e.HasIndex(x => x.Status);
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.WrittenWork)
                    .WithMany()
                    .HasForeignKey(x => x.WrittenWorkId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // Etap 2: StudentTelemetryFlag (cicha telemetria Anty-AI — wyłącznie dla nauczyciela)
            modelBuilder.Entity<StudentTelemetryFlag>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.IsReviewedByTeacher, x.DetectedAt });
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Mission)
                    .WithMany()
                    .HasForeignKey(x => x.MissionId)
                    .OnDelete(DeleteBehavior.SetNull);
                e.HasOne(x => x.WrittenWork)
                    .WithMany()
                    .HasForeignKey(x => x.WrittenWorkId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Etap 3: ArenaSession (Arena Bossa / Raport Kartografa)
            modelBuilder.Entity<ArenaSession>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.StudentId, x.UnitRegionId, x.CompletedAt });
                e.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.UnitRegion)
                    .WithMany()
                    .HasForeignKey(x => x.UnitRegionId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.ChapterZone)
                    .WithMany()
                    .HasForeignKey(x => x.ChapterZoneId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Etap 3: ClassExpedition (Wspólna Mgła i Ekspedycja Klasowa Co-op)
            modelBuilder.Entity<ClassExpedition>(e =>
            {
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => new { x.SchoolClassId, x.UnitRegionId }).IsUnique();
                e.HasOne(x => x.SchoolClass)
                    .WithMany()
                    .HasForeignKey(x => x.SchoolClassId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.UnitRegion)
                    .WithMany()
                    .HasForeignKey(x => x.UnitRegionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseSqlite("Data Source=gradebook.db")
                          // Wyciszenie błędu PendingModelChangesWarning pozwalające na użycie ręcznego SQL-a zamiast oficjalnych migracji EF
                          .ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning))
                          .LogTo(message => System.Diagnostics.Debug.WriteLine(message), Microsoft.Extensions.Logging.LogLevel.Information);
        }
    }

    public static class GradeCalculator
    {
        public static double CalculateWorkScore(double M, IEnumerable<WrittenWorkTask> tasks, IEnumerable<StudentTaskScore> scores, bool isRetake)
        {
            if (tasks == null || !tasks.Any() || M <= 0) return 0;

            double alpha1 = 0.54;
            double alpha2 = 0.9;
            
            int n = tasks.Count(); 
            double sumQ1 = 0, sumQ2 = 0, sumQ3 = 0;

            foreach (var task in tasks)
            {
                var score = scores.FirstOrDefault(s => s.WrittenWorkTaskId == task.Id);
                
                double p1 = isRetake ? (score?.RetakePointsLevel1 ?? 0) : (score?.PointsLevel1 ?? 0);
                double p2 = isRetake ? (score?.RetakePointsLevel2 ?? 0) : (score?.PointsLevel2 ?? 0);
                double p3 = isRetake ? (score?.RetakePointsLevel3 ?? 0) : (score?.PointsLevel3 ?? 0);

                double P1 = task.MaxPointsLevel1 ?? 0;
                double P2 = task.MaxPointsLevel2 ?? 0;
                double P3 = task.MaxPointsLevel3 ?? 0;

                sumQ1 += (P1 > 0) ? (p1 / P1) : 0;
                sumQ2 += (P2 > 0) ? (p2 / P2) : 0;
                sumQ3 += (P3 > 0) ? (p3 / P3) : 0;
            }

            double r1 = sumQ1 / n;
            double r2 = sumQ2 / n;
            double r3 = sumQ3 / n;

            return Math.Round(M * (alpha1 * r1 + alpha2 * r2 + r3), 0, MidpointRounding.AwayFromZero);
        }
    }
}