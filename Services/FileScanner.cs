using System.IO;
using System.Text;
using FileIndexer.Models;

namespace FileIndexer.Services;

/// <summary>
/// Рекурсивный обход папок с извлечением метаданных.
/// Ошибки доступа (UnauthorizedAccessException, IOException, PathTooLongException)
/// приводят к пропуску папки/файла, а не к падению программы.
/// </summary>
public class FileScanner
{
    private const int PreviewBytes = 4096;          // читать первые 4 КБ файла
    private const long MaxContentReadBytes = 100 * 1024 * 1024; // не читаем содержимое файлов > 100 МБ

    private static readonly HashSet<string> TextExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".log", ".md", ".cs", ".json", ".xml", ".csv",
        ".html", ".htm", ".css", ".js", ".config", ".yaml", ".yml", ".ps1", ".bat"
    };

    private static readonly HashSet<string> ImageExts = new(StringComparer.OrdinalIgnoreCase)
    { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".ico", ".tiff" };

    private static readonly HashSet<string> AudioExts = new(StringComparer.OrdinalIgnoreCase)
    { ".mp3", ".wav", ".wma", ".flac", ".ogg", ".m4a" };

    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
    { ".mp4", ".wmv", ".avi", ".mov", ".mkv", ".flv" };

    private static readonly HashSet<string> ArchiveExts = new(StringComparer.OrdinalIgnoreCase)
    { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2" };

    /// <summary>Обходит все корневые папки и возвращает список файлов.</summary>
    public Task<List<FileEntry>> ScanAsync(
        IEnumerable<string> roots,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var result = new List<FileEntry>();
            foreach (var root in roots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                    continue;
                Walk(root, result, progress, ct);
            }
            return result;
        }, ct);
    }

    private void Walk(string dir, List<FileEntry> result,
                      IProgress<string>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        progress?.Report(dir);

        string[] files;
        string[] subdirs;
        try
        {
            files = Directory.GetFiles(dir);
            subdirs = Directory.GetDirectories(dir);
        }
        catch (UnauthorizedAccessException) { return; }
        // PathTooLongException и DirectoryNotFoundException — наследники IOException
        catch (IOException) { return; }

        foreach (var f in files)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var entry = CreateEntry(f);
                if (entry != null)
                    result.Add(entry);
            }
            catch
            {
                // любой сбой на конкретном файле — пропускаем
            }
        }

        foreach (var d in subdirs)
        {
            try
            {
                // пропускаем скрытые и системные каталоги
                var attrs = File.GetAttributes(d);
                if ((attrs & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0)
                    continue;
            }
            catch
            {
                continue;
            }
            Walk(d, result, progress, ct);
        }
    }

    private static FileEntry? CreateEntry(string path)
    {
        var fi = new FileInfo(path);
        if ((fi.Attributes & (FileAttributes.System | FileAttributes.Hidden)) != 0)
            return null;

        string ext = fi.Extension.ToLowerInvariant();
        string? preview = null;

        // содержимое читаем только для текстовых файлов и только «шапку» 4 КБ
        if (TextExts.Contains(ext) && fi.Length > 0 && fi.Length <= MaxContentReadBytes)
        {
            try
            {
                using var sr = new StreamReader(path, Encoding.UTF8, true, PreviewBytes);
                char[] buf = new char[PreviewBytes];
                int read = sr.Read(buf, 0, buf.Length);
                if (read > 0)
                    preview = new string(buf, 0, read);
            }
            catch
            {
                // недоступно для чтения — превью не будет
            }
        }

        return new FileEntry
        {
            FullPath = path,
            Name = fi.Name,
            Extension = ext,
            SizeBytes = fi.Length,
            Created = fi.CreationTime,
            Modified = fi.LastWriteTime,
            ContentPreview = preview,
            Category = GetCategory(ext)
        };
    }

    private static string GetCategory(string ext)
    {
        if (ImageExts.Contains(ext)) return "Image";
        if (AudioExts.Contains(ext)) return "Audio";
        if (VideoExts.Contains(ext)) return "Video";
        if (TextExts.Contains(ext)) return "Text";
        if (ArchiveExts.Contains(ext)) return "Archive";
        return "Other";
    }
}