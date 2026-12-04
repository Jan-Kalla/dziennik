using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using GradebookApp.Services;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace GradebookApp
{
    public partial class MarginHeatmapWindow : Window
    {
        private sealed class PageOptionItem
        {
            public int PageNumber { get; set; }
            public int PinCount { get; set; }
            public string DisplayText => PinCount > 0
                ? $"Strona {PageNumber}  ({PinCount} {(PinCount == 1 ? "pinezka" : PinCount <= 4 ? "pinezki" : "pinezek")})"
                : $"Strona {PageNumber}";
            public override string ToString() => DisplayText;
        }

        private readonly PdfMaterial _pdfMaterial;
        private readonly AtlasDataService _atlasService;
        private readonly string? _classNameFilter;

        private string? _resolvedPdfPath;
        private PdfDocument? _pdfDocument;
        private int _totalPages = 1;
        private int _currentPage = 1;
        private double _basePageWidth = 595;
        private double _basePageHeight = 842;
        private double _zoomFactor = 1.0;
        private bool _isUpdatingPageCombo = false;

        private List<AtlasDataService.MarginHeatmapClusterDto> _allClusters = new();
        private AtlasDataService.MarginHeatmapClusterDto? _selectedCluster;

        public MarginHeatmapWindow(PdfMaterial pdfMaterial, AtlasDataService atlasService, string? classNameFilter = null)
        {
            InitializeComponent();
            _pdfMaterial = pdfMaterial;
            _atlasService = atlasService;
            _classNameFilter = classNameFilter;

            Title = $"Heatmapa Marginesu — {_pdfMaterial.Title}";
            PdfTitleText.Text = _pdfMaterial.Title;
            if (!string.IsNullOrWhiteSpace(_classNameFilter))
            {
                SubtitleText.Text = $"100% anonimowy rozkład pytań (klasa {_classNameFilter}) naniesiony bezpośrednio na strony PDF.";
            }

            Loaded += async (_, _) => await InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            LoadClustersFromService();
            RebuildSidebarSummary();

            // Wybieramy startowo stronę z największą liczbą pinezek (albo stronę 1)
            int initialPage = _allClusters
                .GroupBy(c => c.PageNumber)
                .OrderByDescending(g => g.Sum(x => x.PinCount))
                .ThenBy(g => g.Key)
                .Select(g => g.Key)
                .FirstOrDefault();
            _currentPage = initialPage >= 1 ? initialPage : 1;

            await LoadPdfDocumentAsync();
        }

        private void LoadClustersFromService()
        {
            _allClusters = _atlasService.GetMarginHeatmapForPdf(_pdfMaterial, _classNameFilter);
            int totalPins = _allClusters.Sum(c => c.PinCount);
            int pagesWithPins = _allClusters.Select(c => c.PageNumber).Distinct().Count();

            string pinWord = totalPins == 1 ? "pinezka" : (totalPins >= 2 && totalPins <= 4 ? "pinezki" : "pinezek");
            TotalPinsBadgeText.Text = pagesWithPins > 0
                ? $"{totalPins} {pinWord} • {pagesWithPins} str."
                : "0 pinezek";
        }

        private async Task LoadPdfDocumentAsync()
        {
            LoadingOverlay.Visibility = Visibility.Visible;
            LoadingText.Text = "Wczytywanie pliku PDF...";
            PdfErrorPanel.Visibility = Visibility.Collapsed;
            PageFrameBorder.Visibility = Visibility.Collapsed;

            try
            {
                _resolvedPdfPath = await ResolveOrDownloadPdfPathAsync();
                if (string.IsNullOrWhiteSpace(_resolvedPdfPath) || !File.Exists(_resolvedPdfPath))
                {
                    ShowPdfError("Nie odnaleziono lokalnego pliku PDF ani kopii w chmurze.\nUpewnij się, że plik istnieje na dysku lub zsynchronizuj Atlas z chmurą.");
                    return;
                }

                StorageFile storageFile = await StorageFile.GetFileFromPathAsync(_resolvedPdfPath);
                _pdfDocument = await PdfDocument.LoadFromFileAsync(storageFile);
                _totalPages = Math.Max(1, (int)_pdfDocument.PageCount);

                if (_currentPage > _totalPages)
                {
                    _currentPage = 1;
                }

                PopulatePageSelector();
                await RenderCurrentPageAsync(fitToWidth: true);
            }
            catch (Exception ex)
            {
                ShowPdfError($"Nie udało się wyrenderować pliku PDF:\n{ex.Message}");
            }
            finally
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private async Task<string?> ResolveOrDownloadPdfPathAsync()
        {
            // 1. Szukamy lokalnie
            string? local = PdfFileResolver.ResolvePdfPath(_pdfMaterial.LocalFilePath, _pdfMaterial.FileName);
            if (!string.IsNullOrWhiteSpace(local) && File.Exists(local))
            {
                return local;
            }

            // 2. Jeśli brak lokalnie, pobieramy z CloudStorageUrl do lokalnego cache
            if (!string.IsNullOrWhiteSpace(_pdfMaterial.CloudStorageUrl) &&
                Uri.TryCreate(_pdfMaterial.CloudStorageUrl, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                LoadingText.Text = "Pobieranie PDF z chmury...";
                string cacheDir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "GradebookApp",
                    "HeatmapPdfCache");
                Directory.CreateDirectory(cacheDir);

                string cachedFile = System.IO.Path.Combine(cacheDir, $"{_pdfMaterial.SyncId:N}.pdf");
                if (File.Exists(cachedFile) && new FileInfo(cachedFile).Length > 0)
                {
                    return cachedFile;
                }

                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
                byte[] bytes = await http.GetByteArrayAsync(uri);
                await File.WriteAllBytesAsync(cachedFile, bytes);
                return cachedFile;
            }

            return null;
        }

        private void PopulatePageSelector()
        {
            _isUpdatingPageCombo = true;
            try
            {
                var pinCountByPage = _allClusters
                    .GroupBy(c => c.PageNumber)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.PinCount));

                var options = new List<PageOptionItem>(_totalPages);
                for (int p = 1; p <= _totalPages; p++)
                {
                    pinCountByPage.TryGetValue(p, out int count);
                    options.Add(new PageOptionItem { PageNumber = p, PinCount = count });
                }

                PageSelectorCombo.ItemsSource = options;
                PageSelectorCombo.SelectedIndex = Math.Clamp(_currentPage - 1, 0, Math.Max(0, options.Count - 1));
            }
            finally
            {
                _isUpdatingPageCombo = false;
            }
        }

        private async Task RenderCurrentPageAsync(bool fitToWidth = false)
        {
            if (_pdfDocument == null) return;

            LoadingOverlay.Visibility = Visibility.Visible;
            LoadingText.Text = $"Renderowanie strony {_currentPage} z {_totalPages}...";
            SelectedPinCard.Visibility = Visibility.Collapsed;
            _selectedCluster = null;

            try
            {
                uint pageIndex = (uint)Math.Clamp(_currentPage - 1, 0, _totalPages - 1);
                using PdfPage page = _pdfDocument.GetPage(pageIndex);

                _basePageWidth = page.Size.Width > 0 ? page.Size.Width : 595;
                _basePageHeight = page.Size.Height > 0 ? page.Size.Height : 842;

                // Renderujemy w wysokiej rozdzielczości (2.2x), aby wzory matematyczne były ostre także przy powiększeniu
                const double renderDpiScale = 2.2;
                var renderOptions = new PdfPageRenderOptions
                {
                    DestinationWidth = (uint)Math.Max(600, Math.Round(_basePageWidth * renderDpiScale)),
                    DestinationHeight = (uint)Math.Max(600, Math.Round(_basePageHeight * renderDpiScale))
                };

                using var winrtStream = new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(winrtStream, renderOptions);

                winrtStream.Seek(0);
                var bitmap = new BitmapImage();
                using (var netStream = winrtStream.AsStreamForRead())
                {
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.StreamSource = netStream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                }

                PdfPageImage.Source = bitmap;
                PageFrameBorder.Visibility = Visibility.Visible;

                if (fitToWidth)
                {
                    ComputeFitZoom();
                }

                ApplyZoomAndRenderPins();
                UpdateNavigationButtons();
                UpdateCurrentPageLegend();
                RebuildSidebarSummary();
            }
            catch (Exception ex)
            {
                ShowPdfError($"Błąd renderowania strony {_currentPage}:\n{ex.Message}");
            }
            finally
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void ComputeFitZoom()
        {
            double availableWidth = PdfScrollViewer.ViewportWidth > 80
                ? PdfScrollViewer.ViewportWidth - 52
                : Math.Max(520, ActualWidth - 360);
            double fit = availableWidth / _basePageWidth;
            _zoomFactor = Math.Clamp(Math.Round(fit, 2), 0.5, 2.2);
        }

        private void ApplyZoomAndRenderPins()
        {
            double displayW = Math.Round(_basePageWidth * _zoomFactor);
            double displayH = Math.Round(_basePageHeight * _zoomFactor);

            PageSurfaceGrid.Width = displayW;
            PageSurfaceGrid.Height = displayH;
            HeatmapGlowCanvas.Width = displayW;
            HeatmapGlowCanvas.Height = displayH;
            PinsOverlayCanvas.Width = displayW;
            PinsOverlayCanvas.Height = displayH;

            ZoomLabelText.Text = $"{Math.Round(_zoomFactor * 100)}%";

            RenderPinsOverlay(displayW, displayH);
        }

        private void RenderPinsOverlay(double pageWidth, double pageHeight)
        {
            HeatmapGlowCanvas.Children.Clear();
            PinsOverlayCanvas.Children.Clear();

            var pageClusters = _allClusters
                .Where(c => c.PageNumber == _currentPage)
                .OrderByDescending(c => c.PinCount)
                .ToList();

            bool showGlow = ShowGlowCheck.IsChecked == true;
            bool showPins = ShowPinsCheck.IsChecked == true;

            int pagePinTotal = pageClusters.Sum(c => c.PinCount);
            string pinWord = pagePinTotal == 1 ? "pinezka" : (pagePinTotal >= 2 && pagePinTotal <= 4 ? "pinezki" : "pinezek");
            StatusFooterText.Text = pagePinTotal > 0
                ? $"Strona {_currentPage} z {_totalPages}  •  {pagePinTotal} {pinWord} na tej stronie  •  Najedź lub kliknij pinezkę na PDF-ie, aby zobaczyć szczegóły."
                : $"Strona {_currentPage} z {_totalPages}  •  Brak pinezek na tej stronie.";

            if (!pageClusters.Any()) return;

            foreach (var cl in pageClusters)
            {
                double x = Math.Clamp(cl.CenterXPercent, 0, 100) / 100.0 * pageWidth;
                double y = Math.Clamp(cl.CenterYPercent, 0, 100) / 100.0 * pageHeight;
                Color pinColor = GetDominantCategoryColor(cl);

                // 1. Miękka poświata heatmapy (im więcej pinezek, tym większa i intensywniejsza)
                if (showGlow)
                {
                    double glowRadius = (32 + Math.Min(cl.PinCount, 12) * 5.5) * Math.Sqrt(_zoomFactor);
                    byte centerAlpha = (byte)Math.Min(185, 85 + cl.PinCount * 16);
                    Color heatCore = cl.PinCount >= 5
                        ? Color.FromArgb(centerAlpha, 239, 68, 68)
                        : cl.PinCount >= 3
                            ? Color.FromArgb(centerAlpha, 249, 115, 22)
                            : Color.FromArgb(centerAlpha, pinColor.R, pinColor.G, pinColor.B);

                    var glowBrush = new RadialGradientBrush
                    {
                        GradientStops = new GradientStopCollection
                        {
                            new GradientStop(heatCore, 0.0),
                            new GradientStop(Color.FromArgb((byte)(centerAlpha / 2), heatCore.R, heatCore.G, heatCore.B), 0.5),
                            new GradientStop(Color.FromArgb(0, heatCore.R, heatCore.G, heatCore.B), 1.0)
                        }
                    };

                    var glowEllipse = new Ellipse
                    {
                        Width = glowRadius * 2,
                        Height = glowRadius * 2,
                        Fill = glowBrush,
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(glowEllipse, x - glowRadius);
                    Canvas.SetTop(glowEllipse, y - glowRadius);
                    HeatmapGlowCanvas.Children.Add(glowEllipse);
                }

                // 2. Interaktywny znacznik pinezki z licznikiem
                if (showPins)
                {
                    bool isSelected = ReferenceEquals(cl, _selectedCluster);
                    double badgeSize = (cl.PinCount >= 10 ? 30 : 26) * Math.Clamp(Math.Sqrt(_zoomFactor), 0.85, 1.35);

                    var marker = new Border
                    {
                        Width = badgeSize,
                        Height = badgeSize,
                        CornerRadius = new CornerRadius(badgeSize / 2),
                        Background = new SolidColorBrush(pinColor),
                        BorderBrush = isSelected ? Brushes.Yellow : Brushes.White,
                        BorderThickness = new Thickness(isSelected ? 3 : 2),
                        Cursor = Cursors.Hand,
                        ToolTip = BuildPinTooltip(cl),
                        Effect = new DropShadowEffect
                        {
                            Color = Colors.Black,
                            BlurRadius = isSelected ? 14 : 8,
                            ShadowDepth = 2,
                            Opacity = 0.75
                        },
                        Child = new TextBlock
                        {
                            Text = cl.PinCount.ToString(),
                            Foreground = Brushes.White,
                            FontWeight = FontWeights.ExtraBold,
                            FontSize = Math.Max(11, badgeSize * 0.45),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        }
                    };

                    var capturedCluster = cl;
                    marker.MouseLeftButtonUp += (_, e) =>
                    {
                        e.Handled = true;
                        SelectCluster(capturedCluster);
                    };

                    Canvas.SetLeft(marker, x - badgeSize / 2);
                    Canvas.SetTop(marker, y - badgeSize / 2);
                    PinsOverlayCanvas.Children.Add(marker);
                }
            }
        }

        private void SelectCluster(AtlasDataService.MarginHeatmapClusterDto cl)
        {
            _selectedCluster = cl;
            ApplyZoomAndRenderPins();

            string pinWord = cl.PinCount == 1 ? "pinezka" : (cl.PinCount >= 2 && cl.PinCount <= 4 ? "pinezki" : "pinezek");
            SelectedPinHeader.Text = $"📍 {cl.PinCount} {pinWord} (klasa {cl.ClassName})";

            var parts = BuildCategoryBreakdownParts(cl);
            var detailLines = new List<string>();
            if (parts.Any())
            {
                detailLines.AddRange(parts.Select(p => $"• {p}"));
            }
            if (!string.IsNullOrWhiteSpace(cl.ParagraphAnchor))
            {
                detailLines.Add($"💬 Komentarz ucznia:\n„{cl.ParagraphAnchor}”");
            }
            SelectedPinDetails.Text = detailLines.Any()
                ? string.Join("\n", detailLines)
                : "• Brak szczegółowej kategorii";

            var metaLines = new List<string> { $"Strona {cl.PageNumber}" };
            if (cl.LastPinnedAt.HasValue)
                metaLines.Add($"Ostatnio: {cl.LastPinnedAt.Value.ToLocalTime():dd.MM.yyyy HH:mm}");
            SelectedPinMeta.Text = string.Join("  •  ", metaLines);

            SelectedPinCard.Visibility = Visibility.Visible;
        }

        private static Color GetDominantCategoryColor(AtlasDataService.MarginHeatmapClusterDto cl)
        {
            int otherCount = Math.Max(0, cl.PinCount - cl.FormulaCount - cl.TransitionCount - cl.DefinitionCount);
            int max = Math.Max(Math.Max(cl.FormulaCount, cl.TransitionCount), Math.Max(cl.DefinitionCount, otherCount));

            if (max <= 0) return Color.FromRgb(244, 63, 94);
            if (cl.FormulaCount == max) return Color.FromRgb(168, 85, 247);     // Wzór — fiolet
            if (cl.TransitionCount == max) return Color.FromRgb(245, 158, 11);  // Przejście — bursztyn
            if (cl.DefinitionCount == max) return Color.FromRgb(6, 182, 212);   // Definicja — cyjan
            return Color.FromRgb(244, 63, 94);                                  // Inne — róż/czerwień
        }

        private static List<string> BuildCategoryBreakdownParts(AtlasDataService.MarginHeatmapClusterDto cl)
        {
            var list = new List<string>();
            if (cl.FormulaCount > 0) list.Add($"Wzór: {cl.FormulaCount}");
            if (cl.TransitionCount > 0) list.Add($"Przejście: {cl.TransitionCount}");
            if (cl.DefinitionCount > 0) list.Add($"Definicja: {cl.DefinitionCount}");
            int other = Math.Max(0, cl.PinCount - cl.FormulaCount - cl.TransitionCount - cl.DefinitionCount);
            if (other > 0) list.Add($"Inne: {other}");
            return list;
        }

        private static string BuildPinTooltip(AtlasDataService.MarginHeatmapClusterDto cl)
        {
            string pinWord = cl.PinCount == 1 ? "pinezka" : (cl.PinCount >= 2 && cl.PinCount <= 4 ? "pinezki" : "pinezek");
            var lines = new List<string>
            {
                $"📍 {cl.PinCount} {pinWord} (klasa {cl.ClassName})"
            };
            var parts = BuildCategoryBreakdownParts(cl);
            if (parts.Any())
            {
                lines.Add(string.Join(" • ", parts));
            }
            if (!string.IsNullOrWhiteSpace(cl.ParagraphAnchor))
            {
                lines.Add($"💬 Komentarz: „{cl.ParagraphAnchor}”");
            }
            if (cl.LastPinnedAt.HasValue)
            {
                lines.Add($"Ostatnie zgłoszenie: {cl.LastPinnedAt.Value.ToLocalTime():dd.MM.yyyy HH:mm}");
            }
            return string.Join("\n", lines);
        }

        private void UpdateCurrentPageLegend()
        {
            var pageClusters = _allClusters.Where(c => c.PageNumber == _currentPage).ToList();
            int formula = pageClusters.Sum(c => c.FormulaCount);
            int transition = pageClusters.Sum(c => c.TransitionCount);
            int definition = pageClusters.Sum(c => c.DefinitionCount);
            int total = pageClusters.Sum(c => c.PinCount);
            int other = Math.Max(0, total - formula - transition - definition);

            LegendFormulaText.Text = $"Wzór: {formula}";
            LegendTransitionText.Text = $"Przejście: {transition}";
            LegendDefinitionText.Text = $"Definicja: {definition}";
            LegendOtherText.Text = $"Inne: {other}";
        }

        private void RebuildSidebarSummary()
        {
            PagesSummaryPanel.Children.Clear();

            if (!_allClusters.Any())
            {
                PagesSummaryPanel.Children.Add(new TextBlock
                {
                    Text = "Brak zarejestrowanych pinezek dla tego PDF-a.\n\nGdy uczniowie wbiją pinezki niezrozumienia w MatApp, po kliknięciu „Odśwież z chmury” pojawią się one bezpośrednio na stronach dokumentu.",
                    Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(4, 10, 4, 4)
                });
                return;
            }

            var pageGroups = _allClusters
                .GroupBy(c => c.PageNumber)
                .Select(g => new
                {
                    PageNumber = g.Key,
                    TotalPins = g.Sum(x => x.PinCount),
                    FormulaCount = g.Sum(x => x.FormulaCount),
                    TransitionCount = g.Sum(x => x.TransitionCount),
                    DefinitionCount = g.Sum(x => x.DefinitionCount),
                    Classes = g.Select(x => x.ClassName).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToList()
                })
                .OrderByDescending(g => g.TotalPins)
                .ThenBy(g => g.PageNumber)
                .ToList();

            foreach (var pg in pageGroups)
            {
                bool isCurrent = pg.PageNumber == _currentPage;
                string pinWord = pg.TotalPins == 1 ? "pinezka" : (pg.TotalPins >= 2 && pg.TotalPins <= 4 ? "pinezki" : "pinezek");

                var card = new Border
                {
                    Background = new SolidColorBrush(isCurrent ? Color.FromRgb(22, 48, 56) : Color.FromRgb(34, 37, 43)),
                    BorderBrush = new SolidColorBrush(isCurrent ? Color.FromRgb(77, 182, 172) : Color.FromRgb(49, 53, 62)),
                    BorderThickness = new Thickness(isCurrent ? 1.5 : 1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 7),
                    Cursor = Cursors.Hand
                };

                var stack = new StackPanel();
                var topRow = new Grid();
                topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var pageTitle = new TextBlock
                {
                    Text = $"Strona {pg.PageNumber}",
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Foreground = isCurrent ? Brushes.White : new SolidColorBrush(Color.FromRgb(251, 191, 36))
                };
                Grid.SetColumn(pageTitle, 0);
                topRow.Children.Add(pageTitle);

                var countBadge = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(45, 32, 18)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(245, 158, 11)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(7, 1, 7, 1)
                };
                countBadge.Child = new TextBlock
                {
                    Text = $"{pg.TotalPins} {pinWord}",
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(252, 211, 77))
                };
                Grid.SetColumn(countBadge, 1);
                topRow.Children.Add(countBadge);
                stack.Children.Add(topRow);

                var catParts = new List<string>();
                if (pg.FormulaCount > 0) catParts.Add($"Wzór: {pg.FormulaCount}");
                if (pg.TransitionCount > 0) catParts.Add($"Przejście: {pg.TransitionCount}");
                if (pg.DefinitionCount > 0) catParts.Add($"Definicja: {pg.DefinitionCount}");
                int other = Math.Max(0, pg.TotalPins - pg.FormulaCount - pg.TransitionCount - pg.DefinitionCount);
                if (other > 0) catParts.Add($"Inne: {other}");

                if (catParts.Any())
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = string.Join("  •  ", catParts),
                        FontSize = 11,
                        Foreground = new SolidColorBrush(Color.FromRgb(128, 222, 234)),
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 4, 0, 0)
                    });
                }

                if (pg.Classes.Any())
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = $"Klasy: {string.Join(", ", pg.Classes)}",
                        FontSize = 10.5,
                        Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }

                card.Child = stack;

                int targetPage = pg.PageNumber;
                card.MouseLeftButtonUp += async (_, _) =>
                {
                    if (targetPage >= 1 && targetPage <= _totalPages && targetPage != _currentPage)
                    {
                        _currentPage = targetPage;
                        SyncComboSelection();
                        await RenderCurrentPageAsync(fitToWidth: false);
                    }
                };

                PagesSummaryPanel.Children.Add(card);
            }
        }

        private void SyncComboSelection()
        {
            _isUpdatingPageCombo = true;
            try
            {
                if (PageSelectorCombo.Items.Count >= _currentPage)
                {
                    PageSelectorCombo.SelectedIndex = _currentPage - 1;
                }
            }
            finally
            {
                _isUpdatingPageCombo = false;
            }
        }

        private void UpdateNavigationButtons()
        {
            PrevPageBtn.IsEnabled = _pdfDocument != null && _currentPage > 1;
            NextPageBtn.IsEnabled = _pdfDocument != null && _currentPage < _totalPages;
        }

        private void ShowPdfError(string message)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            PageFrameBorder.Visibility = Visibility.Collapsed;
            PdfErrorText.Text = message;
            PdfErrorPanel.Visibility = Visibility.Visible;
            UpdateNavigationButtons();
            UpdateCurrentPageLegend();
        }

        private async void PrevPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPage <= 1 || _pdfDocument == null) return;
            _currentPage--;
            SyncComboSelection();
            await RenderCurrentPageAsync(fitToWidth: false);
        }

        private async void NextPage_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPage >= _totalPages || _pdfDocument == null) return;
            _currentPage++;
            SyncComboSelection();
            await RenderCurrentPageAsync(fitToWidth: false);
        }

        private async void PageSelectorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingPageCombo || _pdfDocument == null) return;
            if (PageSelectorCombo.SelectedItem is PageOptionItem opt && opt.PageNumber != _currentPage)
            {
                _currentPage = opt.PageNumber;
                await RenderCurrentPageAsync(fitToWidth: false);
            }
        }

        private void OverlayToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded || _pdfDocument == null) return;
            ApplyZoomAndRenderPins();
        }

        private void ZoomIn_Click(object sender, RoutedEventArgs e)
        {
            if (_pdfDocument == null) return;
            _zoomFactor = Math.Clamp(Math.Round(_zoomFactor + 0.15, 2), 0.5, 3.0);
            ApplyZoomAndRenderPins();
        }

        private void ZoomOut_Click(object sender, RoutedEventArgs e)
        {
            if (_pdfDocument == null) return;
            _zoomFactor = Math.Clamp(Math.Round(_zoomFactor - 0.15, 2), 0.5, 3.0);
            ApplyZoomAndRenderPins();
        }

        private void ZoomFit_Click(object sender, RoutedEventArgs e)
        {
            if (_pdfDocument == null) return;
            ComputeFitZoom();
            ApplyZoomAndRenderPins();
        }

        private void PdfScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && _pdfDocument != null)
            {
                e.Handled = true;
                double step = e.Delta > 0 ? 0.12 : -0.12;
                _zoomFactor = Math.Clamp(Math.Round(_zoomFactor + step, 2), 0.5, 3.0);
                ApplyZoomAndRenderPins();
            }
        }

        private async void RefreshCloud_Click(object sender, RoutedEventArgs e)
        {
            RefreshCloudBtn.IsEnabled = false;
            RefreshCloudBtn.Content = "Pobieranie...";
            try
            {
                var sync = new CloudSyncService();
                if (sync.IsConfigured)
                {
                    await sync.FetchAtlasMarginHeatmapAsync();
                }

                LoadClustersFromService();
                PopulatePageSelector();
                UpdateCurrentPageLegend();
                RebuildSidebarSummary();
                if (_pdfDocument != null)
                {
                    ApplyZoomAndRenderPins();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Nie udało się odświeżyć heatmapy z chmury: {ex.Message}", "Błąd sieci", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                RefreshCloudBtn.IsEnabled = true;
                RefreshCloudBtn.Content = "☁ Odśwież z chmury";
            }
        }

        private async void RetryLoadPdf_Click(object sender, RoutedEventArgs e)
        {
            await LoadPdfDocumentAsync();
        }

        private void OpenExternalPdf_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(_resolvedPdfPath) && File.Exists(_resolvedPdfPath))
                {
                    Process.Start(new ProcessStartInfo(_resolvedPdfPath) { UseShellExecute = true });
                }
                else if (!string.IsNullOrWhiteSpace(_pdfMaterial.CloudStorageUrl))
                {
                    Process.Start(new ProcessStartInfo(_pdfMaterial.CloudStorageUrl) { UseShellExecute = true });
                }
                else
                {
                    MessageBox.Show("Plik PDF nie został odnaleziony.", "Brak pliku", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Nie można otworzyć pliku: {ex.Message}", "Błąd", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.Key == Key.Left && PrevPageBtn.IsEnabled)
            {
                PrevPage_Click(sender, e);
                e.Handled = true;
            }
            else if (e.Key == Key.Right && NextPageBtn.IsEnabled)
            {
                NextPage_Click(sender, e);
                e.Handled = true;
            }
        }
    }
}
