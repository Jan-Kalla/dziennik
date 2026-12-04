using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.EntityFrameworkCore;

namespace GradebookApp
{
    public class RetakeRequestViewModel
    {
        public int RecordId { get; set; }
        public int StudentId { get; set; }
        public int WorkId { get; set; }
        public int ClassId { get; set; }
        public int JournalNumber { get; set; }
        public string StudentName { get; set; } = "";
        public string GroupHeader { get; set; } = "";
        public string RequestedDate { get; set; } = "";
        public string RequestedTime { get; set; } = "";
        public string RequestedNote { get; set; } = "";
        public string DisplaySlotInfo { get; set; } = "";
        public string ReconStatusDisplay { get; set; } = "—";
        public string ReconTooltip { get; set; } = "Brak aktywnej ścieżki Rekonesansu w Atlasie dla tej pracy.";
        public Brush ReconBadgeBackground { get; set; } = Brushes.Transparent;
        public Brush ReconBadgeBorder { get; set; } = Brushes.Transparent;
        public Brush ReconBadgeForeground { get; set; } = new SolidColorBrush(Color.FromRgb(138, 138, 138));
        public FontWeight ReconBadgeWeight { get; set; } = FontWeights.Normal;
    }

    public partial class RetakeRequestsWindow : Window
    {
        public ObservableCollection<RetakeRequestViewModel> Requests { get; set; } = new ObservableCollection<RetakeRequestViewModel>();

        public RetakeRequestsWindow()
        {
            InitializeComponent();
            LoadData();

            Loaded += async (s, e) =>
            {
                await SyncWithCloudAsync(silent: true);
            };
        }

