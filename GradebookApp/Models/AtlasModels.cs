using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace GradebookApp
{
    // =========================================================================
    // 1. WSPÓLNE ENUMY MODUŁU "KARTOGRAFIA WIEDZY / ATLAS"
    //    Kody liczbowe są w 100% identyczne z supabase_atlas_schema.sql i atlas-types.ts
    // =========================================================================

    public enum DifficultyLevel
    {
        Level1 = 1, // Poziom I (Podstawowy)
        Level2 = 2, // Poziom II (Średni / Standardowy)
        Level3 = 3  // Poziom III (Rozszerzony / Mistrzowski)
    }

    public enum MissionType
    {
        TypeA_Material = 1,            // Praca z fragmentem PDF + pytania sprawdzające zrozumienie
        TypeB_NotebookCheckpoints = 2, // Zadania w zeszycie + checkpointy pośrednie i końcowe
        TypeC_Interactive = 3          // Zadania interaktywne w aplikacji
    }

    public enum MissionTaskFormat
    {
        ComprehensionQuestion = 1,       // Typ A: pytania sprawdzające zrozumienie fragmentu PDF
        NotebookCheckpoint = 2,          // Typ B: lista kroków kontrolnych (np. Delta -> x1 -> x2) + nr zadania z PDF
        NumericCheckpoint = 3,           // Typ C1: odpowiedź liczbowa / wyrażenie z tolerancją
        StepOrderOrErrorDetection = 4,   // Typ C2: ułożenie kroków w kolejności lub wskazanie błędnej linijki
        MultipleChoiceWithErrorTags = 5  // Typ C3: ABCD z opcjonalnym ErrorTag dla błędnych odpowiedzi (Bestiariusz)
    }

    public enum CompetencyStage
    {
        Unknown = 0,      // 0 - Nieznana
        Exploring = 1,    // 1 - Poznawana
        Practiced = 2,    // 2 - Ćwiczona
        Mastered = 3,     // 3 - Opanowana
        Consolidated = 4, // 4 - Utrwalona
        Expert = 5        // 5 - Mistrzowska
    }

    public enum MedalTier
    {
        None = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3
    }

    public enum RankingPrivacyMode
    {
        PrivateOnly = 0,           // Wariant 1 RODO: brak publicznego rankingu (tylko własny postęp)
        AnonymousAlias = 1,        // Wariant 2 RODO: pseudonim / alias w klasie bez danych osobowych
        ClassLeaderboardOptIn = 2  // Wariant 3 RODO: jawny ranking klasowy za zgodą ucznia
    }

    public enum MarginPinCategory
    {
        Other = 0,          // Inne / ogólna wątpliwość
        Formula = 1,        // Wzór
        StepTransition = 2, // Przejście
        Definition = 3      // Definicja
    }

    public enum RetakeReconStatus
    {
        Active = 0,
        ReadyForRetake = 1,
        Archived = 2
    }

    public enum TelemetryFlagType
    {
        FrequentAppSwitching = 1,
        UnnaturalPace = 2,
        ExamTrainingDiscrepancy = 3,
        MicroCheckFailurePattern = 4
    }

    public enum TelemetryFlagSeverity
    {
        Low = 1,
        Medium = 2,
        High = 3
    }

    public enum ArenaMode
    {
        Training = 1, // Tryb treningowy / przygotowanie
        Trial = 2,    // Próba / sprawdzian próbny
        Mastery = 3   // Mistrzostwo / wyzwanie
    }

    // =========================================================================
    // 2. HIERARCHIA ATLASU: Dział (Region) -> Rozdział (Strefa) -> Temat (Posterunek)
    // =========================================================================

    public class UnitRegion
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int OrderIndex { get; set; }
        public string? IconKey { get; set; }
        public string? ColorHex { get; set; }

        /// <summary>Opcjonalne przypisanie działu do konkretnej klasy (null = szablon globalny).</summary>
        public int? SchoolClassId { get; set; }
        public SchoolClass? SchoolClass { get; set; }

        /// <summary>Opcjonalny pomost do istniejącego węzła Rozkładu Materiału (Level = 0).</summary>
        public int? CurriculumNodeId { get; set; }
        public CurriculumNode? CurriculumNode { get; set; }

        /// <summary>Opcjonalne powiązanie z podsumowującym sprawdzianem działowym.</summary>
        public int? SummaryWrittenWorkId { get; set; }
        public WrittenWork? SummaryWrittenWork { get; set; }

        /// <summary>Data automatycznego zamrożenia stanu działu (np. dzień sprawdzianu).</summary>
        public DateTime? FreezeAtDate { get; set; }

        /// <summary>Jawna/utrwalona flaga zamrożenia działu.</summary>
        public bool IsFrozen { get; set; }

        /// <summary>Mgła Wojny: czy wymuszać liniową kolejność przechodzenia tematów (domyślnie false — brak twardej blokady).</summary>
        public bool EnforceLinearOrder { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<ChapterZone> ChapterZones { get; set; } = new List<ChapterZone>();
        public List<PdfMaterial> PdfMaterials { get; set; } = new List<PdfMaterial>();

        [NotMapped]
        public bool IsEffectivelyFrozen =>
            IsFrozen
            || (FreezeAtDate.HasValue && DateTime.UtcNow >= FreezeAtDate.Value.ToUniversalTime())
            || (SummaryWrittenWork?.DateWritten != null && DateTime.Today > SummaryWrittenWork.DateWritten.Value.Date);
    }

    public class ChapterZone
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int UnitRegionId { get; set; }
        public UnitRegion UnitRegion { get; set; } = null!;

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int OrderIndex { get; set; }

        /// <summary>Opcjonalny pomost do istniejącego węzła Rozkładu Materiału (Level = 1).</summary>
        public int? CurriculumNodeId { get; set; }
        public CurriculumNode? CurriculumNode { get; set; }

        /// <summary>Mgła Wojny: czy wymuszać liniową kolejność w ramach rozdziału (domyślnie false).</summary>
        public bool EnforceLinearOrder { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<TopicOutpost> TopicOutposts { get; set; } = new List<TopicOutpost>();
        public List<PdfMaterial> PdfMaterials { get; set; } = new List<PdfMaterial>();
    }

    public class TopicOutpost
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int ChapterZoneId { get; set; }
        public ChapterZone ChapterZone { get; set; } = null!;

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int OrderIndex { get; set; }
        public int? EstimatedMinutes { get; set; }

        /// <summary>Opcjonalny pomost do istniejącego węzła Rozkładu Materiału (Level = 2).</summary>
        public int? CurriculumNodeId { get; set; }
        public CurriculumNode? CurriculumNode { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<Competency> Competencies { get; set; } = new List<Competency>();
        public List<Mission> Missions { get; set; } = new List<Mission>();
        public List<PdfMaterial> PdfMaterials { get; set; } = new List<PdfMaterial>();
    }

    // =========================================================================
    // 3. KOMPETENCJA (WSPÓLNY KLUCZ) + TABELE ŁĄCZĄCE M:N Z PRACAMI PISEMNYMI
    // =========================================================================

    public class Competency
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        /// <summary>Unikalny kod/tag kompetencji (np. "FK-01-L1").</summary>
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        public int TopicOutpostId { get; set; }
        public TopicOutpost TopicOutpost { get; set; } = null!;

        public DifficultyLevel DifficultyLevel { get; set; } = DifficultyLevel.Level1;
        public bool IsExamPriority { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<WrittenWorkTaskCompetency> WrittenWorkTasks { get; set; } = new List<WrittenWorkTaskCompetency>();
        public List<WorkTemplateTaskCompetency> WorkTemplateTasks { get; set; } = new List<WorkTemplateTaskCompetency>();
        public List<Mission> Missions { get; set; } = new List<Mission>();
        public List<PdfMaterial> PdfMaterials { get; set; } = new List<PdfMaterial>();
        public List<StudentCompetencyState> StudentStates { get; set; } = new List<StudentCompetencyState>();
    }

    /// <summary>Relacja M:N pomiędzy zadaniem z realnej pracy pisemnej a kompetencją.</summary>
    public class WrittenWorkTaskCompetency
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int WrittenWorkTaskId { get; set; }
        public WrittenWorkTask WrittenWorkTask { get; set; } = null!;

        public int CompetencyId { get; set; }
        public Competency Competency { get; set; } = null!;

        /// <summary>Opcjonalne wskazanie poziomu trudności (I–III), na którym zadanie sprawdza tę kompetencję.</summary>
        public DifficultyLevel? DifficultyLevel { get; set; }

        /// <summary>Oznacza główną kompetencję sprawdzaną w zadaniu wielokompetencyjnym.</summary>
        public bool IsPrimary { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Relacja M:N dla szablonów prac pisemnych (automatyczne przenoszenie tagów przy tworzeniu pracy).</summary>
    public class WorkTemplateTaskCompetency
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int WorkTemplateTaskId { get; set; }
        public WorkTemplateTask WorkTemplateTask { get; set; } = null!;

        public int CompetencyId { get; set; }
        public Competency Competency { get; set; } = null!;

        public DifficultyLevel? DifficultyLevel { get; set; }
        public bool IsPrimary { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    // =========================================================================
    // 4. MATERIAŁY PDF, MISJE (TYP A / B / C) I ZADANIA MISJI + LATARNIA
    // =========================================================================

    public class PdfMaterial
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public string Title { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string? LocalFilePath { get; set; }
        public string? CloudStorageUrl { get; set; }
        public int? PageCount { get; set; }

        public int? UnitRegionId { get; set; }
        public UnitRegion? UnitRegion { get; set; }

        public int? ChapterZoneId { get; set; }
        public ChapterZone? ChapterZone { get; set; }

        public int? TopicOutpostId { get; set; }
        public TopicOutpost? TopicOutpost { get; set; }

        public int? CompetencyId { get; set; }
        public Competency? Competency { get; set; }

        /// <summary>Opcjonalne przypisanie materiału do konkretnej klasy (null = dla wszystkich klas).</summary>
        public int? SchoolClassId { get; set; }
        public SchoolClass? SchoolClass { get; set; }

        /// <summary>Opcjonalne powiązanie z istniejącym plikiem z modułu Rozkładu Materiału.</summary>
        public int? TopicFileId { get; set; }
        public TopicFile? TopicFile { get; set; }

        public bool IsPublished { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<Mission> Missions { get; set; } = new List<Mission>();
    }

    public class Mission
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }

        public MissionType MissionType { get; set; } = MissionType.TypeC_Interactive;
        public DifficultyLevel DifficultyLevel { get; set; } = DifficultyLevel.Level1;

        public int TopicOutpostId { get; set; }
        public TopicOutpost TopicOutpost { get; set; } = null!;

        public int CompetencyId { get; set; }
        public Competency Competency { get; set; } = null!;

        public int? PdfMaterialId { get; set; }
        public PdfMaterial? PdfMaterial { get; set; }

        public int? PageFrom { get; set; }
        public int? PageTo { get; set; }

        /// <summary>Flaga "Będzie na sprawdzianie".</summary>
        public bool IsOnExam { get; set; }

        public int OrderIndex { get; set; }
        public bool IsPublished { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<MissionTask> Tasks { get; set; } = new List<MissionTask>();
    }

    public class MissionTask
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int MissionId { get; set; }
        public Mission Mission { get; set; } = null!;

        public int OrderIndex { get; set; }
        public MissionTaskFormat TaskFormat { get; set; } = MissionTaskFormat.NumericCheckpoint;

        public string Prompt { get; set; } = string.Empty;

        /// <summary>Numer zadania z PDF-a (głównie dla Typu B, np. "Zad. 4.12").</summary>
        public string? PdfTaskReference { get; set; }

        /// <summary>Odpowiedź wzorcowa dla NumericCheckpoint lub krótkiej odpowiedzi.</summary>
        public string? ExpectedAnswer { get; set; }

        /// <summary>Tolerancja liczbowa dla NumericCheckpoint (np. 0.01).</summary>
        public double? NumericTolerance { get; set; }

        /// <summary>
        /// Ustrukturyzowany JSON specyficzny dla formatu zadania (DTO poniżej, spójny 1:1 z atlas-types.ts):
        /// - Typ A: ComprehensionQuestionPayloadDto
        /// - Typ B: NotebookCheckpointsPayloadDto (np. Delta -> x1 -> x2)
        /// - Typ C1: NumericCheckpointPayloadDto
        /// - Typ C2: StepOrderOrErrorDetectionPayloadDto
        /// - Typ C3: MultipleChoiceWithErrorTagsPayloadDto (ABCD z ErrorTag pod Bestiariusz)
        /// </summary>
        public string? PayloadJson { get; set; }

        // 3-poziomowe podpowiedzi Latarni
        public string? HintLevel1_Direction { get; set; }
        public string? HintLevel2_FormulaOrStep { get; set; }
        public string? HintLevel3_WorkedExample { get; set; }

        /// <summary>Anty-AI Etap 2: opcjonalne 10–15s pytanie kontrolne (MicroCheckPayloadDto w JSON).</summary>
        public string? MicroCheckJson { get; set; }

        public double MaxPoints { get; set; } = 1.0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<StudentTaskAttempt> Attempts { get; set; } = new List<StudentTaskAttempt>();
    }

    // =========================================================================
    // 5. POSTĘP UCZNIA, HISTORIA PODEJŚĆ, RANKING RODO I TYGODNIOWE SNAPSHOTY
    // =========================================================================

    public class StudentCompetencyState
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public int CompetencyId { get; set; }
        public Competency Competency { get; set; } = null!;

        /// <summary>Stan opanowania wiedzy: 0-Nieznana .. 5-Mistrzowska.</summary>
        public CompetencyStage Stage { get; set; } = CompetencyStage.Unknown;

        /// <summary>Najwyższy zdobyty medal: None / Bronze / Silver / Gold.</summary>
        public MedalTier HighestMedal { get; set; } = MedalTier.None;

        /// <summary>Wskaźnik samodzielności (0.0 – 1.0, wyliczany z udziału prób bez Latarni).</summary>
        public double IndependenceScore { get; set; }

        public DateTime? LastPracticedAt { get; set; }
        public DateTime? NextReviewAt { get; set; }

        /// <summary>Dziedziczone i utrwalane ze stanu zamrożenia działu (UnitRegion).</summary>
        public bool IsFrozen { get; set; }
        public DateTime? FrozenAt { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    public class StudentTaskAttempt
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public int MissionId { get; set; }
        public Mission Mission { get; set; } = null!;

        public int MissionTaskId { get; set; }
        public MissionTask MissionTask { get; set; } = null!;

        public int AttemptNumber { get; set; } = 1;
        public string? SubmittedAnswerJson { get; set; }
        public bool IsCorrect { get; set; }
        public double Score { get; set; }

        /// <summary>Użyty poziom podpowiedzi Latarni: 0 (samodzielnie) – 3.</summary>
        public int LanternLevelUsed { get; set; }

        /// <summary>Opcjonalny tag błędu przechwycony z odpowiedzi (pod przyszły Bestiariusz).</summary>
        public string? TriggeredErrorTag { get; set; }

        public int DurationSeconds { get; set; }

        // Anty-AI Etap 2: cicha telemetria
        public int AppBlurCount { get; set; }
        public bool? MicroCheckPassed { get; set; }
        public bool PaceAnomalyFlag { get; set; }

        public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Polityka RODO rankingu na poziomie klasy (limit ustalany przez nauczyciela).</summary>
    public class ClassRankingSettings
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int SchoolClassId { get; set; }
        public SchoolClass SchoolClass { get; set; } = null!;

        public RankingPrivacyMode AllowedPrivacyMode { get; set; } = RankingPrivacyMode.AnonymousAlias;
        public bool IsRankingEnabled { get; set; } = true;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Ustawienia RODO rankingu per uczeń (obsługa 3 wariantów prywatności).</summary>
    public class StudentRankingSettings
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public RankingPrivacyMode PrivacyMode { get; set; } = RankingPrivacyMode.PrivateOnly;
        public string? DisplayAlias { get; set; }
        public DateTime? OptInConsentAt { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Tygodniowy snapshot postępu ucznia (do wykresów i rankingu RODO).</summary>
    public class WeeklyProgressSnapshot
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public int SchoolClassId { get; set; }
        public SchoolClass SchoolClass { get; set; } = null!;

        /// <summary>Poniedziałek danego tygodnia (UTC date).</summary>
        public DateTime WeekStartDate { get; set; }

        public int MissionsCompletedCount { get; set; }
        public int TasksSolvedCount { get; set; }
        public int CompetenciesMasteredCount { get; set; }
        public double AverageIndependenceScore { get; set; }
        public int TotalPracticeSeconds { get; set; }
        public double WeeklyPoints { get; set; }
        public int BronzeMedalsCount { get; set; }
        public int SilverMedalsCount { get; set; }
        public int GoldMedalsCount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    // =========================================================================
    // 5B. ETAP 2: WYJĄTKI ŚCIEŻKI, NIEPĘKAJĄCY ŻAR, BESTIARIUSZ, MARGINES, REKONESANS, TELEMETRIA
    // =========================================================================

    /// <summary>Wyjątek ścieżki dla wybranego ucznia (nauczyciel wyłącza wymuszoną liniową kolejność).</summary>
    public class StudentPathOverride
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public int? UnitRegionId { get; set; }
        public UnitRegion? UnitRegion { get; set; }

        public int? ChapterZoneId { get; set; }
        public ChapterZone? ChapterZone { get; set; }

        public bool BypassLinearOrder { get; set; } = true;
        public string? Reason { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Żar 2.0 (Model Paleniska) — ciągłość pracy ucznia bez górnego limitu i bez karania za przerwy.</summary>
    public class StudentEmber
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        /// <summary>Aktualny poziom żaru (double >= 0, brak górnego limitu; strefa optymalna: 70–130).</summary>
        public double EmberLevel { get; set; }
        public DateTime? LastHonestSessionAt { get; set; }
        public int ActiveDaysCount { get; set; }

        // Żar 2.0 — fizyka Paleniska i rankingi regularności
        public DateTime? LastFuelAt { get; set; }
        public DateTime LastEvaluatedAt { get; set; } = DateTime.UtcNow;
        public bool ReachedOptimalSinceZero { get; set; }
        public double WeeklyHearthPoints { get; set; }
        public DateTime? WeeklyHearthWeekStart { get; set; }
        public double TotalHearthPoints { get; set; }
        public double OptimalHoursTotal { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Bestiariusz 2.0 — inteligentny system słabych punktów z ukrytym ThreatScore (0–100) i pamięcią nawrotów.</summary>
    public class StudentErrorTrap
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public string ErrorTag { get; set; } = string.Empty;
        public string DisplayLabel { get; set; } = string.Empty;

        public int? CompetencyId { get; set; }
        public Competency? Competency { get; set; }

        public int OccurrencesCount { get; set; } = 1;
        public int TamingStreak { get; set; }
        public bool IsTamed { get; set; }
        public DateTime LastTriggeredAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastTamedAttemptAt { get; set; }

        // Bestiariusz 2.0 — ThreatScore i pamięć nawrotów
        public double ThreatScore { get; set; }
        public int LifetimeErrors { get; set; }
        public int RelapseCount { get; set; }
        public int ConsecutiveCleanPasses { get; set; }
        public bool WasEverActive { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Margines — anonimowe pinezki trudnych miejsc na PDF (StudentAnonHash służy wyłącznie do deduplikacji).</summary>
    public class PdfMarginPin
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int PdfMaterialId { get; set; }
        public PdfMaterial PdfMaterial { get; set; } = null!;

        public int? SchoolClassId { get; set; }
        public SchoolClass? SchoolClass { get; set; }

        public string StudentAnonHash { get; set; } = string.Empty;
        public int PageNumber { get; set; } = 1;
        public double XPercent { get; set; }
        public double YPercent { get; set; }
        public string? ParagraphAnchor { get; set; }
        public MarginPinCategory NoteCategory { get; set; } = MarginPinCategory.Other;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Rekonesans Poprawkowy („Operacja Powrót”) — spięcie realnej pracy pisemnej z misjami naprawczymi.</summary>
    public class RetakeRecon
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public int WrittenWorkId { get; set; }
        public WrittenWork WrittenWork { get; set; } = null!;

        /// <summary>JSON z listą WeakCompetencyEntryDto (kompetencje i poziomy I–III, na których uczeń stracił punkty).</summary>
        public string WeakCompetenciesJson { get; set; } = "[]";

        public RetakeReconStatus Status { get; set; } = RetakeReconStatus.Active;
        public int CompletedMissionsCount { get; set; }
        public int RequiredMissionsCount { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Cicha telemetria Anty-AI (wyłącznie dla nauczyciela, niedostępna dla ucznia przez RLS).</summary>
    public class StudentTelemetryFlag
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public int? MissionId { get; set; }
        public Mission? Mission { get; set; }

        public int? WrittenWorkId { get; set; }
        public WrittenWork? WrittenWork { get; set; }

        public TelemetryFlagType FlagType { get; set; } = TelemetryFlagType.FrequentAppSwitching;
        public TelemetryFlagSeverity Severity { get; set; } = TelemetryFlagSeverity.Low;
        public string? DetailsJson { get; set; }
        public bool IsReviewedByTeacher { get; set; }
        public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    // =========================================================================
    // 5C. ETAP 3: ARENA BOSSA (RAPORT KARTOGRAFA) ORAZ EKSPEDYCJA KLASOWA CO-OP
    // =========================================================================

    /// <summary>Sesja Areny Bossa / Raport Kartografa (Twierdza całego działu lub Strażnik rozdziału).</summary>
    public class ArenaSession
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int StudentId { get; set; }
        public Student Student { get; set; } = null!;

        public int UnitRegionId { get; set; }
        public UnitRegion UnitRegion { get; set; } = null!;

        /// <summary>NULL = Twierdza całego działu, nie-NULL = Strażnik wybranego rozdziału.</summary>
        public int? ChapterZoneId { get; set; }
        public ChapterZone? ChapterZone { get; set; }

        public ArenaMode Mode { get; set; } = ArenaMode.Training;
        public bool TimerEnabled { get; set; }
        public int? TimeLimitSeconds { get; set; }
        public int DurationSeconds { get; set; }
        public int TotalTasks { get; set; }
        public int CorrectTasks { get; set; }
        public double ScorePercent { get; set; }
        public double IndependenceScore { get; set; }

        /// <summary>JSON (ArenaBreakdownPayloadDto): wyniki rozbite per kompetencja, per Poziom I–III oraz lista weakCompetencyIds.</summary>
        public string BreakdownJson { get; set; } = "{}";

        /// <summary>True dla sesji ćwiczeniowych w działach już zamrożonych (nie zmieniają medali ani statystyk działu).</summary>
        public bool IsFrozenPractice { get; set; }

        public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>Konfiguracja Wspólnej Mgły i Ekspedycji Klasowej Co-op (pushowana przez nauczyciela z GradebookApp).</summary>
    public class ClassExpedition
    {
        public int Id { get; set; }
        public Guid SyncId { get; set; } = Guid.NewGuid();

        public int SchoolClassId { get; set; }
        public SchoolClass SchoolClass { get; set; } = null!;

        public int UnitRegionId { get; set; }
        public UnitRegion UnitRegion { get; set; } = null!;

        public string Title { get; set; } = string.Empty;
        public int TargetPercent { get; set; } = 80;
        public DateTime? DeadlineAt { get; set; }
        public bool IsEnabled { get; set; } = true;

        /// <summary>Wyłącznie odznaka w aplikacji — żadnych realnych bonusów szkolnych ani ocen.</summary>
        public string? RewardBadgeLabel { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    // =========================================================================
    // 6. KONTRAKTY DTO DLA MissionTask.PayloadJson / MicroCheckJson / RetakeRecon
    // =========================================================================

    public class MultipleChoiceOptionDto
    {
        [JsonPropertyName("key")] public string Key { get; set; } = string.Empty;
        [JsonPropertyName("text")] public string Text { get; set; } = string.Empty;
        [JsonPropertyName("isCorrect")] public bool IsCorrect { get; set; }
        [JsonPropertyName("errorTag")] public string? ErrorTag { get; set; }
        [JsonPropertyName("feedback")] public string? Feedback { get; set; }
    }

    public class ComprehensionQuestionPayloadDto
    {
        [JsonPropertyName("kind")] public string Kind { get; set; } = "comprehension";
        [JsonPropertyName("options")] public List<MultipleChoiceOptionDto>? Options { get; set; }
        [JsonPropertyName("acceptedKeywords")] public List<string>? AcceptedKeywords { get; set; }
        [JsonPropertyName("explanation")] public string? Explanation { get; set; }
    }

    public class NotebookCheckpointStepDto
    {
        [JsonPropertyName("order")] public int Order { get; set; }
        [JsonPropertyName("label")] public string Label { get; set; } = string.Empty;
        [JsonPropertyName("expectedValue")] public string ExpectedValue { get; set; } = string.Empty;
        [JsonPropertyName("tolerance")] public double? Tolerance { get; set; }
        [JsonPropertyName("unit")] public string? Unit { get; set; }
        [JsonPropertyName("isFinal")] public bool IsFinal { get; set; }
    }

    public class NotebookCheckpointsPayloadDto
    {
        [JsonPropertyName("kind")] public string Kind { get; set; } = "notebook_checkpoints";
        [JsonPropertyName("checkpoints")] public List<NotebookCheckpointStepDto> Checkpoints { get; set; } = new List<NotebookCheckpointStepDto>();
    }

    public class NumericCheckpointPayloadDto
    {
        [JsonPropertyName("kind")] public string Kind { get; set; } = "numeric_checkpoint";
        [JsonPropertyName("acceptedExpressions")] public List<string>? AcceptedExpressions { get; set; }
        [JsonPropertyName("unit")] public string? Unit { get; set; }
        [JsonPropertyName("requireExactForm")] public bool RequireExactForm { get; set; }
    }

    public class StepOrderOrErrorItemDto
    {
        [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
        [JsonPropertyName("text")] public string Text { get; set; } = string.Empty;
        [JsonPropertyName("correctOrder")] public int? CorrectOrder { get; set; }
        [JsonPropertyName("isErrorLine")] public bool IsErrorLine { get; set; }
        [JsonPropertyName("errorTag")] public string? ErrorTag { get; set; }
        [JsonPropertyName("correctionHint")] public string? CorrectionHint { get; set; }
    }

    public class StepOrderOrErrorDetectionPayloadDto
    {
        [JsonPropertyName("kind")] public string Kind { get; set; } = "step_order_or_error";
        [JsonPropertyName("mode")] public string Mode { get; set; } = "order"; // "order" | "error_detection"
        [JsonPropertyName("steps")] public List<StepOrderOrErrorItemDto> Steps { get; set; } = new List<StepOrderOrErrorItemDto>();
    }

    public class MultipleChoiceWithErrorTagsPayloadDto
    {
        [JsonPropertyName("kind")] public string Kind { get; set; } = "multiple_choice_error_tags";
        [JsonPropertyName("options")] public List<MultipleChoiceOptionDto> Options { get; set; } = new List<MultipleChoiceOptionDto>();
        [JsonPropertyName("allowMultipleCorrect")] public bool AllowMultipleCorrect { get; set; }
    }

    public class MicroCheckPayloadDto
    {
        [JsonPropertyName("kind")] public string Kind { get; set; } = "what_if"; // "what_if" | "spot_valid_step"
        [JsonPropertyName("question")] public string Question { get; set; } = string.Empty;
        [JsonPropertyName("options")] public List<MultipleChoiceOptionDto> Options { get; set; } = new List<MultipleChoiceOptionDto>();
        [JsonPropertyName("timeLimitSeconds")] public int TimeLimitSeconds { get; set; } = 15;
    }

    public class WeakCompetencyEntryDto
    {
        [JsonPropertyName("competencyId")] public Guid CompetencyId { get; set; }
        [JsonPropertyName("competencyCode")] public string CompetencyCode { get; set; } = string.Empty;
        [JsonPropertyName("competencyName")] public string CompetencyName { get; set; } = string.Empty;
        [JsonPropertyName("lostLevels")] public List<int> LostLevels { get; set; } = new List<int>();
    }

    public class ArenaCompetencyBreakdownDto
    {
        [JsonPropertyName("competencyId")] public Guid CompetencyId { get; set; }
        [JsonPropertyName("competencyCode")] public string CompetencyCode { get; set; } = string.Empty;
        [JsonPropertyName("competencyName")] public string CompetencyName { get; set; } = string.Empty;
        [JsonPropertyName("difficultyLevel")] public int DifficultyLevel { get; set; }
        [JsonPropertyName("totalTasks")] public int TotalTasks { get; set; }
        [JsonPropertyName("correctTasks")] public int CorrectTasks { get; set; }
        [JsonPropertyName("scorePercent")] public double ScorePercent { get; set; }
    }

    public class ArenaLevelBreakdownDto
    {
        [JsonPropertyName("level")] public int Level { get; set; }
        [JsonPropertyName("totalTasks")] public int TotalTasks { get; set; }
        [JsonPropertyName("correctTasks")] public int CorrectTasks { get; set; }
        [JsonPropertyName("scorePercent")] public double ScorePercent { get; set; }
    }

    public class ArenaBreakdownPayloadDto
    {
        [JsonPropertyName("byCompetency")] public List<ArenaCompetencyBreakdownDto> ByCompetency { get; set; } = new List<ArenaCompetencyBreakdownDto>();
        [JsonPropertyName("byLevel")] public List<ArenaLevelBreakdownDto> ByLevel { get; set; } = new List<ArenaLevelBreakdownDto>();
        [JsonPropertyName("weakCompetencyIds")] public List<Guid> WeakCompetencyIds { get; set; } = new List<Guid>();
    }
}
