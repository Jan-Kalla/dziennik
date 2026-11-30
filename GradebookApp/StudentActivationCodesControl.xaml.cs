using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using GradebookApp.Services;
using Microsoft.Win32;

namespace GradebookApp
{
    public class StudentActivationViewModel
    {
        public int JournalNumber { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string ActivationCode { get; set; } = string.Empty;
        public string Status { get; set; } = "active";
        public DateTime? ActivatedAt { get; set; }
        public string DeviceId { get; set; } = string.Empty;
        public bool HasPhone { get; set; }
        public bool HasPc { get; set; }
        public string PhoneName { get; set; } = string.Empty;
        public string PcName { get; set; } = string.Empty;

        public bool HasActivationCode => !string.IsNullOrWhiteSpace(ActivationCode) && ActivationCode != "-";

        public string StatusText
        {
            get
            {
                if (Status == "revoked") return "Unieważniony ❌";
                if ((HasPhone && HasPc) || Status == "both") return "Telefon + PC (2 urządzenia) 📱💻";
                if (HasPhone || Status == "phone_only" || (Status == "used" && !HasPc)) return "Tylko telefon (1 urządzenie) 📱";
                if (HasPc || Status == "pc_only") return "Tylko komputer (1 urządzenie) 💻";
                if (Status == "active" && HasActivationCode)
                    return "Gotowy (oczekuje na ucznia)";
                return "Brak kodu";
            }
        }

        public string DeviceTooltip
        {
            get
            {
                var list = new List<string>();
                if (HasPhone) list.Add($"📱 Telefon: {(string.IsNullOrWhiteSpace(PhoneName) ? "Aktywny smartfon" : PhoneName)}");
                if (HasPc) list.Add($"💻 Komputer: {(string.IsNullOrWhiteSpace(PcName) ? "Aktywny PC/Laptop" : PcName)}");
                return list.Any() ? string.Join("\n", list) : "Brak powiązanych urządzeń";
            }
        }

        public string StatusColor
        {
            get
            {
                if (Status == "revoked") return "#F44336"; // Czerwony
                if ((HasPhone && HasPc) || Status == "both") return "#4CAF50"; // Zielony
                if (HasPhone || HasPc || Status == "phone_only" || Status == "pc_only" || Status == "used") return "#00E5FF"; // Cyan
                if (Status == "active" && HasActivationCode) return "#FFA000"; // Bursztynowy
                return "#888888";
            }
        }

        public string ActivatedAtText => ActivatedAt.HasValue
            ? ActivatedAt.Value.ToLocalTime().ToString("dd.MM.yyyy HH:mm")
            : "-";
    }

    public partial class StudentActivationCodesControl : UserControl
    {
        private readonly CloudSyncService _syncService;
        public ObservableCollection<StudentActivationViewModel> StudentsList { get; set; } = new ObservableCollection<StudentActivationViewModel>();

        public event EventHandler? CloseRequested;

        public StudentActivationCodesControl()
        {
            InitializeComponent();
            _syncService = new CloudSyncService();
            CodesDataGrid.ItemsSource = StudentsList;
            LoadClasses();
        }

        private void LoadClasses()
        {
            using var db = new AppDbContext();
            var classes = db.Classes.OrderBy(c => c.Name).ToList();
            ClassComboBox.ItemsSource = classes;
            if (classes.Any())
            {
                ClassComboBox.SelectedIndex = 0;
            }
        }

        private async void ClassComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            await RefreshCodesAsync();
        }

        private async void RefreshCodes_Click(object sender, RoutedEventArgs e)
        {
            await RefreshCodesAsync();
        }

