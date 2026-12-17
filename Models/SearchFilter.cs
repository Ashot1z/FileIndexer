namespace FileIndexer.Models;

/// <summary>Набор критериев поиска. Null / пустая строка — критерий не активен.</summary>
public class SearchFilter
{
    /// <summary>Подстрока в имени файла (регистронезависимо).</summary>
    public string? NameContains { get; set; }

    /// <summary>Подстрока в содержимом (ContentPreview).</summary>
    public string? ContentContains { get; set; }

    /// <summary>Точное совпадение расширения, например ".txt".</summary>
    public string? Extension { get; set; }

    public long? MinSize { get; set; }
    public long? MaxSize { get; set; }

    /// <summary>Дата изменения — не раньше.</summary>
    public DateTime? DateFrom { get; set; }

    /// <summary>Дата изменения — не позже.</summary>
    public DateTime? DateTo { get; set; }

    /// <summary>Категория: Image / Audio / Video / Text / Archive / Other.</summary>
    public string? Category { get; set; }

    /// <summary>Поле сортировки: Name / Size / Modified / Category.</summary>
    public string SortBy { get; set; } = "Name";

    /// <summary>Направление сортировки.</summary>
    public bool SortDescending { get; set; }

    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(NameContains) &&
        string.IsNullOrWhiteSpace(ContentContains) &&
        string.IsNullOrWhiteSpace(Extension) &&
        !MinSize.HasValue && !MaxSize.HasValue &&
        !DateFrom.HasValue && !DateTo.HasValue &&
        string.IsNullOrWhiteSpace(Category);
}