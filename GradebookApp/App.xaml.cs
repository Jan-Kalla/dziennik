using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace GradebookApp
{
    public partial class App : Application
    {
        public App()
        {
            this.DispatcherUnhandledException += App_DispatcherUnhandledException;
        }

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (e.Args.Contains("--sync-cloud") || e.Args.Contains("--sync-works"))
            {
                try
                {
                    var syncService = new Services.CloudSyncService();
                    await syncService.SynchronizeWithCloudAsync();
                    System.Console.WriteLine("[CLI] Synchronizacja zakończona pomyślnie.");
                }
                catch (System.Exception ex)
                {
                    System.Console.WriteLine($"[CLI] Błąd: {ex.Message}");
                }
                Shutdown(0);
                return;
            }
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            // Wyciągamy szczegóły błędu (InnerException), które WPF chowa wewnątrz wyjątku XamlParseException
            string errorMessage = e.Exception.Message;
            if (e.Exception.InnerException != null)
            {
                errorMessage += $"\n\nSzczegóły błędu (InnerException):\n{e.Exception.InnerException.Message}";
            }

            MessageBox.Show($"Wystąpił nieoczekiwany błąd:\n\n{errorMessage}\n\nLokalizacja:\n{e.Exception.StackTrace}", 
                            "Błąd aplikacji", 
                            MessageBoxButton.OK, 
                            MessageBoxImage.Error);
            
            e.Handled = true; 
        }
    }
}