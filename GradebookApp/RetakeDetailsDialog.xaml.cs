using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using GradebookApp.ViewModels;
using GradebookApp.Services;

namespace GradebookApp
{
    public partial class RetakeDetailsDialog : Window
    {
        private readonly GradebookDataService _dataService;
        private int _retakeId;
        private int _workId;

        public RetakeDetailsDialog(int retakeId, int workId, string title, List<int> attendeeIds)
        {
            InitializeComponent();
            _dataService = new GradebookDataService();
            _retakeId = retakeId;
            _workId = workId;
            
            TitleTextBlock.Text = title; 
            RefreshData();
        }

        private void RefreshData()
        {
            using (var db = new AppDbContext())
            {
                var retake = db.PlannedRetakes
                    .Include(r => r.Attendees)
                    .Include(r => r.WrittenWork).ThenInclude(w => w.SchoolClass)
                    .FirstOrDefault(r => r.Id == _retakeId);

                if (retake != null)
                {
                    SubTitleTextBlock.Text = $"Data: {retake.Date:dd.MM.yyyy} ({retake.Time}) | Klasa: {retake.WrittenWork?.SchoolClass?.Name} | Zapisanych uczniów: {retake.Attendees.Count}";
                    var attendeeIds = retake.Attendees.Select(a => a.StudentId).ToList();
                    DetailsDataGrid.ItemsSource = new ObservableCollection<RetakeStudentDetailViewModel>(_dataService.GetRetakeStudentDetails(_workId, attendeeIds));
                }
            }
        }

        // Usunięcie ucznia przez przycisk w wierszu
        private void RemoveStudentRow_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is RetakeStudentDetailViewModel vm)
            {
                if (MessageBox.Show($"Czy na pewno chcesz usunąć ucznia {vm.StudentName} z tego terminu poprawy?", "Potwierdzenie usunięcia", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    _dataService.RemoveStudentFromRetake(_retakeId, vm.StudentId);
                    RefreshData();
                    MessageBox.Show($"Uczeń {vm.StudentName} został usunięty z terminu. W aplikacji MatApp termin został odwołany.", "Uczeń usunięty", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        // Błyskawiczne usunięcie ucznia za pomocą Menu Kontekstowego
        private void RemoveStudentContext_Click(object sender, RoutedEventArgs e)
        {
            if (DetailsDataGrid.SelectedItem is RetakeStudentDetailViewModel vm)
            {
                if (MessageBox.Show($"Czy na pewno chcesz usunąć ucznia {vm.StudentName} z tego terminu poprawy?", "Potwierdzenie usunięcia", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    _dataService.RemoveStudentFromRetake(_retakeId, vm.StudentId);
                    RefreshData();
                    MessageBox.Show($"Uczeń {vm.StudentName} został usunięty z terminu. W aplikacji MatApp termin został odwołany.", "Uczeń usunięty", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        // Przycisk edycji / dodawania uczniów do tego terminu
        private void EditAttendees_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new PlanRetakeDialog(null, _retakeId) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                RefreshData();
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
        
        protected override void OnClosed(System.EventArgs e)
        {
            _dataService.Dispose();
            base.OnClosed(e);
        }
    }
}