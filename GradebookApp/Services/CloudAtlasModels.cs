using System;
using Supabase.Postgrest.Attributes;
using Supabase.Postgrest.Models;

namespace GradebookApp.Services
{
    // =========================================================================
    // MODELE SUPABASE POSTGREST DLA MODUŁU "KARTOGRAFIA WIEDZY / ATLAS"
    // Mapowanie 1:1 na tabele atlas_* ze skryptu supabase_atlas_schema.sql.
    // PrimaryKey("id", true) zapewnia wysyłanie lokalnego Guid SyncId jako UUID w chmurze.
    // =========================================================================

    [Table("atlas_unit_regions")]
    public class CloudAtlasUnitRegion : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("name")] public string Name { get; set; } = string.Empty;
        [Column("description")] public string? Description { get; set; }
        [Column("order_index")] public int OrderIndex { get; set; }
        [Column("icon_key")] public string? IconKey { get; set; }
        [Column("color_hex")] public string? ColorHex { get; set; }
        [Column("class_name")] public string? ClassName { get; set; }
        [Column("curriculum_node_local_id")] public long? CurriculumNodeLocalId { get; set; }
        [Column("summary_cloud_work_id")] public long? SummaryCloudWorkId { get; set; }
        [Column("summary_work_date_written")] public DateTime? SummaryWorkDateWritten { get; set; }
        [Column("freeze_at_date")] public DateTime? FreezeAtDate { get; set; }
        [Column("is_frozen")] public bool IsFrozen { get; set; }
        [Column("enforce_linear_order")] public bool EnforceLinearOrder { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_chapter_zones")]
    public class CloudAtlasChapterZone : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("unit_region_id")] public Guid UnitRegionId { get; set; }
        [Column("name")] public string Name { get; set; } = string.Empty;
        [Column("description")] public string? Description { get; set; }
        [Column("order_index")] public int OrderIndex { get; set; }
        [Column("curriculum_node_local_id")] public long? CurriculumNodeLocalId { get; set; }
        [Column("enforce_linear_order")] public bool EnforceLinearOrder { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_topic_outposts")]
    public class CloudAtlasTopicOutpost : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("chapter_zone_id")] public Guid ChapterZoneId { get; set; }
        [Column("name")] public string Name { get; set; } = string.Empty;
        [Column("description")] public string? Description { get; set; }
        [Column("order_index")] public int OrderIndex { get; set; }
        [Column("estimated_minutes")] public int? EstimatedMinutes { get; set; }
        [Column("curriculum_node_local_id")] public long? CurriculumNodeLocalId { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_competencies")]
    public class CloudAtlasCompetency : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("code")] public string Code { get; set; } = string.Empty;
        [Column("name")] public string Name { get; set; } = string.Empty;
        [Column("description")] public string? Description { get; set; }
        [Column("topic_outpost_id")] public Guid TopicOutpostId { get; set; }
        [Column("difficulty_level")] public int DifficultyLevel { get; set; }
        [Column("is_exam_priority")] public bool IsExamPriority { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_written_work_task_competencies")]
    public class CloudAtlasWrittenWorkTaskCompetency : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("cloud_task_id")] public long CloudTaskId { get; set; }
        [Column("cloud_work_id")] public long? CloudWorkId { get; set; }
        [Column("competency_id")] public Guid CompetencyId { get; set; }
        [Column("difficulty_level")] public int? DifficultyLevel { get; set; }
        [Column("is_primary")] public bool IsPrimary { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_pdf_materials")]
    public class CloudAtlasPdfMaterial : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("title")] public string Title { get; set; } = string.Empty;
        [Column("file_name")] public string FileName { get; set; } = string.Empty;
        [Column("cloud_storage_url")] public string? CloudStorageUrl { get; set; }
        [Column("page_count")] public int? PageCount { get; set; }
        [Column("unit_region_id")] public Guid? UnitRegionId { get; set; }
        [Column("chapter_zone_id")] public Guid? ChapterZoneId { get; set; }
        [Column("topic_outpost_id")] public Guid? TopicOutpostId { get; set; }
        [Column("competency_id")] public Guid? CompetencyId { get; set; }
        [Column("class_name")] public string? ClassName { get; set; }
        [Column("is_published")] public bool IsPublished { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_missions")]
    public class CloudAtlasMission : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("title")] public string Title { get; set; } = string.Empty;
        [Column("description")] public string? Description { get; set; }
        [Column("mission_type")] public int MissionType { get; set; }
        [Column("difficulty_level")] public int DifficultyLevel { get; set; }
        [Column("topic_outpost_id")] public Guid TopicOutpostId { get; set; }
        [Column("competency_id")] public Guid CompetencyId { get; set; }
        [Column("pdf_material_id")] public Guid? PdfMaterialId { get; set; }
        [Column("page_from")] public int? PageFrom { get; set; }
        [Column("page_to")] public int? PageTo { get; set; }
        [Column("is_on_exam")] public bool IsOnExam { get; set; }
        [Column("order_index")] public int OrderIndex { get; set; }
        [Column("is_published")] public bool IsPublished { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_mission_tasks")]
    public class CloudAtlasMissionTask : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("mission_id")] public Guid MissionId { get; set; }
        [Column("order_index")] public int OrderIndex { get; set; }
        [Column("task_format")] public int TaskFormat { get; set; }
        [Column("prompt")] public string Prompt { get; set; } = string.Empty;
        [Column("pdf_task_reference")] public string? PdfTaskReference { get; set; }
        [Column("expected_answer")] public string? ExpectedAnswer { get; set; }
        [Column("numeric_tolerance")] public double? NumericTolerance { get; set; }
        [Column("payload_json")] public object? PayloadJson { get; set; }
        [Column("hint_level1_direction")] public string? HintLevel1Direction { get; set; }
        [Column("hint_level2_formula_or_step")] public string? HintLevel2FormulaOrStep { get; set; }
        [Column("hint_level3_worked_example")] public string? HintLevel3WorkedExample { get; set; }
        [Column("micro_check_json")] public object? MicroCheckJson { get; set; }
        [Column("max_points")] public double MaxPoints { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_student_competency_states")]
    public class CloudAtlasStudentCompetencyState : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("competency_id")] public Guid CompetencyId { get; set; }
        [Column("stage")] public int Stage { get; set; }
        [Column("highest_medal")] public int HighestMedal { get; set; }
        [Column("independence_score")] public double IndependenceScore { get; set; }
        [Column("last_practiced_at")] public DateTime? LastPracticedAt { get; set; }
        [Column("next_review_at")] public DateTime? NextReviewAt { get; set; }
        [Column("is_frozen")] public bool IsFrozen { get; set; }
        [Column("frozen_at")] public DateTime? FrozenAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_student_task_attempts")]
    public class CloudAtlasStudentTaskAttempt : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("mission_id")] public Guid MissionId { get; set; }
        [Column("mission_task_id")] public Guid MissionTaskId { get; set; }
        [Column("attempt_number")] public int AttemptNumber { get; set; }
        [Column("submitted_answer_json")] public object? SubmittedAnswerJson { get; set; }
        [Column("is_correct")] public bool IsCorrect { get; set; }
        [Column("score")] public double Score { get; set; }
        [Column("lantern_level_used")] public int LanternLevelUsed { get; set; }
        [Column("triggered_error_tag")] public string? TriggeredErrorTag { get; set; }
        [Column("duration_seconds")] public int DurationSeconds { get; set; }
        [Column("app_blur_count")] public int AppBlurCount { get; set; }
        [Column("micro_check_passed")] public bool? MicroCheckPassed { get; set; }
        [Column("pace_anomaly_flag")] public bool PaceAnomalyFlag { get; set; }
        [Column("attempted_at")] public DateTime AttemptedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_class_ranking_settings")]
    public class CloudAtlasClassRankingSettings : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("allowed_privacy_mode")] public int AllowedPrivacyMode { get; set; }
        [Column("is_ranking_enabled")] public bool IsRankingEnabled { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_student_ranking_settings")]
    public class CloudAtlasStudentRankingSettings : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("privacy_mode")] public int PrivacyMode { get; set; }
        [Column("display_alias")] public string? DisplayAlias { get; set; }
        [Column("opt_in_consent_at")] public DateTime? OptInConsentAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_weekly_progress_snapshots")]
    public class CloudAtlasWeeklyProgressSnapshot : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("week_start_date")] public string WeekStartDate { get; set; } = string.Empty; // yyyy-MM-dd
        [Column("missions_completed_count")] public int MissionsCompletedCount { get; set; }
        [Column("tasks_solved_count")] public int TasksSolvedCount { get; set; }
        [Column("competencies_mastered_count")] public int CompetenciesMasteredCount { get; set; }
        [Column("average_independence_score")] public double AverageIndependenceScore { get; set; }
        [Column("total_practice_seconds")] public int TotalPracticeSeconds { get; set; }
        [Column("weekly_points")] public double WeeklyPoints { get; set; }
        [Column("bronze_medals_count")] public int BronzeMedalsCount { get; set; }
        [Column("silver_medals_count")] public int SilverMedalsCount { get; set; }
        [Column("gold_medals_count")] public int GoldMedalsCount { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    // =========================================================================
    // ETAP 2: WYJĄTKI ŚCIEŻKI, ŻAR, BESTIARIUSZ, MARGINES, REKONESANS, TELEMETRIA
    // =========================================================================

    [Table("atlas_student_path_overrides")]
    public class CloudAtlasStudentPathOverride : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("unit_region_id")] public Guid? UnitRegionId { get; set; }
        [Column("chapter_zone_id")] public Guid? ChapterZoneId { get; set; }
        [Column("bypass_linear_order")] public bool BypassLinearOrder { get; set; } = true;
        [Column("reason")] public string? Reason { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_student_ember")]
    public class CloudAtlasStudentEmber : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("ember_level")] public double EmberLevel { get; set; }
        [Column("last_honest_session_at")] public DateTime? LastHonestSessionAt { get; set; }
        [Column("active_days_count")] public int ActiveDaysCount { get; set; }
        [Column("last_fuel_at")] public DateTime? LastFuelAt { get; set; }
        [Column("last_evaluated_at")] public DateTime? LastEvaluatedAt { get; set; }
        [Column("reached_optimal_since_zero")] public bool ReachedOptimalSinceZero { get; set; }
        [Column("weekly_hearth_points")] public double WeeklyHearthPoints { get; set; }
        [Column("weekly_hearth_week_start")] public string? WeeklyHearthWeekStart { get; set; }
        [Column("total_hearth_points")] public double TotalHearthPoints { get; set; }
        [Column("optimal_hours_total")] public double OptimalHoursTotal { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_student_error_traps")]
    public class CloudAtlasStudentErrorTrap : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("error_tag")] public string ErrorTag { get; set; } = string.Empty;
        [Column("display_label")] public string DisplayLabel { get; set; } = string.Empty;
        [Column("competency_id")] public Guid? CompetencyId { get; set; }
        [Column("occurrences_count")] public int OccurrencesCount { get; set; }
        [Column("taming_streak")] public int TamingStreak { get; set; }
        [Column("is_tamed")] public bool IsTamed { get; set; }
        [Column("last_triggered_at")] public DateTime LastTriggeredAt { get; set; }
        [Column("last_tamed_attempt_at")] public DateTime? LastTamedAttemptAt { get; set; }
        [Column("threat_score")] public double ThreatScore { get; set; }
        [Column("lifetime_errors")] public int LifetimeErrors { get; set; }
        [Column("relapse_count")] public int RelapseCount { get; set; }
        [Column("consecutive_clean_passes")] public int ConsecutiveCleanPasses { get; set; }
        [Column("was_ever_active")] public bool WasEverActive { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_pdf_margin_pins")]
    public class CloudAtlasPdfMarginPin : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("pdf_material_id")] public Guid PdfMaterialId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("student_anon_hash")] public string StudentAnonHash { get; set; } = string.Empty;
        [Column("page_number")] public int PageNumber { get; set; }
        [Column("x_percent")] public double XPercent { get; set; }
        [Column("y_percent")] public double YPercent { get; set; }
        [Column("paragraph_anchor")] public string? ParagraphAnchor { get; set; }
        [Column("note_category")] public int NoteCategory { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_margin_heatmap_view")]
    public class CloudAtlasMarginHeatmapRow : BaseModel
    {
        [Column("pdf_material_id")] public Guid PdfMaterialId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("page_number")] public int PageNumber { get; set; }
        [Column("cluster_x")] public int ClusterX { get; set; }
        [Column("cluster_y")] public int ClusterY { get; set; }
        [Column("paragraph_anchor")] public string? ParagraphAnchor { get; set; }
        [Column("pin_count")] public int PinCount { get; set; }
        [Column("center_x_percent")] public double CenterXPercent { get; set; }
        [Column("center_y_percent")] public double CenterYPercent { get; set; }
        [Column("formula_count")] public int FormulaCount { get; set; }
        [Column("transition_count")] public int TransitionCount { get; set; }
        [Column("definition_count")] public int DefinitionCount { get; set; }
        [Column("last_pinned_at")] public DateTime? LastPinnedAt { get; set; }
    }

    [Table("atlas_retake_recons")]
    public class CloudAtlasRetakeRecon : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("cloud_work_id")] public long CloudWorkId { get; set; }
        [Column("work_title")] public string? WorkTitle { get; set; }
        [Column("weak_competencies_json")] public object? WeakCompetenciesJson { get; set; }
        [Column("status")] public int Status { get; set; }
        [Column("completed_missions_count")] public int CompletedMissionsCount { get; set; }
        [Column("required_missions_count")] public int RequiredMissionsCount { get; set; }
        [Column("created_at")] public DateTime CreatedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_student_telemetry_flags")]
    public class CloudAtlasStudentTelemetryFlag : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("mission_id")] public Guid? MissionId { get; set; }
        [Column("cloud_work_id")] public long? CloudWorkId { get; set; }
        [Column("flag_type")] public int FlagType { get; set; }
        [Column("severity")] public int Severity { get; set; }
        [Column("details_json")] public object? DetailsJson { get; set; }
        [Column("is_reviewed_by_teacher")] public bool IsReviewedByTeacher { get; set; }
        [Column("detected_at")] public DateTime DetectedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    // =========================================================================
    // ETAP 3: ARENA BOSSA (RAPORT KARTOGRAFA) ORAZ EKSPEDYCJA KLASOWA CO-OP
    // =========================================================================

    [Table("atlas_arena_sessions")]
    public class CloudAtlasArenaSession : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("journal_number")] public int JournalNumber { get; set; }
        [Column("unit_region_id")] public Guid UnitRegionId { get; set; }
        [Column("chapter_zone_id")] public Guid? ChapterZoneId { get; set; }
        [Column("mode")] public int Mode { get; set; }
        [Column("timer_enabled")] public bool TimerEnabled { get; set; }
        [Column("time_limit_seconds")] public int? TimeLimitSeconds { get; set; }
        [Column("duration_seconds")] public int DurationSeconds { get; set; }
        [Column("total_tasks")] public int TotalTasks { get; set; }
        [Column("correct_tasks")] public int CorrectTasks { get; set; }
        [Column("score_percent")] public double ScorePercent { get; set; }
        [Column("independence_score")] public double IndependenceScore { get; set; }
        [Column("breakdown_json")] public object? BreakdownJson { get; set; }
        [Column("is_frozen_practice")] public bool IsFrozenPractice { get; set; }
        [Column("completed_at")] public DateTime CompletedAt { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_class_expeditions")]
    public class CloudAtlasClassExpedition : BaseModel
    {
        [PrimaryKey("id", true)] public Guid Id { get; set; }
        [Column("local_id")] public long? LocalId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("unit_region_id")] public Guid UnitRegionId { get; set; }
        [Column("title")] public string Title { get; set; } = string.Empty;
        [Column("target_percent")] public int TargetPercent { get; set; } = 80;
        [Column("deadline_at")] public DateTime? DeadlineAt { get; set; }
        [Column("is_enabled")] public bool IsEnabled { get; set; } = true;
        [Column("reward_badge_label")] public string? RewardBadgeLabel { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }

    [Table("atlas_class_expedition_progress_view")]
    public class CloudAtlasClassExpeditionProgressRow : BaseModel
    {
        [Column("expedition_id")] public Guid ExpeditionId { get; set; }
        [Column("class_name")] public string ClassName { get; set; } = string.Empty;
        [Column("unit_region_id")] public Guid UnitRegionId { get; set; }
        [Column("title")] public string Title { get; set; } = string.Empty;
        [Column("target_percent")] public int TargetPercent { get; set; }
        [Column("deadline_at")] public DateTime? DeadlineAt { get; set; }
        [Column("is_enabled")] public bool IsEnabled { get; set; }
        [Column("reward_badge_label")] public string? RewardBadgeLabel { get; set; }
        [Column("current_percent")] public double CurrentPercent { get; set; }
        [Column("remaining_fog_percent")] public double RemainingFogPercent { get; set; }
        [Column("completed_expedition")] public bool CompletedExpedition { get; set; }
        [Column("active_participants_count")] public int ActiveParticipantsCount { get; set; }
        [Column("updated_at")] public DateTime UpdatedAt { get; set; }
    }
}
