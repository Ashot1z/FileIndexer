using System.IO;
using FileIndexer.Models;

namespace FileIndexer.Services;

/// <summary>
/// Индекс файлов в памяти: основной список + вспомогательные словари
/// (по расширению и по словам из имён файлов) для быстрого поиска.
/// </summary>
public class SearchIndex
{
    private readonly List<FileEntry> _all = new();

    /// <summary>Расширение -> файлы.</summary>
    private readonly Dictionary<string, List<FileEntry>> _byExt =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Слово из имени файла (нижний регистр) -> файлы.</summary>
    private readonly Dictionary<string, HashSet<FileEntry>> _byWord =
        new(StringComparer.OrdinalIgnoreCase);

    public int Count => _all.Count;
    public IReadOnlyList<FileEntry> All => _all;

    public void Build(IEnumerable<FileEntry> entries)
    {
        _all.Clear();
        _byExt.Clear();
        _byWord.Clear();

        foreach (var e in entries)
        {
            _all.Add(e);

            if (!string.IsNullOrEmpty(e.Extension))
            {
                if (!_byExt.TryGetValue(e.Extension, out var list))
                    _byExt[e.Extension] = list = new List<FileEntry>();
                list.Add(e);
            }

            foreach (var word in Tokenize(e.Name))
            {
                if (!_byWord.TryGetValue(word, out var set))
                    _byWord[word] = set = new HashSet<FileEntry>();
                set.Add(e);
            }
        }
    }

    /// <summary>Разбивает имя файла на слова (по не-буквенно-цифровым символам).</summary>
    private static IEnumerable<string> Tokenize(string name)
    {
        var current = new System.Text.StringBuilder();
        foreach (char c in Path.GetFileNameWithoutExtension(name))
        {
            if (char.IsLetterOrDigit(c))
                current.Append(char.ToLowerInvariant(c));
            else if (current.Length > 0)
            {
                yield return current.ToString();
                current.Clear();
            }
        }
        if (current.Length > 0)
            yield return current.ToString();
    }

    /// <summary>Поиск с учётом всех активных критериев фильтра.</summary>
    public List<FileEntry> Search(SearchFilter filter)
    {
        IEnumerable<FileEntry> query = _all;

        // точное совпадение расширения — стартуем из индекса по расширениям
        if (!string.IsNullOrWhiteSpace(filter.Extension))
        {
            string ext = filter.Extension.StartsWith('.') ? filter.Extension : "." + filter.Extension;
            if (_byExt.TryGetValue(ext.ToLowerInvariant(), out var byExt))
                query = byExt;
            else
                query = Enumerable.Empty<FileEntry>();
        }

        if (!string.IsNullOrWhiteSpace(filter.Category))
            query = query.Where(e => e.Category == filter.Category);

        if (!string.IsNullOrWhiteSpace(filter.NameContains))
        {
            string name = filter.NameContains.Trim();
            query = query.Where(e => e.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter.ContentContains))
        {
            string content = filter.ContentContains.Trim();
            query = query.Where(e =>
                e.ContentPreview != null &&
                e.ContentPreview.Contains(content, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.MinSize.HasValue)
            query = query.Where(e => e.SizeBytes >= filter.MinSize.Value);

        if (filter.MaxSize.HasValue)
            query = query.Where(e => e.SizeBytes <= filter.MaxSize.Value);

        if (filter.DateFrom.HasValue)
            query = query.Where(e => e.Modified >= filter.DateFrom.Value);

        if (filter.DateTo.HasValue)
            query = query.Where(e => e.Modified <= filter.DateTo.Value);

        query = filter.SortBy switch
        {
            "Size" => filter.SortDescending
                ? query.OrderByDescending(e => e.SizeBytes)
                : query.OrderBy(e => e.SizeBytes),
            "Modified" => filter.SortDescending
                ? query.OrderByDescending(e => e.Modified)
                : query.OrderBy(e => e.Modified),
            "Category" => filter.SortDescending
                ? query.OrderByDescending(e => e.Category)
                : query.OrderBy(e => e.Category),
            _ => filter.SortDescending
                ? query.OrderByDescending(e => e.Name)
                : query.OrderBy(e => e.Name)
        };

        return query.ToList();
    }
}