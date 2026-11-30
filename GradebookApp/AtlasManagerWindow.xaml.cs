using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GradebookApp.Services;
using Microsoft.EntityFrameworkCore;

namespace GradebookApp
{
    public partial class AtlasManagerWindow : Window
    {
        private readonly AtlasDataService _atlasService;
        private readonly GradebookDataService _gradebookService;

        private List<SchoolClass> _classes = new List<SchoolClass>();
        private AtlasTreeNodeVm? _selectedTreeNode;
        private Competency? _editingCompetency;
        private Mission? _selectedMission;
        private MissionTask? _editingMissionTask;

        private sealed class ClassFilterOption
        {
            public int? ClassId { get; set; }
            public string DisplayName { get; set; } = string.Empty;
        }

        private sealed class SummaryWorkOption
        {
            public int? WrittenWorkId { get; set; }
            public string DisplayName { get; set; } = string.Empty;
        }

        private sealed class CompetencyComboOption
        {
            public int CompetencyId { get; set; }
            public int TopicOutpostId { get; set; }
            public string DisplayLabel { get; set; } = string.Empty;
        }

        private sealed class MissionListOption
        {
            public Mission Mission { get; set; } = null!;
            public string DisplayLabel { get; set; } = string.Empty;
        }

        private sealed class ClassProgressRowVm
        {
            public int StudentId { get; set; }
            public int JournalNumber { get; set; }
            public string StudentName { get; set; } = string.Empty;
            public string WeekStartDisplay { get; set; } = "—";
            public double WeeklyPoints { get; set; }
            public string WeeklyPointsDisplay { get; set; } = "0";
            public int MissionsCompletedCount { get; set; }
            public int CompetenciesMasteredCount { get; set; }
            public string IndependenceDisplay { get; set; } = "—";
            public string MedalsDisplay { get; set; } = "0 / 0 / 0";
            public string ReconStatusDisplay { get; set; } = "—";
            public string ReconTooltip { get; set; } = string.Empty;
            public Brush ReconBadgeBackground { get; set; } = Brushes.Transparent;
            public Brush ReconBadgeBorder { get; set; } = Brushes.Transparent;
            public Brush ReconBadgeForeground { get; set; } = new SolidColorBrush(Color.FromRgb(138, 138, 138));
            public FontWeight ReconBadgeWeight { get; set; } = FontWeights.Normal;
            public string AnalyticsIcon { get; set; } = "";
            public string AnalyticsShortDisplay { get; set; } = "—";
            public string AnalyticsTooltip { get; set; } = "Brak sygnałów analitycznych.";
            public Brush AnalyticsForeground { get; set; } = new SolidColorBrush(Color.FromRgb(138, 138, 138));
            public string RodoModeDisplay { get; set; } = string.Empty;
            public string LatestArenaDisplay { get; set; } = "—";
            public string LatestArenaTooltip { get; set; } = "Brak ukończonych sesji Areny Bossa.";
            public Brush LatestArenaForeground { get; set; } = new SolidColorBrush(Color.FromRgb(138, 138, 138));
            public List<StudentTelemetryFlag> StoredFlags { get; set; } = new List<StudentTelemetryFlag>();
            public List<AtlasDataService.DiscrepancyInsight> Discrepancies { get; set; } = new List<AtlasDataService.DiscrepancyInsight>();
            public List<RetakeRecon> Recons { get; set; } = new List<RetakeRecon>();
            public List<ArenaSession> ArenaSessions { get; set; } = new List<ArenaSession>();
        }

        private sealed class ArenaSessionRowVm
        {
            public string CompletedAtDisplay { get; set; } = string.Empty;
            public string StudentLabel { get; set; } = string.Empty;
            public string ScopeDisplay { get; set; } = string.Empty;
            public string ModeDisplay { get; set; } = string.Empty;
            public string ScoreDisplay { get; set; } = string.Empty;
            public string WeakCompetenciesDisplay { get; set; } = string.Empty;
        }

        public sealed class AtlasTreeNodeVm
        {
            public string NodeType { get; set; } = string.Empty; // "Region", "Chapter", "Topic"
            public int Id { get; set; }
            public string Icon { get; set; } = string.Empty;
            public string DisplayLabel { get; set; } = string.Empty;
            public Brush LabelBrush { get; set; } = Brushes.White;
            public FontWeight LabelWeight { get; set; } = FontWeights.Normal;
            public object Entity { get; set; } = null!;
            public ObservableCollection<AtlasTreeNodeVm> Children { get; set; } = new ObservableCollection<AtlasTreeNodeVm>();
        }

        public AtlasManagerWindow(bool openAtlasDirectly = false)
        {
            InitializeComponent();
            _atlasService = new AtlasDataService();
            _gradebookService = new GradebookDataService();
            _gradebookService.ApplyMigrations();
            _atlasService.CleanupEmptyDuplicateUnitRegions();

            LoadClassesAndFilters();
            ReloadAllData();

            SetActiveSection(openAtlasDirectly);
        }

        private void SetActiveSection(bool showAtlas)
        {
            if (ActivationCodesView == null || AtlasSectionView == null) return;

            ActivationCodesView.Visibility = showAtlas ? Visibility.Collapsed : Visibility.Visible;
            AtlasSectionView.Visibility = showAtlas ? Visibility.Visible : Visibility.Collapsed;

            var activeBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#007ACC"));
            var inactiveBg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2D2D30"));
            var inactiveFg = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#AAAAAA"));

            CodesSectionBtn.Background = showAtlas ? inactiveBg : activeBg;
            CodesSectionBtn.Foreground = showAtlas ? inactiveFg : Brushes.White;
            CodesSectionBtn.FontWeight = showAtlas ? FontWeights.Normal : FontWeights.Bold;

            AtlasSectionBtn.Background = showAtlas ? activeBg : inactiveBg;
            AtlasSectionBtn.Foreground = showAtlas ? Brushes.White : inactiveFg;
            AtlasSectionBtn.FontWeight = showAtlas ? FontWeights.Bold : FontWeights.Normal;
        }

        private void CodesSectionBtn_Click(object sender, RoutedEventArgs e)
        {
            SetActiveSection(false);
        }

        private void AtlasSectionBtn_Click(object sender, RoutedEventArgs e)
        {
            SetActiveSection(true);
        }

        private void ActivationCodesView_CloseRequested(object? sender, EventArgs e)
        {
            Close();
        }

        private int? SelectedFilterClassId => (ClassFilterComboBox.SelectedItem as ClassFilterOption)?.ClassId;

        private void LoadClassesAndFilters()
        {
            _classes = _gradebookService.GetAllClasses().OrderBy(c => c.Name).ToList();

            var filterItems = new List<ClassFilterOption>
            {
                new ClassFilterOption { ClassId = null, DisplayName = "Wszystkie klasy (globalne)" }
            };
            filterItems.AddRange(_classes.Select(c => new ClassFilterOption { ClassId = c.Id, DisplayName = $"Klasa {c.Name}" }));
            ClassFilterComboBox.ItemsSource = filterItems;
            ClassFilterComboBox.SelectedIndex = 0;

            RodoClassCombo.ItemsSource = _classes;
            if (_classes.Any()) RodoClassCombo.SelectedIndex = 0;

            RegionExpeditionClassCombo.ItemsSource = _classes;
            if (_classes.Any()) RegionExpeditionClassCombo.SelectedIndex = 0;
        }

        private void ReloadAllData()
        {
            LoadAtlasTree();
            LoadMissionsAndPdfsTab();
            LoadRodoTab();
        }

        private void ClassFilterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            ReloadAllData();
        }

        // =====================================================================
        // GÓRNY PASEK: IMPORT, ZAMROŻENIA, SYNCHRONIZACJA
        // =====================================================================

