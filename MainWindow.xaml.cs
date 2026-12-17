using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using FileIndexer.Models;
using FileIndexer.Services;
using Microsoft.Win32;

namespace FileIndexer;

/// <summary>
/// Главное окно: выбор папок, индексация, поиск с debounce,
/// таблица результатов с сортировкой и панель превью.
/// </summary>
public partial class MainWindow : Window
{
    private readonly SearchIndex _index = new();
    private readonly ObservableCollection<string> _folders = new();
    private DispatcherTimer? _searchTimer;
    private CancellationTokenSource? _cts;

    public MainWindow()
    {
        InitializeComponent();

        FoldersList.ItemsSource = _folders;

        CategoryBox.Items.Add(new ComboBoxItem { Content = "Все категории", Tag = "" });
        foreach (var cat in new[] { "Image", "Audio", "Video", "Text", "Archive", "Other" })
            CategoryBox.Items.Add(new ComboBoxItem { Content = CategoryLabel(cat), Tag = cat });
        CategoryBox.SelectedIndex = 0;

        LoadCache();
    }

    private static string CategoryLabel(string cat) => cat switch
    {
        "Image" => "Изображения",
        "Audio" => "Аудио",
        "Video" => "Видео",
        "Text" => "Текст",
        "Archive" => "Архивы",
        "Other" => "Прочее",
        _ => cat
    };

    // ── Загрузка кэша индекса при старте ──────────────────────────
    private void LoadCache()
    {
        var cached = IndexCache.Load();
        if (cached.Count > 0)
        {
            _index.Build(cached);
            IndexCountText.Text = $"Файлов в индексе: {_index.Count} (загружено из кэша)";
            LastIndexText.Text = "Кэш загружен при запуске";
        }
    }

    // ── Управление списком папок ──────────────────────────────────
    private void AddFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Выберите папку для индексации",
            Multiselect = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            foreach (var folder in dialog.FolderNames)
            {
                if (!_folders.Contains(folder))
                    _folders.Add(folder);
            }
        }
    }

    private void RemoveFolderButton_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in FoldersList.SelectedItems.Cast<object>().ToList())
        {
            if (item is string path)
                _folders.Remove(path);
        }
    }

    private void ClearFoldersButton_Click(object sender, RoutedEventArgs e) => _folders.Clear();

    // ── Индексация ────────────────────────────────────────────────
    private async void IndexButton_Click(object sender, RoutedEventArgs e)
    {
        if (_folders.Count == 0)
        {
            MessageBox.Show(this, "Добавьте хотя бы одну папку.", "Индексация",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SetIndexingState(true);
        _cts = new CancellationTokenSource();

        var progress = new Progress<string>(path => CurrentPathText.Text = path);
        var scanner = new FileScanner();

        try
        {
            var sw = Stopwatch.StartNew();
            var entries = await scanner.ScanAsync(_folders.ToList(), progress, _cts.Token);
            sw.Stop();

            _index.Build(entries);
            IndexCache.Save(entries);

            IndexCountText.Text = $"Файлов в индексе: {_index.Count}";
            LastIndexText.Text = $"Индексация: {sw.Elapsed.TotalSeconds:0.0} с, {DateTime.Now:HH:mm:ss}";
            RunSearch();
        }
        catch (OperationCanceledException)
        {
            LastIndexText.Text = "Индексация отменена";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Ошибка индексации:\n" + ex.Message, "Ошибка",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetIndexingState(false);
            _cts = null;
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => _cts?.Cancel();

    private void SetIndexingState(bool indexing)
    {
        IndexButton.IsEnabled = !indexing;
        CancelButton.IsEnabled = indexing;
        IndexProgress.Visibility = indexing ? Visibility.Visible : Visibility.Collapsed;
        AddFolderButton.IsEnabled = !indexing;
        RemoveFolderButton.IsEnabled = !indexing;
        ClearFoldersButton.IsEnabled = !indexing;
        if (indexing)
            CurrentPathText.Text = "";
    }

    // ── Поиск с debounce ──────────────────────────────────────────
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _searchTimer?.Stop();
        _searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        _searchTimer.Tick += (_, _) =>
        {
            _searchTimer!.Stop();
            RunSearch();
        };
        _searchTimer.Start();
    }

    private void FilterChanged(object sender, RoutedEventArgs e) => RunSearch();

    private void ResetFilters_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = "";
        ContentBox.Text = "";
        ExtensionBox.Text = "";
        MinSizeBox.Text = "";
        CategoryBox.SelectedIndex = 0;
    }

    private SearchFilter BuildFilter()
    {
        var tag = (CategoryBox.SelectedItem as ComboBoxItem)?.Tag as string;
        string ext = ExtensionBox.Text.Trim();

        return new SearchFilter
        {
            NameContains = string.IsNullOrWhiteSpace(SearchBox.Text) ? null : SearchBox.Text,
            ContentContains = string.IsNullOrWhiteSpace(ContentBox.Text) ? null : ContentBox.Text,
            Extension = string.IsNullOrEmpty(ext) ? null : ext,
            Category = string.IsNullOrEmpty(tag) ? null : tag,
            MinSize = long.TryParse(MinSizeBox.Text.Trim(), out long min) ? min : null
        };
    }

    private void RunSearch()
    {
        if (!IsLoaded)
            return;

        var sw = Stopwatch.StartNew();
        var results = _index.Search(BuildFilter());
        sw.Stop();

        ResultsGrid.ItemsSource = null; // сбрасываем выделение
        ResultsGrid.ItemsSource = results;

        PreviewHost.Content = null;
        SearchTimeText.Text =
            $"Найдено: {results.Count} | поиск: {sw.Elapsed.TotalMilliseconds:0} мс";
    }

    // ── Превью выбранного файла ───────────────────────────────────
    private void ResultsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        PreviewHost.Content = null;

        if (ResultsGrid.SelectedItem is FileEntry entry)
            PreviewHost.Content = PreviewService.GetPreview(entry);
    }
}