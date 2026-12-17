using System.Text.Json.Serialization;

namespace FileIndexer.Models;

/// <summary>Запись об одном файле в индексе.</summary>
public class FileEntry
{
    public string FullPath { get; set; } = "";
    public string Name { get; set; } = "";
    public string Extension { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime Created { get; set; }
    public DateTime Modified { get; set; }

    /// <summary>Первые ~4 КБ текста (только для текстовых файлов).</summary>
    public string? ContentPreview { get; set; }

    /// <summary>Image / Audio / Video / Text / Archive / Other.</summary>
    public string Category { get; set; } = "Other";

    [JsonIgnore]
    public string SizeHuman => FormatSize(SizeBytes);

    public static string FormatSize(long bytes)
    {
        string[] units = { "Б", "КБ", "МБ", "ГБ", "ТБ" };
        double size = bytes;
        int unit = 0;
        while (size >= 1024 && unit < units.Length - 1)
        {
            size /= 1024;
            unit++;
        }
        return unit == 0
            ? $"{bytes} {units[0]}"
            : $"{size:0.##} {units[unit]}";
    }
}