        private async System.Threading.Tasks.Task SyncWithCloudAsync(bool silent = false)
        {
            try
            {
                var syncService = new Services.CloudSyncService();
                if (syncService.IsConfigured)
                {
                    var (added, msg) = await syncService.FetchAndApplyRetakeSignupsAsync();
                    LoadData();
                    (Owner as MainWindow)?.RefreshGlobalCalendar();
                    (Owner as MainWindow)?.MainLessonTabControl?.RefreshDailyView();
                    if (!silent && added > 0)
                    {
                        MessageBox.Show($"Pobrano {added} nowych zgłoszeń z chmury!", "Zapisy na poprawy", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else if (!silent)
                    {
                        MessageBox.Show(msg, "Zapisy na poprawy", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (System.Exception ex)
            {
                if (!silent)
                {
                    MessageBox.Show($"Błąd pobierania zgłoszeń z chmury: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void RefreshFromCloud_Click(object sender, RoutedEventArgs e)
        {
            if (Mouse.RightButton == MouseButtonState.Pressed) return;
            var btn = sender as Button;
            if (btn != null) { btn.IsEnabled = false; btn.Content = "Pobieranie..."; }
            await SyncWithCloudAsync(silent: false);
            if (btn != null) { btn.IsEnabled = true; btn.Content = "☁ Pobierz z chmury"; }
        }

        private void LoadData()
        {
            using (var db = new AppDbContext())
            {
                var records = db.StudentWorkRecords
                    .Include(r => r.Student).ThenInclude(s => s.SchoolClass)
                    .Include(r => r.WrittenWork)
                    .Where(r => r.WantsToRetake)
                    .ToList();

                var studentIds = records.Select(r => r.StudentId).Distinct().ToList();
                var workIds = records.Select(r => r.WrittenWorkId).Distinct().ToList();
                var reconsByKey = db.RetakeRecons
                    .Where(rr => studentIds.Contains(rr.StudentId) && workIds.Contains(rr.WrittenWorkId) && rr.Status != RetakeReconStatus.Archived)
                    .ToList()
                    .GroupBy(rr => (rr.StudentId, rr.WrittenWorkId))
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedAt).First());

                var readyBg = new SolidColorBrush(Color.FromRgb(22, 68, 56));
                var readyBorder = new SolidColorBrush(Color.FromRgb(52, 211, 153));
                var readyFg = new SolidColorBrush(Color.FromRgb(167, 243, 208));
                var activeBg = new SolidColorBrush(Color.FromRgb(38, 43, 66));
                var activeBorder = new SolidColorBrush(Color.FromRgb(129, 140, 248));
                var activeFg = new SolidColorBrush(Color.FromRgb(199, 210, 254));
                var mutedFg = new SolidColorBrush(Color.FromRgb(138, 138, 138));

                var viewModels = records.Select(r =>
                {
                    string datePart = !string.IsNullOrWhiteSpace(r.RequestedSlotDate) ? r.RequestedSlotDate.Trim() : "";
                    string timePart = !string.IsNullOrWhiteSpace(r.RequestedSlotTime) ? r.RequestedSlotTime.Trim() : "";
                    string slotInfo = "";
                    if (!string.IsNullOrEmpty(datePart) && !string.IsNullOrEmpty(timePart))
                    {
                        slotInfo = $"{datePart} ({timePart})";
                    }
                    else if (!string.IsNullOrEmpty(datePart))
                    {
                        slotInfo = datePart;
                    }
                    else if (!string.IsNullOrEmpty(timePart))
                    {
                        slotInfo = timePart;
                    }
                    else
                    {
                        slotInfo = "Brak preferencji (dowolny termin)";
                    }

                    reconsByKey.TryGetValue((r.StudentId, r.WrittenWorkId), out var recon);
                    bool isReady = recon != null && (recon.Status == RetakeReconStatus.ReadyForRetake
                        || (recon.RequiredMissionsCount > 0 && recon.CompletedMissionsCount >= recon.RequiredMissionsCount));

                    string reconText = isReady
                        ? "✓ Gotowy do poprawy"
                        : recon != null
                            ? $"W trakcie ({recon.CompletedMissionsCount}/{recon.RequiredMissionsCount})"
                            : "—";
                    string reconTip = isReady
                        ? $"Uczeń ukończył Rekonesans Poprawkowy w Atlasie ({recon!.CompletedMissionsCount}/{recon.RequiredMissionsCount} misji)."
                        : recon != null
                            ? $"Rekonesans Poprawkowy w toku: ukończono {recon.CompletedMissionsCount} z {recon.RequiredMissionsCount} misji."
                            : "Brak aktywnej ścieżki Rekonesansu w Atlasie dla tej pracy.";

                    return new RetakeRequestViewModel
                    {
                        RecordId = r.Id,
                        StudentId = r.StudentId,
                        WorkId = r.WrittenWorkId,
                        ClassId = r.Student.SchoolClassId,
                        JournalNumber = r.Student.JournalNumber,
                        StudentName = r.Student.FullName,
                        GroupHeader = $"Klasa {r.Student.SchoolClass.Name} | {r.WrittenWork.WorkType.ToUpper()}: {r.WrittenWork.Title}",
                        RequestedDate = datePart,
                        RequestedTime = timePart,
                        RequestedNote = r.RequestedStudentNote?.Trim() ?? "",
                        DisplaySlotInfo = slotInfo,
                        ReconStatusDisplay = reconText,
                        ReconTooltip = reconTip,
                        ReconBadgeBackground = isReady ? readyBg : recon != null ? activeBg : Brushes.Transparent,
                        ReconBadgeBorder = isReady ? readyBorder : recon != null ? activeBorder : Brushes.Transparent,
                        ReconBadgeForeground = isReady ? readyFg : recon != null ? activeFg : mutedFg,
                        ReconBadgeWeight = isReady ? FontWeights.Bold : FontWeights.Normal
                    };
                })
                .OrderBy(v => v.GroupHeader)
                .ThenBy(v => v.JournalNumber)
                .ToList();

                Requests = new ObservableCollection<RetakeRequestViewModel>(viewModels);

                if (EmptyStatePanel != null && RequestsDataGrid != null)
                {
                    EmptyStatePanel.Visibility = viewModels.Any() ? Visibility.Collapsed : Visibility.Visible;
                    RequestsDataGrid.Visibility = viewModels.Any() ? Visibility.Visible : Visibility.Collapsed;
                }

                ICollectionView? cv = CollectionViewSource.GetDefaultView(Requests);
                if (cv != null)
                {
                    cv.GroupDescriptions.Add(new PropertyGroupDescription("GroupHeader"));
                }
                
                if (RequestsDataGrid != null)
                {
                    RequestsDataGrid.ItemsSource = cv;
                }
            }
        }

        // =========================================================================
        // PRZYPISANIE POJEDYNCZEGO UCZNIA Z LISTY
        // =========================================================================
        private void AssignSingleRequest_Click(object sender, RoutedEventArgs e)
        {
            if (Mouse.RightButton == MouseButtonState.Pressed) return;

            if ((sender as FrameworkElement)?.DataContext is RetakeRequestViewModel vm)
            {
                int workId = vm.WorkId;
                int classId = vm.ClassId;
                var studentIds = new List<int> { vm.StudentId };

                using (var db = new AppDbContext())
                {
                    var existingRetake = db.PlannedRetakes
                        .Include(pr => pr.Attendees)
                        .Include(pr => pr.WrittenWork).ThenInclude(w => w.SchoolClass)
                        .FirstOrDefault(pr => pr.WrittenWorkId == workId);

                    if (existingRetake != null)
                    {
                        if (!existingRetake.Attendees.Any(a => a.StudentId == vm.StudentId))
                        {
                            existingRetake.Attendees.Add(new PlannedRetakeStudent { StudentId = vm.StudentId });
                        }

                        var record = db.StudentWorkRecords.FirstOrDefault(r => r.WrittenWorkId == workId && r.StudentId == vm.StudentId);
                        if (record != null)
                        {
                            record.WantsToRetake = false;
                            record.RequestedSlotDate = null;
                            record.RequestedSlotTime = null;
                            record.RequestedStudentNote = null;
                        }
                        db.SaveChanges();

                        try
                        {
                            var syncService = new Services.CloudSyncService();
                            if (syncService.IsConfigured && existingRetake.WrittenWork?.SchoolClass != null)
                            {
                                string className = existingRetake.WrittenWork.SchoolClass.Name;
                                string confirmedDate = existingRetake.Date.ToString("yyyy-MM-dd");
                                string workTitle = existingRetake.WrittenWork?.Title ?? "poprawy";
                                _ = System.Threading.Tasks.Task.Run(() => syncService.ConfirmRetakeForStudentsAsync(
                                    workId,
                                    className,
                                    new List<int> { vm.JournalNumber },
                                    confirmedDate,
                                    existingRetake.Time,
                                    workTitle
                                ));
                            }
                        }
                        catch { }

                        MessageBox.Show(
                            $"Uczeń {vm.StudentName} został pomyślnie dopisany do terminu:\n\n" +
                            $"Praca: {existingRetake.WrittenWork?.Title}\n" +
                            $"Data: {existingRetake.Date:dd.MM.yyyy} ({existingRetake.Time})\n\n" +
                            $"Uczeń otrzymał potwierdzenie w aplikacji MatApp.", 
                            "Uczeń dopisany do terminu", 
                            MessageBoxButton.OK, 
                            MessageBoxImage.Information
                        );
                        LoadData();
                        (Owner as MainWindow)?.RefreshGlobalCalendar();
                        (Owner as MainWindow)?.MainLessonTabControl?.RefreshDailyView();
                    }
                    else
                    {
                        DateTime? preDate = null;
                        string? preTime = null;
                        if (!string.IsNullOrEmpty(vm.RequestedDate) && System.DateTime.TryParse(vm.RequestedDate, out var parsedDate))
                        {
                            preDate = parsedDate;
                            preTime = vm.RequestedTime;
                        }

                        var dialog = new PlanRetakeDialog(classId, null, workId, studentIds, preDate, preTime) { Owner = this };
                        if (dialog.ShowDialog() == true)
                        {
                            var record = db.StudentWorkRecords.FirstOrDefault(r => r.WrittenWorkId == workId && r.StudentId == vm.StudentId);
                            if (record != null)
                            {
                                record.WantsToRetake = false;
                                record.RequestedSlotDate = null;
                                record.RequestedSlotTime = null;
                                record.RequestedStudentNote = null;
                                db.SaveChanges();
                            }
                            LoadData();
                            MessageBox.Show(
                                $"Pomyślnie utworzono termin poprawy dla ucznia {vm.StudentName}.\n" +
                                $"Termin został zapisany w terminarzu, a uczeń otrzymał powiadomienie.", 
                                "Termin zaplanowany", 
                                MessageBoxButton.OK, 
                                MessageBoxImage.Information
                            );
                            (Owner as MainWindow)?.RefreshGlobalCalendar();
                            (Owner as MainWindow)?.MainLessonTabControl?.RefreshDailyView();
                        }
                    }
                }
            }
        }

        // =========================================================================
        // PRZYPISANIE CAŁEJ GRUPY UCZNIÓW DO PRACY
        // =========================================================================
        private void AssignToRetake_Click(object sender, RoutedEventArgs e)
        {
            if (Mouse.RightButton == MouseButtonState.Pressed) return;

            // Pobieramy całą grupę uczniów na podstawie klikniętego nagłówka
            if ((sender as Button)?.DataContext is CollectionViewGroup group)
            {
                var items = group.Items.Cast<RetakeRequestViewModel>().ToList();
                if (!items.Any()) return;

                // Ponieważ wszyscy w grupie należą do tej samej klasy i piszą tę samą pracę, bierzemy parametry z pierwszego:
                int workId = items.First().WorkId;
                int classId = items.First().ClassId;
                string groupTitle = items.First().GroupHeader;
                var studentIds = items.Select(i => i.StudentId).ToList();

                using (var db = new AppDbContext())
                {
                    // Szukamy, czy istnieje już zaplanowana poprawa dla tej pracy
                    var existingRetake = db.PlannedRetakes
                        .Include(pr => pr.Attendees)
                        .Include(pr => pr.WrittenWork).ThenInclude(w => w.SchoolClass)
                        .FirstOrDefault(pr => pr.WrittenWorkId == workId);
                    
                    if (existingRetake != null)
                    {
                        // 1. TERMIN JUŻ ISTNIEJE -> Dopisujemy do istniejącej poprawy
                        int added = 0;
                        foreach(var sId in studentIds)
                        {
                            if (!existingRetake.Attendees.Any(a => a.StudentId == sId))
                            {
                                existingRetake.Attendees.Add(new PlannedRetakeStudent { StudentId = sId });
                                added++;
                            }
                            
                            var record = db.StudentWorkRecords.FirstOrDefault(r => r.WrittenWorkId == workId && r.StudentId == sId);
                            if (record != null)
                            {
                                record.WantsToRetake = false;
                                record.RequestedSlotDate = null;
                                record.RequestedSlotTime = null;
                                record.RequestedStudentNote = null;
                            }
                        }
                        
                        db.SaveChanges();

                        // Automatyczna synchronizacja zatwierdzenia do chmury (powiadomienie dla ucznia)
                        try
                        {
                            var syncService = new Services.CloudSyncService();
                            if (syncService.IsConfigured && existingRetake.WrittenWork?.SchoolClass != null)
                            {
                                string className = existingRetake.WrittenWork.SchoolClass.Name;
                                var jNums = db.Students.Where(s => studentIds.Contains(s.Id)).Select(s => s.JournalNumber).ToList();
                                string confirmedDate = existingRetake.Date.ToString("yyyy-MM-dd");
                                string workTitle = existingRetake.WrittenWork?.Title ?? "poprawy";
                                _ = System.Threading.Tasks.Task.Run(() => syncService.ConfirmRetakeForStudentsAsync(
                                    workId,
                                    className,
                                    jNums,
                                    confirmedDate,
                                    existingRetake.Time,
                                    workTitle
                                ));
                            }
                        }
                        catch { }

                        MessageBox.Show(
                            $"Pomyślnie dopisano uczniów do istniejącego terminu!\n\n" +
                            $"Praca: {existingRetake.WrittenWork?.Title}\n" +
                            $"Termin: {existingRetake.Date:dd.MM.yyyy} ({existingRetake.Time})\n" +
                            $"Liczba dopisanych uczniów: {added} z {studentIds.Count}\n\n" +
                            $"Uczniowie otrzymali potwierdzenie w aplikacji MatApp.", 
                            "Uczniowie przypisani do terminu", 
                            MessageBoxButton.OK, 
                            MessageBoxImage.Information
                        );
                        LoadData();
                        (Owner as MainWindow)?.RefreshGlobalCalendar();
                        (Owner as MainWindow)?.MainLessonTabControl?.RefreshDailyView();
                    }
                    else
                    {
                        DateTime? preDate = null;
                        string? preTime = null;
                        var firstReq = items.FirstOrDefault(i => !string.IsNullOrEmpty(i.RequestedDate));
                        if (firstReq != null && System.DateTime.TryParse(firstReq.RequestedDate, out var parsedDate))
                        {
                            preDate = parsedDate;
                            preTime = firstReq.RequestedTime;
                        }

                        // 2. TERMINU JESZCZE NIE MA -> Otwieramy okno planowania
                        var dialog = new PlanRetakeDialog(classId, null, workId, studentIds, preDate, preTime) { Owner = this };
                        
                        if (dialog.ShowDialog() == true)
                        {
                            var records = db.StudentWorkRecords.Where(r => r.WrittenWorkId == workId && studentIds.Contains(r.StudentId)).ToList();
                            foreach(var r in records)
                            {
                                r.WantsToRetake = false;
                                r.RequestedSlotDate = null;
                                r.RequestedSlotTime = null;
                                r.RequestedStudentNote = null;
                            }
                            
                            db.SaveChanges();
                            LoadData();

                            MessageBox.Show(
                                $"Pomyślnie utworzono nowy termin poprawy!\n\n" +
                                $"{groupTitle}\n" +
                                $"Przypisano {studentIds.Count} uczniów.\n\n" +
                                $"Termin jest już w terminarzu, a uczniowie otrzymali powiadomienie.", 
                                "Termin zaplanowany!", 
                                MessageBoxButton.OK, 
                                MessageBoxImage.Information
                            );

                            (Owner as MainWindow)?.RefreshGlobalCalendar();
                            (Owner as MainWindow)?.MainLessonTabControl?.RefreshDailyView();
                        }
                    }
                }
            }
        }

        private void RemoveRequest_Click(object sender, RoutedEventArgs e)
        {
            if (Mouse.RightButton == MouseButtonState.Pressed) return;

            if ((sender as FrameworkElement)?.DataContext is RetakeRequestViewModel vm)
            {
                if (MessageBox.Show($"Czy na pewno chcesz odrzucić zgłoszenie ucznia {vm.StudentName}?", "Odrzucenie zgłoszenia", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return;
                }

                using (var db = new AppDbContext())
                {
                    var record = db.StudentWorkRecords.Find(vm.RecordId);
                    if (record != null)
                    {
                        record.WantsToRetake = false;
                        record.RequestedSlotDate = null;
                        record.RequestedSlotTime = null;
                        record.RequestedStudentNote = null;
                        db.SaveChanges();
                    }

                    // Usunięcie również z chmury Supabase
                    try
                    {
                        var syncService = new Services.CloudSyncService();
                        if (syncService.IsConfigured)
                        {
                            var student = db.Students.Include(s => s.SchoolClass).FirstOrDefault(s => s.Id == vm.StudentId);
                            if (student != null)
                            {
                                _ = System.Threading.Tasks.Task.Run(() => syncService.CancelOrDeleteRetakeSignupsInCloudAsync(
                                    vm.WorkId,
                                    student.SchoolClass.Name,
                                    new List<int> { student.JournalNumber },
                                    "poprawa"
                                ));
                            }
                        }
                    }
                    catch { }
                }
                LoadData();
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}