        private async Task RefreshCodesAsync()
        {
            if (ClassComboBox.SelectedItem is not SchoolClass selectedClass) return;

            StatusTextBlock.Text = $"Pobieranie kodów dla klasy {selectedClass.Name}...";
            StudentsList.Clear();

            try
            {
                using var db = new AppDbContext();
                var dbStudents = db.Students
                    .Where(s => s.SchoolClassId == selectedClass.Id)
                    .OrderBy(s => s.JournalNumber)
                    .ToList();

                List<CloudStudentActivation> cloudActivations = new List<CloudStudentActivation>();
                if (_syncService.IsConfigured)
                {
                    cloudActivations = await _syncService.GetStudentActivationsAsync(selectedClass.Name);
                }

                foreach (var student in dbStudents)
                {
                    var activation = cloudActivations.FirstOrDefault(a => a.JournalNumber == student.JournalNumber);
                    bool hasPhone = false;
                    bool hasPc = false;
                    string phoneName = string.Empty;
                    string pcName = string.Empty;

                    if (!string.IsNullOrWhiteSpace(activation?.DeviceId))
                    {
                        string raw = activation.DeviceId.Trim();
                        if (raw.StartsWith("{"))
                        {
                            try
                            {
                                using var doc = System.Text.Json.JsonDocument.Parse(raw);
                                var root = doc.RootElement;
                                if (root.TryGetProperty("phone", out var p) && p.ValueKind == System.Text.Json.JsonValueKind.Object)
                                {
                                    hasPhone = true;
                                    if (p.TryGetProperty("name", out var pn) && pn.ValueKind == System.Text.Json.JsonValueKind.String)
                                        phoneName = pn.GetString() ?? "";
                                }
                                if (root.TryGetProperty("pc", out var c) && c.ValueKind == System.Text.Json.JsonValueKind.Object)
                                {
                                    hasPc = true;
                                    if (c.TryGetProperty("name", out var cn) && cn.ValueKind == System.Text.Json.JsonValueKind.String)
                                        pcName = cn.GetString() ?? "";
                                }
                            }
                            catch { }
                        }
                        else
                        {
                            // Starszy format: pojedyncze urządzenie (telefon)
                            hasPhone = true;
                            phoneName = "Smartfon (Urządzenie mobilne)";
                        }
                    }

                    StudentsList.Add(new StudentActivationViewModel
                    {
                        JournalNumber = student.JournalNumber,
                        StudentName = student.FullName,
                        ActivationCode = activation?.ActivationCode ?? "-",
                        Status = activation?.Status ?? "none",
                        ActivatedAt = activation?.ActivatedAt,
                        DeviceId = activation?.DeviceId ?? string.Empty,
                        HasPhone = hasPhone,
                        HasPc = hasPc,
                        PhoneName = phoneName,
                        PcName = pcName
                    });
                }

                int activeCount = StudentsList.Count(s => s.HasActivationCode);
                int bothCount = StudentsList.Count(s => (s.HasPhone && s.HasPc) || s.Status == "both");
                int singleCount = StudentsList.Count(s => (s.HasPhone ^ s.HasPc) || s.Status == "phone_only" || s.Status == "pc_only" || (s.Status == "used" && !s.HasPc));
                StatusTextBlock.Text = $"Klasa {selectedClass.Name}: {StudentsList.Count} uczniów | Telefon + PC: {bothCount} | 1 urządzenie: {singleCount} | Oczekuje: {activeCount - bothCount - singleCount}";
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"Błąd: {ex.Message}";
                MessageBox.Show($"Błąd podczas pobierania kodów z chmury: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void GenerateForClass_Click(object sender, RoutedEventArgs e)
        {
            if (ClassComboBox.SelectedItem is not SchoolClass selectedClass) return;

            var result = MessageBox.Show(
                $"Czy chcesz wygenerować kody aktywacyjne dla wszystkich uczniów klasy {selectedClass.Name}?\nIstniejące aktywowane telefony zostaną zachowane, a uczniom bez kodu zostanie przypisany nowy.",
                "Generowanie kodów MatApp",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            StatusTextBlock.Text = "Generowanie i wysyłanie kodów do chmury...";
            try
            {
                await _syncService.GenerateActivationCodesForClassAsync(selectedClass.Id, selectedClass.Name);
                await RefreshCodesAsync();
                MessageBox.Show($"Pomyślnie wygenerowano i zapisano kody dla klasy {selectedClass.Name} w chmurze!", "Gotowe", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = $"Błąd generowania: {ex.Message}";
                MessageBox.Show($"Błąd zapisu w chmurze: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void CopySingleCode_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not StudentActivationViewModel item) return;
            if (!item.HasActivationCode) return;

            Clipboard.SetText(item.ActivationCode);
            StatusTextBlock.Text = $"Skopiowano kod ucznia #{item.JournalNumber} {item.StudentName}: {item.ActivationCode}";

            var token = Guid.NewGuid();
            btn.Tag = token;
            btn.Content = "Skopiowano ✓";
            await Task.Delay(1200);
            if (Equals(btn.Tag, token))
            {
                btn.Content = "Kopiuj";
            }
        }

        private async void RegenerateSingleCode_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is not StudentActivationViewModel item) return;
            if (ClassComboBox.SelectedItem is not SchoolClass selectedClass) return;

            var res = MessageBox.Show(
                $"Czy na pewno chcesz wygenerować NOWY kod dla ucznia:\n#{item.JournalNumber} {item.StudentName}?\n\nUWAGA: Poprzedni kod i przypisanie do urządzenia zostaną natychmiast unieważnione!",
                "Unieważnienie i nowy kod",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (res != MessageBoxResult.Yes) return;

            try
            {
                var newRec = await _syncService.RegenerateActivationCodeForStudentAsync(selectedClass.Name, item.JournalNumber, item.StudentName);
                item.ActivationCode = newRec.ActivationCode;
                item.Status = "active";
                item.ActivatedAt = null;
                item.DeviceId = string.Empty;
                item.HasPhone = false;
                item.HasPc = false;
                item.PhoneName = string.Empty;
                item.PcName = string.Empty;

                await RefreshCodesAsync();
                MessageBox.Show($"Wygenerowano nowy kod dla #{item.JournalNumber} {item.StudentName}:\n{newRec.ActivationCode}\n\nStary kod stracił ważność.", "Sukces", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Błąd regeneracji kodu: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CopyListToClipboard_Click(object sender, RoutedEventArgs e)
        {
            if (ClassComboBox.SelectedItem is not SchoolClass selectedClass || !StudentsList.Any()) return;

            var sb = new StringBuilder();
            sb.AppendLine($"--- KODY AKTYWACYJNE MATAPP - KLASA {selectedClass.Name} ---");
            sb.AppendLine($"Data wygenerowania: {DateTime.Now:dd.MM.yyyy HH:mm}");
            sb.AppendLine();

            foreach (var s in StudentsList)
            {
                sb.AppendLine($"Nr {s.JournalNumber:D2}. {s.StudentName,-25} -> Kod: {s.ActivationCode}");
            }

            Clipboard.SetText(sb.ToString());
            MessageBox.Show($"Skopiowano listę kodów dla {StudentsList.Count} uczniów do schowka!\nMożesz teraz wkleić ją do wiadomości e-mail lub e-dziennika.", "Skopiowano", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void ExportToCsv_Click(object sender, RoutedEventArgs e)
        {
            if (ClassComboBox.SelectedItem is not SchoolClass selectedClass || !StudentsList.Any()) return;

            var sfd = new SaveFileDialog
            {
                FileName = $"kody_matapp_{selectedClass.Name.Replace(" ", "_")}.csv",
                Filter = "Pliki CSV (*.csv)|*.csv"
            };

            if (sfd.ShowDialog() == true)
            {
                var sb = new StringBuilder();
                sb.AppendLine("Klasa;Nr_dziennika;Imie_Nazwisko;Kod_aktywacyjny;Status;Data_aktywacji");
                foreach (var s in StudentsList)
                {
                    sb.AppendLine($"{selectedClass.Name};{s.JournalNumber};{s.StudentName};{s.ActivationCode};{s.Status};{s.ActivatedAtText}");
                }
                File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                MessageBox.Show("Wyeksportowano pomyślnie do pliku CSV!", "Zapisano", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