        private void ImportCurriculum_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int cleaned = _atlasService.CleanupEmptyDuplicateUnitRegions();
                var (r, c, t, p) = _atlasService.BootstrapFromCurriculumNodes(SelectedFilterClassId);
                ReloadAllData();
                string cleanedNote = cleaned > 0
                    ? $"\nUsunięto puste duplikaty działów: {cleaned}."
                    : string.Empty;
                MessageBox.Show(
                    $"Import z Rozkładu Materiału zakończony!\nDodano: {r} działów, {c} rozdziałów, {t} tematów, {p} materiałów PDF.{cleanedNote}",
                    "Import Atlasu", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd podczas importu: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CheckFreezes_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var (regionsFrozen, statesFrozen) = _atlasService.EvaluateAndFreezeDueRegions();
                ReloadAllData();
                MessageBox.Show(
                    $"Sprawdzono terminy zamrożeń.\nNowo zamrożone działy: {regionsFrozen}\nZamrożone stany kompetencji uczniów: {statesFrozen}",
                    "Zamrożenia działów", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd sprawdzania zamrożeń: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void SyncAtlas_Click(object sender, RoutedEventArgs e)
        {
            SyncAtlasBtn.IsEnabled = false;
            SyncAtlasBtn.Content = "Synchronizacja...";
            try
            {
                var sync = new CloudSyncService();
                var summary = await sync.SyncAtlasWithCloudAsync();
                ReloadAllData();
                MessageBox.Show(summary.ToString(), "Synchronizacja Atlasu", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd synchronizacji Atlasu: {ex.Message}", "Błąd sieci", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SyncAtlasBtn.IsEnabled = true;
                SyncAtlasBtn.Content = "☁ Synchronizuj Atlas";
            }
        }

        // =====================================================================
        // ZAKŁADKA 1: HIERARCHIA I KOMPETENCJE
        // =====================================================================

        private void LoadAtlasTree()
        {
            _atlasService.SyncOrderIndexesFromCurriculumNodes();
            var regions = _atlasService.GetAtlasTree(SelectedFilterClassId);
            var roots = new ObservableCollection<AtlasTreeNodeVm>();

            foreach (var r in regions)
            {
                string frozenSuffix = r.IsEffectivelyFrozen ? " [❄ ZAMROŻONY]" : "";
                string linearSuffix = r.EnforceLinearOrder ? " [🔒 liniowy]" : "";
                string examSuffix = r.SummaryWrittenWork?.DateWritten != null
                    ? $" (spr. {r.SummaryWrittenWork.DateWritten:dd.MM})"
                    : "";

                var rNode = new AtlasTreeNodeVm
                {
                    NodeType = "Region",
                    Id = r.Id,
                    Icon = r.IsEffectivelyFrozen ? "❄" : "🗺",
                    DisplayLabel = $"{r.Name}{examSuffix}{linearSuffix}{frozenSuffix}",
                    LabelBrush = r.IsEffectivelyFrozen ? new SolidColorBrush(Color.FromRgb(128, 222, 234)) : new SolidColorBrush(Color.FromRgb(77, 182, 172)),
                    LabelWeight = FontWeights.Bold,
                    Entity = r
                };

                foreach (var ch in r.ChapterZones)
                {
                    string chLinear = ch.EnforceLinearOrder ? " [🔒 liniowy]" : "";
                    var chNode = new AtlasTreeNodeVm
                    {
                        NodeType = "Chapter",
                        Id = ch.Id,
                        Icon = "📂",
                        DisplayLabel = $"{ch.Name}{chLinear}",
                        LabelBrush = new SolidColorBrush(Color.FromRgb(255, 183, 77)),
                        LabelWeight = FontWeights.SemiBold,
                        Entity = ch
                    };

                    foreach (var tp in ch.TopicOutposts)
                    {
                        var tpNode = new AtlasTreeNodeVm
                        {
                            NodeType = "Topic",
                            Id = tp.Id,
                            Icon = "📍",
                            DisplayLabel = $"{tp.Name} ({tp.Competencies.Count} komp.)",
                            LabelBrush = new SolidColorBrush(Color.FromRgb(224, 224, 224)),
                            Entity = tp
                        };
                        chNode.Children.Add(tpNode);
                    }

                    rNode.Children.Add(chNode);
                }

                roots.Add(rNode);
            }

            AtlasTreeView.ItemsSource = roots;
            HideAllNodeEditors();
        }

        private void HideAllNodeEditors()
        {
            NodePlaceholderText.Visibility = Visibility.Visible;
            RegionEditorPanel.Visibility = Visibility.Collapsed;
            ChapterEditorPanel.Visibility = Visibility.Collapsed;
            TopicEditorPanel.Visibility = Visibility.Collapsed;
        }

        private void AtlasTreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            _selectedTreeNode = e.NewValue as AtlasTreeNodeVm;
            HideAllNodeEditors();
            if (_selectedTreeNode == null) return;

            NodePlaceholderText.Visibility = Visibility.Collapsed;

            if (_selectedTreeNode.NodeType == "Region" && _selectedTreeNode.Entity is UnitRegion region)
            {
                RegionEditorPanel.Visibility = Visibility.Visible;
                RegionNameBox.Text = region.Name;
                RegionDescBox.Text = region.Description ?? "";
                RegionFreezeDatePicker.SelectedDate = region.FreezeAtDate?.ToLocalTime();
                RegionIsFrozenCheck.IsChecked = region.IsFrozen;
                RegionEnforceLinearOrderCheck.IsChecked = region.EnforceLinearOrder;

                // Załaduj sprawdziany do ComboBoxa
                using var db = new AppDbContext();
                var worksQuery = db.WrittenWorks.AsQueryable();
                if (region.SchoolClassId.HasValue) worksQuery = worksQuery.Where(w => w.SchoolClassId == region.SchoolClassId.Value);
                else if (SelectedFilterClassId.HasValue) worksQuery = worksQuery.Where(w => w.SchoolClassId == SelectedFilterClassId.Value);

                var options = new List<SummaryWorkOption>
                {
                    new SummaryWorkOption { WrittenWorkId = null, DisplayName = "(brak powiązanego sprawdzianu)" }
                };
                options.AddRange(worksQuery
                    .OrderByDescending(w => w.DateWritten)
                    .ToList()
                    .Select(w => new SummaryWorkOption
                    {
                        WrittenWorkId = w.Id,
                        DisplayName = $"{w.Title} ({w.WorkType}, {(w.DateWritten.HasValue ? w.DateWritten.Value.ToString("dd.MM.yyyy") : "brak daty")})"
                    }));

                RegionSummaryWorkCombo.ItemsSource = options;
                RegionSummaryWorkCombo.SelectedItem = options.FirstOrDefault(o => o.WrittenWorkId == region.SummaryWrittenWorkId) ?? options[0];

                // Etap 3: ustaw domyślną klasę w sekcji Ekspedycji Klasowej i załaduj podgląd
                int? preferredClassId = region.SchoolClassId ?? SelectedFilterClassId;
                var preferredClass = preferredClassId.HasValue
                    ? _classes.FirstOrDefault(c => c.Id == preferredClassId.Value)
                    : _classes.FirstOrDefault();
                if (preferredClass != null)
                {
                    RegionExpeditionClassCombo.SelectedItem = preferredClass;
                }
                LoadRegionExpeditionPanel(region);
            }
            else if (_selectedTreeNode.NodeType == "Chapter" && _selectedTreeNode.Entity is ChapterZone chapter)
            {
                ChapterEditorPanel.Visibility = Visibility.Visible;
                ChapterNameBox.Text = chapter.Name;
                ChapterDescBox.Text = chapter.Description ?? "";
                ChapterEnforceLinearOrderCheck.IsChecked = chapter.EnforceLinearOrder;
            }
            else if (_selectedTreeNode.NodeType == "Topic" && _selectedTreeNode.Entity is TopicOutpost topic)
            {
                TopicEditorPanel.Visibility = Visibility.Visible;
                TopicNameBox.Text = topic.Name;
                TopicMinutesBox.Text = topic.EstimatedMinutes?.ToString() ?? "";
                RefreshTopicCompetenciesGrid(topic.Id);
                ClearCompetencyForm();
            }
        }

        private void AddRegion_Click(object sender, RoutedEventArgs e)
        {
            var created = _atlasService.SaveUnitRegion(new UnitRegion
            {
                Name = "Nowy Dział",
                SchoolClassId = SelectedFilterClassId
            });
            ReloadAllData();
        }

        private void AddChapter_Click(object sender, RoutedEventArgs e)
        {
            int? regionId = _selectedTreeNode?.NodeType switch
            {
                "Region" => _selectedTreeNode.Id,
                "Chapter" => ((ChapterZone)_selectedTreeNode.Entity).UnitRegionId,
                "Topic" => ((TopicOutpost)_selectedTreeNode.Entity).ChapterZone?.UnitRegionId,
                _ => null
            };

            if (!regionId.HasValue)
            {
                MessageBox.Show("Wybierz najpierw Dział w drzewie.", "Brak wyboru", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _atlasService.SaveChapterZone(new ChapterZone { UnitRegionId = regionId.Value, Name = "Nowy Rozdział" });
            ReloadAllData();
        }

        private void AddTopic_Click(object sender, RoutedEventArgs e)
        {
            int? chapterId = _selectedTreeNode?.NodeType switch
            {
                "Chapter" => _selectedTreeNode.Id,
                "Topic" => ((TopicOutpost)_selectedTreeNode.Entity).ChapterZoneId,
                _ => null
            };

            if (!chapterId.HasValue)
            {
                MessageBox.Show("Wybierz najpierw Rozdział w drzewie.", "Brak wyboru", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _atlasService.SaveTopicOutpost(new TopicOutpost { ChapterZoneId = chapterId.Value, Name = "Nowy Temat", EstimatedMinutes = 45 });
            ReloadAllData();
        }

        private void DeleteSelectedNode_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedTreeNode == null) return;
            if (MessageBox.Show($"Czy na pewno usunąć '{_selectedTreeNode.DisplayLabel}' oraz wszystkie podrzędne elementy?", "Potwierdzenie", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            if (_selectedTreeNode.NodeType == "Region") _atlasService.DeleteUnitRegion(_selectedTreeNode.Id);
            else if (_selectedTreeNode.NodeType == "Chapter") _atlasService.DeleteChapterZone(_selectedTreeNode.Id);
            else if (_selectedTreeNode.NodeType == "Topic") _atlasService.DeleteTopicOutpost(_selectedTreeNode.Id);

            ReloadAllData();
        }

        private void SaveRegion_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedTreeNode?.Entity is not UnitRegion region) return;
            region.Name = string.IsNullOrWhiteSpace(RegionNameBox.Text) ? "Dział" : RegionNameBox.Text.Trim();
            region.Description = string.IsNullOrWhiteSpace(RegionDescBox.Text) ? null : RegionDescBox.Text.Trim();
            region.SummaryWrittenWorkId = (RegionSummaryWorkCombo.SelectedItem as SummaryWorkOption)?.WrittenWorkId;
            region.FreezeAtDate = RegionFreezeDatePicker.SelectedDate?.ToUniversalTime();
            bool frozen = RegionIsFrozenCheck.IsChecked == true;
            region.IsFrozen = frozen;
            region.EnforceLinearOrder = RegionEnforceLinearOrderCheck.IsChecked == true;

            _atlasService.SaveUnitRegion(region);
            _atlasService.SetUnitRegionFrozen(region.Id, frozen, region.FreezeAtDate);
            SaveRegionExpeditionCore(region, showMessage: false);
            ReloadAllData();
            MessageBox.Show("Zapisano ustawienia działu oraz konfigurację ekspedycji.", "Atlas", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void RegionExpeditionClassCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            if (_selectedTreeNode?.Entity is UnitRegion region)
            {
                LoadRegionExpeditionPanel(region);
            }
        }

        private void LoadRegionExpeditionPanel(UnitRegion region)
        {
            if (RegionExpeditionClassCombo.SelectedItem is not SchoolClass sc)
            {
                RegionExpeditionEnabledCheck.IsChecked = false;
                RegionExpeditionTargetBox.Text = "80";
                RegionExpeditionBadgeBox.Text = $"Odkrywcy: {region.Name}";
                RegionExpeditionPreviewBar.Value = 0;
                RegionExpeditionPreviewText.Text = "Dodaj klasę, aby skonfigurować wspólną ekspedycję.";
                return;
            }

            var exp = _atlasService.GetClassExpedition(sc.Id, region.Id);
            RegionExpeditionEnabledCheck.IsChecked = exp?.IsEnabled ?? false;
            RegionExpeditionTargetBox.Text = (exp?.TargetPercent ?? 80).ToString(CultureInfo.InvariantCulture);
            RegionExpeditionBadgeBox.Text = exp?.RewardBadgeLabel ?? $"Odkrywcy: {region.Name}";

            var preview = _atlasService.GetClassExpeditionProgressPreview(sc.Id, region.Id);
            RegionExpeditionPreviewBar.Value = Math.Clamp(preview.CurrentPercent, 0, 100);
            string sourceTag = preview.FromCloudCache ? "dane z Supabase" : "wyliczenie lokalne";
            string statusTag = preview.CompletedExpedition ? " • ✓ CEL OSIĄGNIĘTY" : "";
            string rodoNote = preview.ActiveParticipantsCount < 3
                ? " (w MatApp ukryte dokładne % — RODO < 3 aktywnych uczniów)"
                : "";

            RegionExpeditionPreviewText.Text =
                $"Klasa {sc.Name} ({sourceTag}): odsłonięto {preview.CurrentPercent:0.#}% • pozostała mgła: {preview.RemainingFogPercent:0.#}% • cel: {preview.TargetPercent}% • aktywni uczniowie: {preview.ActiveParticipantsCount}{statusTag}{rodoNote}";
        }

        private void SaveRegionExpedition_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedTreeNode?.Entity is not UnitRegion region) return;
            SaveRegionExpeditionCore(region, showMessage: true);
            LoadRegionExpeditionPanel(region);
        }

        private void SaveRegionExpeditionCore(UnitRegion region, bool showMessage)
        {
            if (RegionExpeditionClassCombo.SelectedItem is not SchoolClass sc) return;

            bool isEnabled = RegionExpeditionEnabledCheck.IsChecked == true;
            if (!int.TryParse(RegionExpeditionTargetBox.Text.Trim(), out int targetPct))
            {
                targetPct = 80;
            }
            targetPct = Math.Clamp(targetPct, 1, 100);

            string badge = RegionExpeditionBadgeBox.Text.Trim();
            string expTitle = $"Ekspedycja: {region.Name}";
            DateTime? deadline = region.SummaryWrittenWork?.DateWritten;

            _atlasService.SaveClassExpedition(
                sc.Id,
                region.Id,
                expTitle,
                targetPct,
                isEnabled,
                string.IsNullOrWhiteSpace(badge) ? null : badge,
                deadline);

            if (showMessage)
            {
                MessageBox.Show(
                    $"Zapisano ustawienia ekspedycji klasowej dla klasy {sc.Name} (dział „{region.Name}”, cel {targetPct}%, {(isEnabled ? "włączona" : "wyłączona")}).",
                    "Ekspedycja klasowa",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        private void SaveChapter_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedTreeNode?.Entity is not ChapterZone chapter) return;
            chapter.Name = string.IsNullOrWhiteSpace(ChapterNameBox.Text) ? "Rozdział" : ChapterNameBox.Text.Trim();
            chapter.Description = string.IsNullOrWhiteSpace(ChapterDescBox.Text) ? null : ChapterDescBox.Text.Trim();
            chapter.EnforceLinearOrder = ChapterEnforceLinearOrderCheck.IsChecked == true;
            _atlasService.SaveChapterZone(chapter);
            ReloadAllData();
        }

        private void ManageLinearOverrides_Click(object sender, RoutedEventArgs e)
        {
            int? regionId = null;
            int? chapterId = null;
            string scopeTitle = string.Empty;

            if (_selectedTreeNode?.Entity is UnitRegion reg)
            {
                regionId = reg.Id;
                scopeTitle = $"Dział: {reg.Name}";
            }
            else if (_selectedTreeNode?.Entity is ChapterZone ch)
            {
                regionId = ch.UnitRegionId;
                chapterId = ch.Id;
                scopeTitle = $"Rozdział: {ch.Name}";
            }
            else
            {
                return;
            }

            var win = new Window
            {
                Title = $"Wyjątki kolejności liniowej — {scopeTitle}",
                Width = 540,
                Height = 460,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                Foreground = new SolidColorBrush(Color.FromRgb(224, 224, 224))
            };

            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new TextBlock
            {
                Text = $"{scopeTitle}\nZaznaczeni uczniowie mogą swobodnie wybierać tematy mimo wymuszonej kolejności.",
                Foreground = new SolidColorBrush(Color.FromRgb(189, 189, 189)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            using var db = new AppDbContext();
            var studentsQuery = db.Students.Include(s => s.SchoolClass).AsQueryable();
            if (SelectedFilterClassId.HasValue)
            {
                studentsQuery = studentsQuery.Where(s => s.SchoolClassId == SelectedFilterClassId.Value);
            }
            var students = studentsQuery
                .OrderBy(s => s.SchoolClass.Name)
                .ThenBy(s => s.JournalNumber)
                .ToList();

            var existingOverrides = _atlasService.GetStudentPathOverrides(SelectedFilterClassId)
                .Where(o => o.UnitRegionId == regionId && o.ChapterZoneId == chapterId)
                .ToDictionary(o => o.StudentId);

            var checkMap = new List<(Student Student, CheckBox Check)>();
            var listPanel = new StackPanel();
            foreach (var st in students)
            {
                bool bypassed = existingOverrides.TryGetValue(st.Id, out var ov) && ov.BypassLinearOrder;
                var cb = new CheckBox
                {
                    Content = $"[{st.SchoolClass?.Name}] #{st.JournalNumber} {st.FullName}",
                    IsChecked = bypassed,
                    Foreground = new SolidColorBrush(Color.FromRgb(224, 224, 224)),
                    Margin = new Thickness(4, 4, 4, 4)
                };
                checkMap.Add((st, cb));
                listPanel.Children.Add(cb);
            }

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = listPanel,
                Background = new SolidColorBrush(Color.FromRgb(37, 37, 38)),
                Padding = new Thickness(8)
            };
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            var saveBtn = new Button
            {
                Content = "💾 Zapisz wyjątki",
                Height = 30,
                Padding = new Thickness(14, 0, 14, 0),
                Background = new SolidColorBrush(Color.FromRgb(0, 105, 92)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand
            };
            saveBtn.Click += (_, _) =>
            {
                foreach (var (st, cb) in checkMap)
                {
                    bool wantsBypass = cb.IsChecked == true;
                    bool hadOverride = existingOverrides.TryGetValue(st.Id, out var prev);
                    if (wantsBypass)
                    {
                        _atlasService.SetStudentPathOverride(st.Id, regionId, chapterId, true, "Zwolnienie nauczyciela z kolejności liniowej");
                    }
                    else if (hadOverride && prev != null)
                    {
                        _atlasService.DeleteStudentPathOverride(prev.Id);
                    }
                }
                win.DialogResult = true;
                win.Close();
            };

            var cancelBtn = new Button
            {
                Content = "Anuluj",
                Height = 30,
                Padding = new Thickness(14, 0, 14, 0),
                Cursor = Cursors.Hand
            };
            cancelBtn.Click += (_, _) => win.Close();

            btnPanel.Children.Add(saveBtn);
            btnPanel.Children.Add(cancelBtn);
            Grid.SetRow(btnPanel, 2);
            root.Children.Add(btnPanel);

            win.Content = root;
            win.ShowDialog();
        }

        private void SaveTopic_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedTreeNode?.Entity is not TopicOutpost topic) return;
            topic.Name = string.IsNullOrWhiteSpace(TopicNameBox.Text) ? "Temat" : TopicNameBox.Text.Trim();
            topic.EstimatedMinutes = int.TryParse(TopicMinutesBox.Text.Trim(), out int mins) ? mins : null;
            _atlasService.SaveTopicOutpost(topic);
            ReloadAllData();
        }

        private void RefreshTopicCompetenciesGrid(int topicOutpostId)
        {
            TopicCompetenciesGrid.ItemsSource = _atlasService.GetAllCompetencies(topicOutpostId: topicOutpostId);
        }

        private void TopicCompetenciesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TopicCompetenciesGrid.SelectedItem is Competency c)
            {
                _editingCompetency = c;
                CompCodeBox.Text = c.Code;
                CompNameBox.Text = c.Name;
                CompExamPriorityCheck.IsChecked = c.IsExamPriority;
                foreach (ComboBoxItem item in CompLevelCombo.Items)
                {
                    if (item.Tag?.ToString() == ((int)c.DifficultyLevel).ToString())
                    {
                        CompLevelCombo.SelectedItem = item;
                        break;
                    }
                }
            }
        }

        private void ClearCompetencyForm()
        {
            _editingCompetency = null;
            CompCodeBox.Text = "";
            CompNameBox.Text = "";
            CompExamPriorityCheck.IsChecked = false;
            CompLevelCombo.SelectedIndex = 0;
        }

        private void ClearCompetencyForm_Click(object sender, RoutedEventArgs e) => ClearCompetencyForm();

        private void SaveCompetency_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedTreeNode?.Entity is not TopicOutpost topic) return;
            string code = CompCodeBox.Text.Trim().ToUpperInvariant();
            string name = CompNameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Podaj kod (np. FK-01-L1) i nazwę kompetencji.", "Walidacja", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            int levelInt = int.TryParse((CompLevelCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int l) ? l : 1;
            var model = _editingCompetency ?? new Competency { TopicOutpostId = topic.Id };
            model.Code = code;
            model.Name = name;
            model.TopicOutpostId = topic.Id;
            model.DifficultyLevel = (DifficultyLevel)levelInt;
            model.IsExamPriority = CompExamPriorityCheck.IsChecked == true;

            try
            {
                _atlasService.SaveCompetency(model);
                RefreshTopicCompetenciesGrid(topic.Id);
                ClearCompetencyForm();
                LoadMissionsAndPdfsTab();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Błąd zapisu kompetencji", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void DeleteCompetency_Click(object sender, RoutedEventArgs e)
        {
            if (_editingCompetency == null || _selectedTreeNode?.Entity is not TopicOutpost topic) return;
            if (MessageBox.Show($"Usunąć kompetencję '{_editingCompetency.Code}'?", "Potwierdzenie", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            _atlasService.DeleteCompetency(_editingCompetency.Id);
            RefreshTopicCompetenciesGrid(topic.Id);
            ClearCompetencyForm();
            LoadMissionsAndPdfsTab();
        }

        // =====================================================================
        // ZAKŁADKA 2: MISJE A/B/C, ZADANIA + LATARNIA I MATERIAŁY PDF
        // =====================================================================

        private void LoadMissionsAndPdfsTab()
        {
            var pdfs = _atlasService.GetPdfMaterials(SelectedFilterClassId);
            PdfMaterialsListBox.ItemsSource = pdfs;

            var pdfComboItems = new List<PdfMaterial> { new PdfMaterial { Id = 0, Title = "(brak PDF)" } };
            pdfComboItems.AddRange(pdfs);
            MissionPdfCombo.ItemsSource = pdfComboItems;
            if (MissionPdfCombo.SelectedIndex < 0) MissionPdfCombo.SelectedIndex = 0;

            var competencies = _atlasService.GetAllCompetencies();
            var compOptions = competencies.Select(c => new CompetencyComboOption
            {
                CompetencyId = c.Id,
                TopicOutpostId = c.TopicOutpostId,
                DisplayLabel = $"[{c.Code}] {c.Name} (Poz. {(int)c.DifficultyLevel})"
            }).ToList();
            MissionCompetencyCombo.ItemsSource = compOptions;

            var regions = _atlasService.GetAtlasTree(SelectedFilterClassId);
            var missions = regions
                .SelectMany(r => r.ChapterZones)
                .SelectMany(c => c.TopicOutposts)
                .SelectMany(t => t.Missions)
                .Select(m => new MissionListOption
                {
                    Mission = m,
                    DisplayLabel = $"{(m.IsPublished ? "🌐" : "📝")} [{ShortMissionType(m.MissionType)}] {m.Title}{(m.IsOnExam ? " ⭐" : "")}"
                }).ToList();

            MissionsListBox.ItemsSource = missions;
        }

        private static string ShortMissionType(MissionType type) => type switch
        {
            MissionType.TypeA_Material => "Typ A",
            MissionType.TypeB_NotebookCheckpoints => "Typ B",
            _ => "Typ C"
        };

        private void MissionsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (MissionsListBox.SelectedItem is not MissionListOption opt) return;
            _selectedMission = _atlasService.GetMissionWithTasks(opt.Mission.Id);
            if (_selectedMission == null) return;

            MissionTitleBox.Text = _selectedMission.Title;
            SelectComboByTag(MissionTypeCombo, ((int)_selectedMission.MissionType).ToString());
            SelectComboByTag(MissionLevelCombo, ((int)_selectedMission.DifficultyLevel).ToString());
            MissionPageFromBox.Text = _selectedMission.PageFrom?.ToString() ?? "";
            MissionPageToBox.Text = _selectedMission.PageTo?.ToString() ?? "";
            MissionIsOnExamCheck.IsChecked = _selectedMission.IsOnExam;
            MissionIsPublishedCheck.IsChecked = _selectedMission.IsPublished;

            if (MissionCompetencyCombo.ItemsSource is List<CompetencyComboOption> comps)
            {
                MissionCompetencyCombo.SelectedItem = comps.FirstOrDefault(c => c.CompetencyId == _selectedMission.CompetencyId);
            }
            if (MissionPdfCombo.ItemsSource is List<PdfMaterial> pdfs)
            {
                MissionPdfCombo.SelectedItem = pdfs.FirstOrDefault(p => p.Id == (_selectedMission.PdfMaterialId ?? 0)) ?? pdfs[0];
            }

            MissionTasksGrid.ItemsSource = _selectedMission.Tasks;
            ClearMissionTaskForm();
        }

        private void NewMission_Click(object sender, RoutedEventArgs e)
        {
            _selectedMission = null;
            MissionsListBox.SelectedItem = null;
            MissionTitleBox.Text = "";
            MissionPageFromBox.Text = "";
            MissionPageToBox.Text = "";
            MissionIsOnExamCheck.IsChecked = false;
            MissionIsPublishedCheck.IsChecked = false;
            MissionTasksGrid.ItemsSource = null;
            ClearMissionTaskForm();
            MissionTitleBox.Focus();
        }

        private void SaveMission_Click(object sender, RoutedEventArgs e)
        {
            string title = MissionTitleBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                MessageBox.Show("Podaj tytuł misji.", "Walidacja", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (MissionCompetencyCombo.SelectedItem is not CompetencyComboOption compOpt)
            {
                MessageBox.Show("Wybierz kompetencję dla tej misji (dodaj ją najpierw w zakładce Hierarchia).", "Walidacja", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var model = _selectedMission ?? new Mission();
            model.Title = title;
            model.MissionType = (MissionType)GetComboTagInt(MissionTypeCombo, 3);
            model.DifficultyLevel = (DifficultyLevel)GetComboTagInt(MissionLevelCombo, 1);
            model.CompetencyId = compOpt.CompetencyId;
            model.TopicOutpostId = compOpt.TopicOutpostId;
            var selPdf = MissionPdfCombo.SelectedItem as PdfMaterial;
            model.PdfMaterialId = selPdf != null && selPdf.Id > 0 ? selPdf.Id : null;
            model.PageFrom = int.TryParse(MissionPageFromBox.Text.Trim(), out int pf) ? pf : null;
            model.PageTo = int.TryParse(MissionPageToBox.Text.Trim(), out int pt) ? pt : null;
            model.IsOnExam = MissionIsOnExamCheck.IsChecked == true;
            model.IsPublished = MissionIsPublishedCheck.IsChecked == true;

            try
            {
                _selectedMission = _atlasService.SaveMission(model);
                LoadMissionsAndPdfsTab();
                MessageBox.Show("Misja zapisana!", "Atlas", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Błąd zapisu misji", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void DeleteMission_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedMission == null) return;
            if (MessageBox.Show($"Usunąć misję '{_selectedMission.Title}' wraz z jej zadaniami?", "Potwierdzenie", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            _atlasService.DeleteMission(_selectedMission.Id);
            NewMission_Click(sender, e);
            LoadMissionsAndPdfsTab();
        }

        private void AddPdfMaterial_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Pliki PDF (*.pdf)|*.pdf",
                Title = "Wybierz plik PDF dla Atlasu"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                string targetFolder = PdfFileResolver.GetDefaultPdfsDirectory();
                string origName = System.IO.Path.GetFileName(dlg.FileName);
                string savedName = PdfFileResolver.GenerateUniquePdfFileName(targetFolder, origName);
                string destPath = System.IO.Path.Combine(targetFolder, savedName);
                System.IO.File.Copy(dlg.FileName, destPath, overwrite: true);

                _atlasService.SavePdfMaterial(new PdfMaterial
                {
                    Title = System.IO.Path.GetFileNameWithoutExtension(origName),
                    FileName = origName,
                    LocalFilePath = destPath,
                    SchoolClassId = SelectedFilterClassId,
                    IsPublished = true
                });

                LoadMissionsAndPdfsTab();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd dodawania PDF: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DeletePdfMaterial_Click(object sender, RoutedEventArgs e)
        {
            if (PdfMaterialsListBox.SelectedItem is not PdfMaterial pdf) return;
            if (MessageBox.Show($"Usunąć materiał PDF '{pdf.Title}' z Atlasu?", "Potwierdzenie", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            _atlasService.DeletePdfMaterial(pdf.Id);
            LoadMissionsAndPdfsTab();
        }

        private void ShowMarginHeatmap_Click(object sender, RoutedEventArgs e)
        {
            var pdf = PdfMaterialsListBox.SelectedItem as PdfMaterial
                ?? (MissionPdfCombo.SelectedItem is PdfMaterial selected && selected.Id > 0 ? selected : null);

            if (pdf == null)
            {
                MessageBox.Show("Wybierz najpierw materiał PDF na liście po lewej stronie.", "Heatmapa Marginesu", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? selectedClassName = SelectedFilterClassId.HasValue
                ? _classes.FirstOrDefault(c => c.Id == SelectedFilterClassId.Value)?.Name
                : null;

            var win = new Window
            {
                Title = $"Heatmapa Marginesu — {pdf.Title}",
                Width = 650,
                Height = 520,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                Foreground = new SolidColorBrush(Color.FromRgb(224, 224, 224))
            };

            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var headerStack = new StackPanel();
            headerStack.Children.Add(new TextBlock
            {
                Text = $"📍 {pdf.Title}",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(77, 182, 172))
            });
            headerStack.Children.Add(new TextBlock
            {
                Text = "100% anonimowy rozkład pytań klasy z widoku atlas_margin_heatmap_view (brak danych identyfikujących uczniów).",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(170, 170, 170)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(headerStack, 0);
            headerGrid.Children.Add(headerStack);

            var refreshBtn = new Button
            {
                Content = "☁ Odśwież z chmury",
                Height = 28,
                Padding = new Thickness(12, 0, 12, 0),
                Background = new SolidColorBrush(Color.FromRgb(0, 105, 92)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(refreshBtn, 1);
            headerGrid.Children.Add(refreshBtn);
            Grid.SetRow(headerGrid, 0);
            root.Children.Add(headerGrid);

            var contentPanel = new StackPanel();
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = contentPanel,
                Background = new SolidColorBrush(Color.FromRgb(37, 37, 38)),
                Padding = new Thickness(10)
            };
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            void RenderHeatmap()
            {
                contentPanel.Children.Clear();
                var clusters = _atlasService.GetMarginHeatmapForPdf(pdf, selectedClassName);
                if (!clusters.Any())
                {
                    contentPanel.Children.Add(new TextBlock
                    {
                        Text = "Brak zarejestrowanych pinezek dla tego PDF-a.\nGdy uczniowie oznaczą niezrozumiałe fragmenty w MatApp, po synchronizacji pojawią się tutaj zbiorcze statystyki stron.",
                        Foreground = new SolidColorBrush(Color.FromRgb(160, 160, 160)),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(6, 18, 6, 6),
                        FontStyle = FontStyles.Italic
                    });
                    return;
                }

                var pageGroups = clusters
                    .GroupBy(c => c.PageNumber)
                    .Select(g => new
                    {
                        PageNumber = g.Key,
                        TotalPins = g.Sum(x => x.PinCount),
                        FormulaCount = g.Sum(x => x.FormulaCount),
                        TransitionCount = g.Sum(x => x.TransitionCount),
                        DefinitionCount = g.Sum(x => x.DefinitionCount),
                        Clusters = g.OrderByDescending(x => x.PinCount).ThenBy(x => x.CenterYPercent).ToList()
                    })
                    .OrderByDescending(x => x.TotalPins)
                    .ThenBy(x => x.PageNumber)
                    .ToList();

                foreach (var pg in pageGroups)
                {
                    var card = new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(62, 62, 66)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(10),
                        Margin = new Thickness(0, 0, 0, 8)
                    };

                    var stack = new StackPanel();
                    string pinWord = pg.TotalPins == 1 ? "pinezka" : (pg.TotalPins >= 2 && pg.TotalPins <= 4 ? "pinezki" : "pinezek");
                    stack.Children.Add(new TextBlock
                    {
                        Text = $"Strona {pg.PageNumber} — {pg.TotalPins} {pinWord}",
                        FontSize = 14,
                        FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush(Color.FromRgb(255, 183, 77))
                    });

                    var catParts = new List<string>();
                    if (pg.FormulaCount > 0) catParts.Add($"Wzór: {pg.FormulaCount}");
                    if (pg.TransitionCount > 0) catParts.Add($"Przejście: {pg.TransitionCount}");
                    if (pg.DefinitionCount > 0) catParts.Add($"Definicja: {pg.DefinitionCount}");
                    int otherCount = pg.TotalPins - pg.FormulaCount - pg.TransitionCount - pg.DefinitionCount;
                    if (otherCount > 0) catParts.Add($"Inne: {otherCount}");

                    if (catParts.Any())
                    {
                        stack.Children.Add(new TextBlock
                        {
                            Text = string.Join("  •  ", catParts),
                            FontSize = 11.5,
                            Foreground = new SolidColorBrush(Color.FromRgb(128, 222, 234)),
                            Margin = new Thickness(0, 2, 0, 6)
                        });
                    }

                    foreach (var cl in pg.Clusters)
                    {
                        string zoneLabel = cl.CenterYPercent < 33 ? "Góra strony" : cl.CenterYPercent < 67 ? "Środek strony" : "Dół strony";
                        string anchorPart = !string.IsNullOrWhiteSpace(cl.ParagraphAnchor) ? $" ({cl.ParagraphAnchor})" : "";
                        string clWord = cl.PinCount == 1 ? "pinezka" : (cl.PinCount >= 2 && cl.PinCount <= 4 ? "pinezki" : "pinezek");
                        stack.Children.Add(new TextBlock
                        {
                            Text = $"  • {zoneLabel} [y≈{Math.Round(cl.CenterYPercent)}%, x≈{Math.Round(cl.CenterXPercent)}%]{anchorPart} — {cl.PinCount} {clWord} (klasa {cl.ClassName})",
                            FontSize = 12,
                            Foreground = new SolidColorBrush(Color.FromRgb(210, 210, 210)),
                            Margin = new Thickness(0, 1, 0, 1),
                            TextWrapping = TextWrapping.Wrap
                        });
                    }

                    card.Child = stack;
                    contentPanel.Children.Add(card);
                }
            }

            refreshBtn.Click += async (_, _) =>
            {
                refreshBtn.IsEnabled = false;
                refreshBtn.Content = "Pobieranie...";
                try
                {
                    var sync = new CloudSyncService();
                    if (sync.IsConfigured)
                    {
                        await sync.FetchAtlasMarginHeatmapAsync();
                    }
                    RenderHeatmap();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Nie udało się odświeżyć heatmapy z chmury: {ex.Message}", "Błąd sieci", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                finally
                {
                    refreshBtn.IsEnabled = true;
                    refreshBtn.Content = "☁ Odśwież z chmury";
                }
            };

            var closeBtn = new Button
            {
                Content = "Zamknij",
                Width = 100,
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0),
                Cursor = Cursors.Hand
            };
            closeBtn.Click += (_, _) => win.Close();
            Grid.SetRow(closeBtn, 2);
            root.Children.Add(closeBtn);

            RenderHeatmap();
            win.Content = root;
            win.ShowDialog();
        }

        private void MissionTasksGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (MissionTasksGrid.SelectedItem is not MissionTask task) return;
            _editingMissionTask = task;
            SelectComboByTag(TaskFormatCombo, ((int)task.TaskFormat).ToString());
            TaskPdfRefBox.Text = task.PdfTaskReference ?? "";
            TaskExpectedAnswerBox.Text = task.ExpectedAnswer ?? "";
            TaskToleranceBox.Text = task.NumericTolerance?.ToString(CultureInfo.InvariantCulture) ?? "0.01";
            TaskPromptBox.Text = task.Prompt;
            TaskPayloadJsonBox.Text = task.PayloadJson ?? "";
            TaskHint1Box.Text = task.HintLevel1_Direction ?? "";
            TaskHint2Box.Text = task.HintLevel2_FormulaOrStep ?? "";
            TaskHint3Box.Text = task.HintLevel3_WorkedExample ?? "";
            PopulateMicroCheckForm(task.MicroCheckJson);
        }

        private void PopulateMicroCheckForm(string? microCheckJson)
        {
            ClearMicroCheckForm();
            if (string.IsNullOrWhiteSpace(microCheckJson)) return;
            try
            {
                var dto = AtlasDataService.DeserializePayload<MicroCheckPayloadDto>(microCheckJson);
                if (dto == null || string.IsNullOrWhiteSpace(dto.Question)) return;

                MicroCheckQuestionBox.Text = dto.Question;
                SelectComboByTag(MicroCheckKindCombo, string.IsNullOrWhiteSpace(dto.Kind) ? "what_if" : dto.Kind);
                MicroCheckTimeBox.Text = (dto.TimeLimitSeconds > 0 ? dto.TimeLimitSeconds : 15).ToString(CultureInfo.InvariantCulture);

                var optA = dto.Options.FirstOrDefault(o => string.Equals(o.Key, "A", StringComparison.OrdinalIgnoreCase)) ?? dto.Options.ElementAtOrDefault(0);
                var optB = dto.Options.FirstOrDefault(o => string.Equals(o.Key, "B", StringComparison.OrdinalIgnoreCase)) ?? dto.Options.ElementAtOrDefault(1);
                var optC = dto.Options.FirstOrDefault(o => string.Equals(o.Key, "C", StringComparison.OrdinalIgnoreCase)) ?? dto.Options.ElementAtOrDefault(2);

                MicroCheckOptABox.Text = optA?.Text ?? "";
                MicroCheckOptBBox.Text = optB?.Text ?? "";
                MicroCheckOptCBox.Text = optC?.Text ?? "";

                MicroCheckCorrectA.IsChecked = optA?.IsCorrect == true || (optB?.IsCorrect != true && optC?.IsCorrect != true);
                MicroCheckCorrectB.IsChecked = optB?.IsCorrect == true;
                MicroCheckCorrectC.IsChecked = optC?.IsCorrect == true;

                MicroCheckExpander.IsExpanded = true;
            }
            catch
            {
                ClearMicroCheckForm();
            }
        }

        private void ClearMicroCheckForm()
        {
            MicroCheckQuestionBox.Text = "";
            SelectComboByTag(MicroCheckKindCombo, "what_if");
            MicroCheckTimeBox.Text = "15";
            MicroCheckOptABox.Text = "";
            MicroCheckOptBBox.Text = "";
            MicroCheckOptCBox.Text = "";
            MicroCheckCorrectA.IsChecked = true;
            MicroCheckExpander.IsExpanded = false;
        }

        private string? BuildMicroCheckJsonFromForm()
        {
            string q = MicroCheckQuestionBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(q)) return null;

            var options = new List<MultipleChoiceOptionDto>();
            if (!string.IsNullOrWhiteSpace(MicroCheckOptABox.Text))
            {
                options.Add(new MultipleChoiceOptionDto { Key = "A", Text = MicroCheckOptABox.Text.Trim(), IsCorrect = MicroCheckCorrectA.IsChecked == true });
            }
            if (!string.IsNullOrWhiteSpace(MicroCheckOptBBox.Text))
            {
                options.Add(new MultipleChoiceOptionDto { Key = "B", Text = MicroCheckOptBBox.Text.Trim(), IsCorrect = MicroCheckCorrectB.IsChecked == true });
            }
            if (!string.IsNullOrWhiteSpace(MicroCheckOptCBox.Text))
            {
                options.Add(new MultipleChoiceOptionDto { Key = "C", Text = MicroCheckOptCBox.Text.Trim(), IsCorrect = MicroCheckCorrectC.IsChecked == true });
            }

            if (options.Count < 2)
            {
                throw new InvalidOperationException("Dla pytania mikro-weryfikacji podaj co najmniej dwie opcje odpowiedzi (np. A i B).");
            }
            if (!options.Any(o => o.IsCorrect))
            {
                options[0].IsCorrect = true;
            }

            string kind = (MicroCheckKindCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "what_if";
            int limitSec = int.TryParse(MicroCheckTimeBox.Text.Trim(), out int sec) ? Math.Clamp(sec, 10, 30) : 15;

            return AtlasDataService.SerializePayload(new MicroCheckPayloadDto
            {
                Kind = kind,
                Question = q,
                TimeLimitSeconds = limitSec,
                Options = options
            });
        }

        private void ClearMissionTaskForm()
        {
            _editingMissionTask = null;
            TaskPdfRefBox.Text = "";
            TaskExpectedAnswerBox.Text = "";
            TaskToleranceBox.Text = "0.01";
            TaskPromptBox.Text = "";
            TaskPayloadJsonBox.Text = "";
            TaskHint1Box.Text = "";
            TaskHint2Box.Text = "";
            TaskHint3Box.Text = "";
            ClearMicroCheckForm();
        }

        private void ClearMissionTaskForm_Click(object sender, RoutedEventArgs e) => ClearMissionTaskForm();

        private void InsertPayloadTemplate_Click(object sender, RoutedEventArgs e)
        {
            var fmt = (MissionTaskFormat)GetComboTagInt(TaskFormatCombo, 3);
            TaskPayloadJsonBox.Text = fmt switch
            {
                MissionTaskFormat.ComprehensionQuestion => AtlasDataService.SerializePayload(new ComprehensionQuestionPayloadDto
                {
                    Options = new List<MultipleChoiceOptionDto>
                    {
                        new() { Key = "A", Text = "Poprawny wniosek z tekstu", IsCorrect = true },
                        new() { Key = "B", Text = "Błędny wniosek", IsCorrect = false, ErrorTag = "ERR_CONCEPT" }
                    },
                    Explanation = "Wynika bezpośrednio z definicji na podanej stronie PDF."
                }),
                MissionTaskFormat.NotebookCheckpoint => AtlasDataService.SerializePayload(new NotebookCheckpointsPayloadDto
                {
                    Checkpoints = new List<NotebookCheckpointStepDto>
                    {
                        new() { Order = 1, Label = "Delta (Δ)", ExpectedValue = "16", Tolerance = 0.01, IsFinal = false },
                        new() { Order = 2, Label = "x1", ExpectedValue = "-1", Tolerance = 0.01, IsFinal = false },
                        new() { Order = 3, Label = "x2", ExpectedValue = "3", Tolerance = 0.01, IsFinal = true }
                    }
                }),
                MissionTaskFormat.NumericCheckpoint => AtlasDataService.SerializePayload(new NumericCheckpointPayloadDto
                {
                    AcceptedExpressions = new List<string> { "3/4", "0.75" },
                    Unit = null,
                    RequireExactForm = false
                }),
                MissionTaskFormat.StepOrderOrErrorDetection => AtlasDataService.SerializePayload(new StepOrderOrErrorDetectionPayloadDto
                {
                    Mode = "error_detection",
                    Steps = new List<StepOrderOrErrorItemDto>
                    {
                        new() { Id = "s1", Text = "2(x - 3) = 10", CorrectOrder = 1, IsErrorLine = false },
                        new() { Id = "s2", Text = "2x - 3 = 10", CorrectOrder = 2, IsErrorLine = true, ErrorTag = "ERR_DISTRIBUTIVE", CorrectionHint = "Zapomniano pomnożyć -3 przez 2." },
                        new() { Id = "s3", Text = "2x = 13", CorrectOrder = 3, IsErrorLine = false }
                    }
                }),
                _ => AtlasDataService.SerializePayload(new MultipleChoiceWithErrorTagsPayloadDto
                {
                    AllowMultipleCorrect = false,
                    Options = new List<MultipleChoiceOptionDto>
                    {
                        new() { Key = "A", Text = "Poprawna odpowiedź", IsCorrect = true },
                        new() { Key = "B", Text = "Błąd znaku", IsCorrect = false, ErrorTag = "ERR_SIGN", Feedback = "Sprawdź znak przy przenoszeniu na drugą stronę." },
                        new() { Key = "C", Text = "Błąd wzoru skróconego mnożenia", IsCorrect = false, ErrorTag = "ERR_FORMULA" },
                        new() { Key = "D", Text = "Błąd rachunkowy", IsCorrect = false, ErrorTag = "ERR_ARITHMETIC" }
                    }
                })
            };
        }

        private void SaveMissionTask_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedMission == null)
            {
                MessageBox.Show("Wybierz lub zapisz najpierw misję.", "Brak misji", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(TaskPromptBox.Text))
            {
                MessageBox.Show("Wpisz treść pytania/zadania.", "Walidacja", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var model = _editingMissionTask ?? new MissionTask
            {
                MissionId = _selectedMission.Id,
                OrderIndex = (_selectedMission.Tasks?.Count ?? 0) + 1
            };

            model.MissionId = _selectedMission.Id;
            model.TaskFormat = (MissionTaskFormat)GetComboTagInt(TaskFormatCombo, 3);
            model.PdfTaskReference = string.IsNullOrWhiteSpace(TaskPdfRefBox.Text) ? null : TaskPdfRefBox.Text.Trim();
            model.ExpectedAnswer = string.IsNullOrWhiteSpace(TaskExpectedAnswerBox.Text) ? null : TaskExpectedAnswerBox.Text.Trim();
            model.NumericTolerance = double.TryParse(TaskToleranceBox.Text.Trim().Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double tol) ? tol : null;
            model.Prompt = TaskPromptBox.Text.Trim();
            model.PayloadJson = string.IsNullOrWhiteSpace(TaskPayloadJsonBox.Text) ? null : TaskPayloadJsonBox.Text.Trim();
            model.HintLevel1_Direction = string.IsNullOrWhiteSpace(TaskHint1Box.Text) ? null : TaskHint1Box.Text.Trim();
            model.HintLevel2_FormulaOrStep = string.IsNullOrWhiteSpace(TaskHint2Box.Text) ? null : TaskHint2Box.Text.Trim();
            model.HintLevel3_WorkedExample = string.IsNullOrWhiteSpace(TaskHint3Box.Text) ? null : TaskHint3Box.Text.Trim();

            try
            {
                model.MicroCheckJson = BuildMicroCheckJsonFromForm();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Mikro-weryfikacja", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _atlasService.SaveMissionTask(model);
            _selectedMission = _atlasService.GetMissionWithTasks(_selectedMission.Id);
            MissionTasksGrid.ItemsSource = _selectedMission?.Tasks;
            ClearMissionTaskForm();
        }

        private void DeleteMissionTask_Click(object sender, RoutedEventArgs e)
        {
            if (_editingMissionTask == null || _selectedMission == null) return;
            _atlasService.DeleteMissionTask(_editingMissionTask.Id);
            _selectedMission = _atlasService.GetMissionWithTasks(_selectedMission.Id);
            MissionTasksGrid.ItemsSource = _selectedMission?.Tasks;
            ClearMissionTaskForm();
        }

        // =====================================================================
        // ZAKŁADKA 3: POLITYKA RODO KLASY I ZSYNCHRONIZOWANY POSTĘP
        // =====================================================================

        private void RodoClassCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => LoadRodoTab();

        private void LoadRodoTab()
        {
            if (RodoClassCombo.SelectedItem is not SchoolClass sc) return;

            var policy = _atlasService.GetOrCreateClassRankingSettings(sc.Id);
            RodoRankingEnabledCheck.IsChecked = policy.IsRankingEnabled;
            SelectComboByTag(RodoPrivacyModeCombo, ((int)policy.AllowedPrivacyMode).ToString());

            // Odświeżamy lokalnie Rekonesanse z prac pisemnych dla bieżącej klasy (lekka operacja SQLite)
            _atlasService.GenerateOrRefreshRetakeReconsFromWrittenWorks(sc.Id);

            var snapshots = _atlasService.GetClassWeeklySnapshots(sc.Id);
            var latestSnapByStudent = snapshots
                .GroupBy(s => s.StudentId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.WeekStartDate).First());

            var classRecons = _atlasService.GetRetakeRecons(sc.Id)
                .Where(r => r.Status != RetakeReconStatus.Archived)
                .GroupBy(r => r.StudentId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedAt).ToList());

            var classFlags = _atlasService.GetClassTelemetryFlags(sc.Id)
                .GroupBy(f => f.StudentId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var classDiscrepancies = _atlasService.AnalyzeClassExamTrainingDiscrepancies(sc.Id)
                .GroupBy(d => d.StudentId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var classArenaSessions = _atlasService.GetClassArenaSessions(sc.Id, maxRows: 80);
            var arenasByStudent = classArenaSessions
                .GroupBy(a => a.StudentId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CompletedAt).ToList());

            using var db = new AppDbContext();
            var classStudents = db.Students
                .Where(s => s.SchoolClassId == sc.Id)
                .OrderBy(s => s.JournalNumber)
                .ToList();

            var readyBg = new SolidColorBrush(Color.FromRgb(22, 68, 56));
            var readyBorder = new SolidColorBrush(Color.FromRgb(52, 211, 153));
            var readyFg = new SolidColorBrush(Color.FromRgb(167, 243, 208));
            var activeBg = new SolidColorBrush(Color.FromRgb(38, 43, 66));
            var activeBorder = new SolidColorBrush(Color.FromRgb(129, 140, 248));
            var activeFg = new SolidColorBrush(Color.FromRgb(199, 210, 254));
            var mutedFg = new SolidColorBrush(Color.FromRgb(138, 138, 138));
            var infoAmber = new SolidColorBrush(Color.FromRgb(255, 193, 102));
            var infoCyan = new SolidColorBrush(Color.FromRgb(128, 222, 234));

            var rows = new List<ClassProgressRowVm>();

            foreach (var st in classStudents)
            {
                latestSnapByStudent.TryGetValue(st.Id, out var snap);
                classRecons.TryGetValue(st.Id, out var stRecons);
                classFlags.TryGetValue(st.Id, out var stFlags);
                classDiscrepancies.TryGetValue(st.Id, out var stDiscrepancies);
                arenasByStudent.TryGetValue(st.Id, out var stArenas);

                stRecons ??= new List<RetakeRecon>();
                stFlags ??= new List<StudentTelemetryFlag>();
                stDiscrepancies ??= new List<AtlasDataService.DiscrepancyInsight>();
                stArenas ??= new List<ArenaSession>();

                var latestArena = stArenas.FirstOrDefault();
                string latestArenaDisplay = latestArena != null
                    ? $"{FormatArenaModeLabel(latestArena.Mode)} • {Math.Round(latestArena.ScorePercent)}%"
                    : "—";
                string latestArenaTooltip = latestArena != null
                    ? $"Ostatnia Arena ({latestArena.CompletedAt.ToLocalTime():dd.MM.yyyy HH:mm}): {FormatArenaScope(latestArena)}\nTryb: {FormatArenaModeLabel(latestArena.Mode)} • Wynik: {latestArena.CorrectTasks}/{latestArena.TotalTasks} ({latestArena.ScorePercent:0.#}%)\nNajsłabsze kompetencje: {ExtractArenaWeakCompetenciesLabel(latestArena.BreakdownJson)}"
                    : "Brak ukończonych sesji Areny Bossa.";
                Brush latestArenaBrush = latestArena == null
                    ? mutedFg
                    : latestArena.ScorePercent >= 80
                        ? readyFg
                        : latestArena.ScorePercent >= 50
                            ? infoAmber
                            : new SolidColorBrush(Color.FromRgb(252, 165, 165));

                var stRodo = _atlasService.GetStudentRankingSettings(st.Id);
                string rodoLabel = stRodo == null
                    ? "Prywatny (domyślny)"
                    : stRodo.PrivacyMode switch
                    {
                        RankingPrivacyMode.AnonymousAlias => $"Anonimowy ({stRodo.DisplayAlias ?? "auto"})",
                        RankingPrivacyMode.ClassLeaderboardOptIn => "Jawny (zgoda)",
                        _ => "Prywatny"
                    };

                // Status Rekonesansu Poprawkowego (Gotowy do poprawy / W trakcie / brak)
                var readyRecon = stRecons.FirstOrDefault(r =>
                    r.Status == RetakeReconStatus.ReadyForRetake ||
                    (r.RequiredMissionsCount > 0 && r.CompletedMissionsCount >= r.RequiredMissionsCount));
                var activeRecon = stRecons.FirstOrDefault();

                string reconDisplay = readyRecon != null
                    ? "✓ Gotowy do poprawy"
                    : activeRecon != null
                        ? $"W trakcie ({activeRecon.CompletedMissionsCount}/{activeRecon.RequiredMissionsCount})"
                        : "—";

                string reconTooltip = readyRecon != null
                    ? $"Ukończony Rekonesans dla: {readyRecon.WrittenWork?.Title ?? "pracy pisemnej"} ({readyRecon.CompletedMissionsCount}/{readyRecon.RequiredMissionsCount} misji)."
                    : activeRecon != null
                        ? $"Aktywny Rekonesans dla: {activeRecon.WrittenWork?.Title ?? "pracy pisemnej"} ({activeRecon.CompletedMissionsCount}/{activeRecon.RequiredMissionsCount} misji)."
                        : "Brak aktywnej ścieżki Rekonesansu Poprawkowego.";

                // Neutralne sygnały analityczne (flagi z chmury + rozbieżność trening vs sprawdzian)
                var neutralMessages = new List<string>();
                foreach (var d in stDiscrepancies)
                {
                    neutralMessages.Add(d.NeutralLabel);
                }
                foreach (var f in stFlags.Where(x => !x.IsReviewedByTeacher))
                {
                    string label = FormatNeutralTelemetryFlag(f);
                    if (!neutralMessages.Contains(label)) neutralMessages.Add(label);
                }

                bool hasSignals = neutralMessages.Count > 0;
                string shortSignal = !hasSignals
                    ? "—"
                    : neutralMessages.Count == 1
                        ? neutralMessages[0]
                        : $"{neutralMessages[0]} (+{neutralMessages.Count - 1})";

                string tooltipSignal = !hasSignals
                    ? "Brak sygnałów analitycznych."
                    : "Neutralne obserwacje (wyłącznie do wglądu nauczyciela):\n• " + string.Join("\n• ", neutralMessages) + "\n\nKliknij dwukrotnie wiersz, aby zobaczyć pełny raport ucznia.";

                rows.Add(new ClassProgressRowVm
                {
                    StudentId = st.Id,
                    JournalNumber = st.JournalNumber,
                    StudentName = st.FullName,
                    WeekStartDisplay = snap != null ? snap.WeekStartDate.ToString("dd.MM.yyyy") : "—",
                    WeeklyPoints = snap?.WeeklyPoints ?? 0,
                    WeeklyPointsDisplay = snap != null ? snap.WeeklyPoints.ToString("0.#", CultureInfo.InvariantCulture) : "—",
                    MissionsCompletedCount = snap?.MissionsCompletedCount ?? 0,
                    CompetenciesMasteredCount = snap?.CompetenciesMasteredCount ?? 0,
                    IndependenceDisplay = snap != null ? $"{Math.Round(snap.AverageIndependenceScore * 100)}%" : "—",
                    MedalsDisplay = snap != null ? $"{snap.BronzeMedalsCount}/{snap.SilverMedalsCount}/{snap.GoldMedalsCount}" : "0/0/0",
                    ReconStatusDisplay = reconDisplay,
                    ReconTooltip = reconTooltip,
                    ReconBadgeBackground = readyRecon != null ? readyBg : activeRecon != null ? activeBg : Brushes.Transparent,
                    ReconBadgeBorder = readyRecon != null ? readyBorder : activeRecon != null ? activeBorder : Brushes.Transparent,
                    ReconBadgeForeground = readyRecon != null ? readyFg : activeRecon != null ? activeFg : mutedFg,
                    ReconBadgeWeight = readyRecon != null ? FontWeights.Bold : FontWeights.Normal,
                    AnalyticsIcon = hasSignals ? "ℹ" : "",
                    AnalyticsShortDisplay = shortSignal,
                    AnalyticsTooltip = tooltipSignal,
                    AnalyticsForeground = hasSignals
                        ? (stDiscrepancies.Any() ? infoAmber : infoCyan)
                        : mutedFg,
                    RodoModeDisplay = rodoLabel,
                    LatestArenaDisplay = latestArenaDisplay,
                    LatestArenaTooltip = latestArenaTooltip,
                    LatestArenaForeground = latestArenaBrush,
                    StoredFlags = stFlags,
                    Discrepancies = stDiscrepancies,
                    Recons = stRecons,
                    ArenaSessions = stArenas
                });
            }

            ClassProgressGrid.ItemsSource = rows;

            ClassArenaSessionsGrid.ItemsSource = classArenaSessions
                .Take(25)
                .Select(a => new ArenaSessionRowVm
                {
                    CompletedAtDisplay = a.CompletedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    StudentLabel = a.Student != null ? $"#{a.Student.JournalNumber} {a.Student.FullName}" : "Uczeń",
                    ScopeDisplay = FormatArenaScope(a),
                    ModeDisplay = FormatArenaModeLabel(a.Mode) + (a.IsFrozenPractice ? " (Arch.)" : ""),
                    ScoreDisplay = $"{a.ScorePercent:0.#}% ({a.CorrectTasks}/{a.TotalTasks})",
                    WeakCompetenciesDisplay = ExtractArenaWeakCompetenciesLabel(a.BreakdownJson)
                })
                .ToList();
        }

        private static string FormatArenaModeLabel(ArenaMode mode) => mode switch
        {
            ArenaMode.Training => "Trening",
            ArenaMode.Trial => "Próba",
            ArenaMode.Mastery => "Mistrzostwo",
            _ => "Arena"
        };

        private static string FormatArenaScope(ArenaSession session)
        {
            string regionName = session.UnitRegion?.Name ?? "Dział";
            return session.ChapterZone != null
                ? $"Strażnik: {session.ChapterZone.Name} ({regionName})"
                : $"Twierdza: {regionName}";
        }

        private static string ExtractArenaWeakCompetenciesLabel(string? breakdownJson)
        {
            if (string.IsNullOrWhiteSpace(breakdownJson)) return "Brak braków";
            try
            {
                var payload = AtlasDataService.DeserializePayload<ArenaBreakdownPayloadDto>(breakdownJson);
                if (payload == null) return "—";

                var weakSet = payload.WeakCompetencyIds?.ToHashSet() ?? new HashSet<Guid>();
                var weakComps = payload.ByCompetency
                    .Where(c => weakSet.Contains(c.CompetencyId) || c.ScorePercent < 70)
                    .OrderBy(c => c.ScorePercent)
                    .Select(c => $"{c.CompetencyCode} ({Math.Round(c.ScorePercent)}%)")
                    .ToList();

                return weakComps.Any() ? string.Join(", ", weakComps) : "✓ Brak słabych punktów";
            }
            catch
            {
                return "—";
            }
        }

        private static string FormatNeutralTelemetryFlag(StudentTelemetryFlag flag) => flag.FlagType switch
        {
            TelemetryFlagType.FrequentAppSwitching => "Częste przełączanie aplikacji",
            TelemetryFlagType.UnnaturalPace => "Nietypowo szybkie tempo rozwiązania",
            TelemetryFlagType.ExamTrainingDiscrepancy => "Rozbieżność między treningiem a pracą pisemną",
            TelemetryFlagType.MicroCheckFailurePattern => "Niespójność w szybkich kontrolach zrozumienia",
            _ => "Sygnał analityczny"
        };

        private static string ExtractTaskLabelFromFlagDetails(string? detailsJson, Dictionary<Guid, string> taskInfoBySyncId)
        {
            if (string.IsNullOrWhiteSpace(detailsJson)) return string.Empty;
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(detailsJson);
                if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object) return string.Empty;

                if (doc.RootElement.TryGetProperty("missionTaskId", out var taskIdProp) &&
                    taskIdProp.ValueKind == System.Text.Json.JsonValueKind.String &&
                    Guid.TryParse(taskIdProp.GetString(), out Guid taskSyncId))
                {
                    if (taskInfoBySyncId.TryGetValue(taskSyncId, out var label))
                    {
                        return label;
                    }
                    return $"Zad. {taskSyncId.ToString("N")[..6]}";
                }
            }
            catch
            {
                // Ignoruj uszkodzony JSON szczegółów
            }
            return string.Empty;
        }

        private void ClassProgressGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ClassProgressGrid.SelectedItem is ClassProgressRowVm row)
            {
                OpenStudentAnalyticsDialog(row);
            }
        }

        private void ShowStudentAnalyticsReport_Click(object sender, RoutedEventArgs e)
        {
            if (ClassProgressGrid.SelectedItem is not ClassProgressRowVm row)
            {
                MessageBox.Show("Wybierz ucznia z tabeli powyżej, aby otworzyć raport indywidualny.", "Raport ucznia", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            OpenStudentAnalyticsDialog(row);
        }

        private void OpenStudentAnalyticsDialog(ClassProgressRowVm row)
        {
            var win = new Window
            {
                Title = $"Raport indywidualny — #{row.JournalNumber} {row.StudentName}",
                Width = 600,
                Height = 490,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = new SolidColorBrush(Color.FromRgb(30, 30, 30)),
                Foreground = new SolidColorBrush(Color.FromRgb(224, 224, 224))
            };

            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            header.Children.Add(new TextBlock
            {
                Text = $"#{row.JournalNumber} {row.StudentName}",
                FontSize = 17,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(77, 182, 172))
            });
            header.Children.Add(new TextBlock
            {
                Text = $"Samodzielność: {row.IndependenceDisplay}  •  Medale B/S/Z: {row.MedalsDisplay}  •  RODO: {row.RodoModeDisplay}",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            var body = new StackPanel();

            // Sekcja 1: Rekonesans Poprawkowy
            body.Children.Add(new TextBlock
            {
                Text = "🧭 Rekonesans Poprawkowy (Operacja Powrót)",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(128, 222, 234)),
                Margin = new Thickness(0, 0, 0, 6)
            });

            if (!row.Recons.Any())
            {
                body.Children.Add(new TextBlock
                {
                    Text = "Brak aktywnych ścieżek Rekonesansu dla tego ucznia.",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                    Margin = new Thickness(0, 0, 0, 12)
                });
            }
            else
            {
                foreach (var rec in row.Recons)
                {
                    bool isReady = rec.Status == RetakeReconStatus.ReadyForRetake
                        || (rec.RequiredMissionsCount > 0 && rec.CompletedMissionsCount >= rec.RequiredMissionsCount);
                    var weak = AtlasDataService.DeserializePayload<List<WeakCompetencyEntryDto>>(rec.WeakCompetenciesJson)
                        ?? new List<WeakCompetencyEntryDto>();
                    string weakSummary = weak.Any()
                        ? string.Join(", ", weak.Select(w => $"{w.CompetencyCode} (Poz. {string.Join("/", w.LostLevels)})"))
                        : "Brak szczegółów kompetencji";

                    var card = new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(37, 37, 38)),
                        BorderBrush = isReady
                            ? new SolidColorBrush(Color.FromRgb(52, 211, 153))
                            : new SolidColorBrush(Color.FromRgb(70, 75, 95)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(10),
                        Margin = new Thickness(0, 0, 0, 8)
                    };
                    var st = new StackPanel();
                    st.Children.Add(new TextBlock
                    {
                        Text = $"{rec.WrittenWork?.Title ?? "Praca pisemna"}  —  {(isReady ? "✓ Gotowy do poprawy" : $"W trakcie ({rec.CompletedMissionsCount}/{rec.RequiredMissionsCount})")}",
                        FontWeight = FontWeights.Bold,
                        Foreground = isReady ? new SolidColorBrush(Color.FromRgb(167, 243, 208)) : Brushes.White
                    });
                    st.Children.Add(new TextBlock
                    {
                        Text = $"Zakres do domknięcia: {weakSummary}",
                        FontSize = 11.5,
                        Foreground = new SolidColorBrush(Color.FromRgb(185, 185, 185)),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 3, 0, 0)
                    });
                    card.Child = st;
                    body.Children.Add(card);
                }
            }

            // Sekcja 1B: Ostatnie sesje Areny Bossa (Raport Kartografa)
            body.Children.Add(new TextBlock
            {
                Text = "⚔ Ostatnie sesje Areny Bossa (Raport Kartografa)",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 183, 77)),
                Margin = new Thickness(0, 6, 0, 6)
            });

            if (!row.ArenaSessions.Any())
            {
                body.Children.Add(new TextBlock
                {
                    Text = "Brak zsynchronizowanych sesji Areny Bossa dla tego ucznia.",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150)),
                    Margin = new Thickness(0, 0, 0, 10)
                });
            }
            else
            {
                foreach (var arena in row.ArenaSessions.Take(6))
                {
                    string weakLabel = ExtractArenaWeakCompetenciesLabel(arena.BreakdownJson);
                    string frozenNote = arena.IsFrozenPractice ? " • [Archiwum]" : "";
                    var arenaCard = new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(37, 37, 38)),
                        BorderBrush = arena.ScorePercent >= 80
                            ? new SolidColorBrush(Color.FromRgb(52, 211, 153))
                            : new SolidColorBrush(Color.FromRgb(140, 105, 50)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(9),
                        Margin = new Thickness(0, 0, 0, 6)
                    };
                    var ast = new StackPanel();
                    ast.Children.Add(new TextBlock
                    {
                        Text = $"{FormatArenaScope(arena)}  —  {FormatArenaModeLabel(arena.Mode)}: {arena.ScorePercent:0.#}% ({arena.CorrectTasks}/{arena.TotalTasks}){frozenNote}",
                        FontWeight = FontWeights.Bold,
                        FontSize = 12,
                        Foreground = Brushes.White,
                        TextWrapping = TextWrapping.Wrap
                    });
                    ast.Children.Add(new TextBlock
                    {
                        Text = $"Data: {arena.CompletedAt.ToLocalTime():dd.MM.yyyy HH:mm}  •  Samodzielność: {Math.Round(arena.IndependenceScore * 100)}%  •  Słabe punkty: {weakLabel}",
                        FontSize = 11.5,
                        Foreground = new SolidColorBrush(Color.FromRgb(190, 190, 190)),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 3, 0, 0)
                    });
                    arenaCard.Child = ast;
                    body.Children.Add(arenaCard);
                }
            }

            // Sekcja 2: Neutralne sygnały analityczne
            body.Children.Add(new TextBlock
            {
                Text = "ℹ Neutralne sygnały analityczne (tylko do wglądu nauczyciela)",
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(255, 193, 102)),
                Margin = new Thickness(0, 8, 0, 6)
            });

            if (!row.Discrepancies.Any() && !row.StoredFlags.Any())
            {
                body.Children.Add(new TextBlock
                {
                    Text = "Brak zarejestrowanych sygnałów ani rozbieżności trening–sprawdzian.",
                    FontSize = 12,
                    Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 150))
                });
            }
            else
            {
                foreach (var disc in row.Discrepancies)
                {
                    body.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(42, 38, 30)),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(140, 105, 50)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(8),
                        Margin = new Thickness(0, 0, 0, 6),
                        Child = new TextBlock
                        {
                            Text = $"• {disc.NeutralLabel}",
                            FontSize = 12,
                            Foreground = new SolidColorBrush(Color.FromRgb(255, 224, 160)),
                            TextWrapping = TextWrapping.Wrap
                        }
                    });
                }

                // Rozwiązujemy nazwy/numery zadań misji na podstawie missionTaskId z DetailsJson
                // oraz grupujemy identyczne wpisy, by dwa zadania z tej samej misji o tej samej minucie nie wyglądały jak duplikaty
                var taskInfoBySyncId = new Dictionary<Guid, string>();
                var missionIdsForFlags = row.StoredFlags
                    .Where(f => f.MissionId.HasValue)
                    .Select(f => f.MissionId!.Value)
                    .Distinct()
                    .ToList();
                if (missionIdsForFlags.Any())
                {
                    using var taskDb = new AppDbContext();
                    var tasksForFlags = taskDb.MissionTasks
                        .Where(t => missionIdsForFlags.Contains(t.MissionId))
                        .Select(t => new { t.SyncId, t.OrderIndex, t.PdfTaskReference, t.Prompt })
                        .ToList();
                    foreach (var t in tasksForFlags)
                    {
                        string shortPrompt = string.IsNullOrWhiteSpace(t.Prompt)
                            ? ""
                            : (t.Prompt.Length > 42 ? t.Prompt.Substring(0, 42).Trim() + "…" : t.Prompt.Trim());
                        string refPart = !string.IsNullOrWhiteSpace(t.PdfTaskReference)
                            ? $"{t.PdfTaskReference}"
                            : $"Zad. #{t.OrderIndex}";
                        taskInfoBySyncId[t.SyncId] = string.IsNullOrEmpty(shortPrompt)
                            ? refPart
                            : $"{refPart} („{shortPrompt}”)";
                    }
                }

                var groupedFlags = row.StoredFlags
                    .Select(flag =>
                    {
                        string taskLabel = ExtractTaskLabelFromFlagDetails(flag.DetailsJson, taskInfoBySyncId);
                        string timeBucket = flag.DetectedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                        return new
                        {
                            Flag = flag,
                            TaskLabel = taskLabel,
                            TimeBucket = timeBucket,
                            GroupKey = $"{(int)flag.FlagType}|{flag.MissionId?.ToString() ?? ""}|{taskLabel}|{timeBucket}|{flag.IsReviewedByTeacher}"
                        };
                    })
                    .GroupBy(x => x.GroupKey)
                    .Select(g => new
                    {
                        Sample = g.First().Flag,
                        TaskLabel = g.First().TaskLabel,
                        TimeBucket = g.First().TimeBucket,
                        Count = g.Count()
                    })
                    .ToList();

                foreach (var entry in groupedFlags)
                {
                    var flag = entry.Sample;
                    string reviewedTag = flag.IsReviewedByTeacher ? " [przejrzane]" : "";
                    string missionPart = flag.Mission != null ? $" • Misja: {flag.Mission.Title}" : "";
                    string taskPart = !string.IsNullOrEmpty(entry.TaskLabel) ? $" • {entry.TaskLabel}" : "";
                    string countPart = entry.Count > 1 ? $" (×{entry.Count})" : "";
                    body.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Color.FromRgb(37, 37, 38)),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(65, 65, 72)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(5),
                        Padding = new Thickness(8),
                        Margin = new Thickness(0, 0, 0, 6),
                        Child = new TextBlock
                        {
                            Text = $"• {FormatNeutralTelemetryFlag(flag)}{missionPart}{taskPart}{countPart} ({entry.TimeBucket}){reviewedTag}",
                            FontSize = 12,
                            Foreground = flag.IsReviewedByTeacher
                                ? new SolidColorBrush(Color.FromRgb(140, 140, 140))
                                : new SolidColorBrush(Color.FromRgb(215, 215, 215)),
                            TextWrapping = TextWrapping.Wrap
                        }
                    });
                }
            }

            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = body
            };
            Grid.SetRow(scroll, 1);
            root.Children.Add(scroll);

            var footer = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            var unreviewedFlags = row.StoredFlags.Where(f => !f.IsReviewedByTeacher).ToList();
            if (unreviewedFlags.Any())
            {
                var markBtn = new Button
                {
                    Content = "✓ Oznacz flagi jako przejrzane",
                    Height = 28,
                    Padding = new Thickness(12, 0, 12, 0),
                    Background = new SolidColorBrush(Color.FromRgb(0, 105, 92)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Margin = new Thickness(0, 0, 8, 0),
                    Cursor = Cursors.Hand
                };
                markBtn.Click += (_, _) =>
                {
                    foreach (var f in unreviewedFlags) _atlasService.MarkTelemetryFlagReviewed(f.Id, true);
                    LoadRodoTab();
                    win.Close();
                };
                footer.Children.Add(markBtn);
            }

            var closeBtn = new Button
            {
                Content = "Zamknij",
                Width = 95,
                Height = 28,
                Cursor = Cursors.Hand
            };
            closeBtn.Click += (_, _) => win.Close();
            footer.Children.Add(closeBtn);

            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            win.Content = root;
            win.ShowDialog();
        }

        private void SaveClassRodo_Click(object sender, RoutedEventArgs e)
        {
            if (RodoClassCombo.SelectedItem is not SchoolClass sc) return;
            var mode = (RankingPrivacyMode)GetComboTagInt(RodoPrivacyModeCombo, 1);
            bool enabled = RodoRankingEnabledCheck.IsChecked == true;

            _atlasService.UpdateClassRankingSettings(sc.Id, mode, enabled);
            MessageBox.Show($"Zapisano politykę RODO dla klasy {sc.Name}. Pamiętaj o kliknięciu „☁ Synchronizuj Atlas”, aby wysłać ją do MatApp.", "Polityka RODO", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // =====================================================================
        // POMOCNICZE
        // =====================================================================

        private static int GetComboTagInt(ComboBox combo, int fallback) =>
            int.TryParse((combo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int v) ? v : fallback;

        private static void SelectComboByTag(ComboBox combo, string tagValue)
        {
            foreach (ComboBoxItem item in combo.Items)
            {
                if (item.Tag?.ToString() == tagValue)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _atlasService.Dispose();
            _gradebookService.Dispose();
            base.OnClosed(e);
        }
    }
}
