using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FileIndexer.Models;

namespace FileIndexer.Services;

/// <summary>
/// Создаёт элемент интерфейса для превью выбранного файла:
/// изображение — миниатюра, текст — первые строки, аудио/видео — проигрыватель,
/// остальное — иконка и метаданные.
/// </summary>
public static class PreviewService
{
    private const int MaxImageDecodeWidth = 400;

    public static FrameworkElement GetPreview(FileEntry entry)
    {
        try
        {
            return entry.Category switch
            {
                "Image" => BuildImage(entry),
                "Text" => BuildText(entry),
                "Audio" => BuildAudio(entry),
                "Video" => BuildVideo(entry),
                _ => BuildFallback(entry)
            };
        }
        catch
        {
            // любая ошибка превью не должна ронять приложение
            return BuildFallback(entry);
        }
    }

    // ── Изображение ────────────────────────────────────────────────
    private static FrameworkElement BuildImage(FileEntry entry)
    {
        if (!File.Exists(entry.FullPath))
            return BuildFallback(entry);

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            // декодируем сразу в уменьшенном виде — не грузим полный размер в память
            bmp.DecodePixelWidth = MaxImageDecodeWidth;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(entry.FullPath);
            bmp.EndInit();
            bmp.Freeze();

            return new Image
            {
                Source = bmp,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(8)
            };
        }
        catch
        {
            return BuildFallback(entry);
        }
    }

    // ── Текст ──────────────────────────────────────────────────────
    private static FrameworkElement BuildText(FileEntry entry)
    {
        string text = entry.ContentPreview ?? "";

        // если превью нет в индексе — читаем первые строки прямо с диска
        if (string.IsNullOrEmpty(text) && File.Exists(entry.FullPath))
        {
            try
            {
                using var fs = new FileStream(entry.FullPath, FileMode.Open,
                    FileAccess.Read, FileShare.ReadWrite, 4096);
                using var sr = new StreamReader(fs, Encoding.UTF8, true, 4096);
                var sb = new StringBuilder();
                string? line;
                int lines = 0;
                while (lines < 100 && (line = sr.ReadLine()) != null)
                {
                    sb.AppendLine(line);
                    lines++;
                }
                text = sb.ToString();
            }
            catch
            {
                text = "(не удалось прочитать файл)";
            }
        }

        return new TextBox
        {
            Text = string.IsNullOrEmpty(text) ? "(пустой файл)" : text,
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(8),
            FontFamily = new FontFamily("Consolas"),
            Background = SystemColors.ControlBrush
        };
    }

    // ── Аудио ──────────────────────────────────────────────────────
    private static FrameworkElement BuildAudio(FileEntry entry)
    {
        var panel = new StackPanel { Margin = new Thickness(8) };

        panel.Children.Add(new TextBlock
        {
            Text = "🎵 " + entry.Name,
            FontSize = 16,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        });

        if (!File.Exists(entry.FullPath))
        {
            panel.Children.Add(new TextBlock { Text = "Файл недоступен" });
            return panel;
        }

        var player = new System.Windows.Media.MediaPlayer();
        player.Open(new Uri(entry.FullPath));

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 0)
        };

        var play = new Button { Content = "▶ Играть", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 4, 8, 4) };
        var pause = new Button { Content = "⏸ Пауза", Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 4, 8, 4) };
        var stop = new Button { Content = "⏹ Стоп", Padding = new Thickness(8, 4, 8, 4) };

        play.Click += (_, _) => player.Play();
        pause.Click += (_, _) => player.Pause();
        stop.Click += (_, _) => { player.Stop(); player.Close(); };

        buttons.Children.Add(play);
        buttons.Children.Add(pause);
        buttons.Children.Add(stop);
        panel.Children.Add(buttons);
        string duration = player.NaturalDuration.HasTimeSpan
            ? player.NaturalDuration.TimeSpan.ToString(@"hh\:mm\:ss")
            : "н/д";
        panel.Children.Add(new TextBlock
        {
            Text = "Длительность: " + duration,
            Margin = new Thickness(0, 8, 0, 0)
        });

        return panel;
    }

    // ── Видео ──────────────────────────────────────────────────────
    private static FrameworkElement BuildVideo(FileEntry entry)
    {
        var panel = new StackPanel { Margin = new Thickness(8) };

        panel.Children.Add(new TextBlock
        {
            Text = "🎬 " + entry.Name,
            FontSize = 14,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        });

        if (File.Exists(entry.FullPath))
        {
            panel.Children.Add(new MediaElement
            {
                Source = new Uri(entry.FullPath),
                LoadedBehavior = MediaState.Manual,
                Stretch = Stretch.Uniform,
                MaxHeight = 260
            });
        }
        else
        {
            panel.Children.Add(new TextBlock { Text = "Файл недоступен" });
        }

        return panel;
    }

    // ── Прочее: иконка + метаданные ────────────────────────────────
    private static FrameworkElement BuildFallback(FileEntry entry)
    {
        var panel = new StackPanel { Margin = new Thickness(8) };

        panel.Children.Add(new TextBlock
        {
            Text = "📄",
            FontSize = 48,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 8, 0, 8)
        });

        panel.Children.Add(new TextBlock
        {
            Text = entry.Name,
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8)
        });

        void AddRow(string label, string value) =>
            panel.Children.Add(new TextBlock
            {
                Text = $"{label}: {value}",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 2)
            });

        AddRow("Путь", entry.FullPath);
        AddRow("Категория", entry.Category);
        AddRow("Расширение", entry.Extension);
        AddRow("Размер", entry.SizeHuman);
        AddRow("Создан", entry.Created.ToString("dd.MM.yyyy HH:mm"));
        AddRow("Изменён", entry.Modified.ToString("dd.MM.yyyy HH:mm"));

        return panel;
    }
}