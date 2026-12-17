using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using FileIndexer.Models;

namespace FileIndexer.Services;

/// <summary>
/// Сохранение и загрузка индекса в JSON-кэш
/// (%LocalAppData%\FileIndexer\index.json), чтобы не пересканировать папки при каждом запуске.
/// </summary>
public static class IndexCache
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string CachePath
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FileIndexer");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "index.json");
        }
    }

    public static void Save(IList<FileEntry> entries, string? path = null)
    {
        try
        {
            string target = path ?? CachePath;
            // пишем во временный файл и заменяем — иначе при сбое кэш будет повреждён
            string tmp = target + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(entries, Options));
            File.Move(tmp, target, overwrite: true);
        }
        catch (IOException)
        {
            // кэш не критичен — ошибки записи игнорируем
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public static List<FileEntry> Load(string? path = null)
    {
        try
        {
            string target = path ?? CachePath;
            if (!File.Exists(target))
                return new List<FileEntry>();

            string json = File.ReadAllText(target);
            return JsonSerializer.Deserialize<List<FileEntry>>(json, Options) ?? new List<FileEntry>();
        }
        catch (JsonException)
        {
            return new List<FileEntry>();
        }
        catch (IOException)
        {
            return new List<FileEntry>();
        }
        catch (UnauthorizedAccessException)
        {
            return new List<FileEntry>();
        }
    }
}