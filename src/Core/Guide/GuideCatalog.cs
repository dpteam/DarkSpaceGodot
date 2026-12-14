using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DarkSpace.Core.Guide;

/// <summary>
/// Каталог встроенного «Путеводителя»: разделы, статьи, поиск и проверка целостности контента.
/// </summary>
/// <remarks>
/// Чистые данные без Godot и без состояния мира: UI лишь отображает выбранный раздел/статью.
/// Реальные факты для статей курированы из корпуса DATASETS владельца проекта и смешаны с лором;
/// «DLC-тизеры» — намеренная шутка, а не обещание контента.
/// </remarks>
public sealed class GuideCatalog
{
    /// <summary>Максимальная длина строки тела статьи (гарантия влезания в колонку 640×480).</summary>
    public const int MaxLineLength = 64;

    private static readonly Regex IdPattern = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);

    private readonly Dictionary<string, GuideEntry> _entriesById;

    /// <summary>Создаёт каталог из разделов.</summary>
    /// <param name="sections">Разделы путеводителя в порядке отображения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="sections"/> равен <see langword="null"/>.</exception>
    public GuideCatalog(IEnumerable<GuideSection> sections)
    {
        ArgumentNullException.ThrowIfNull(sections);
        Sections = sections.ToArray();
        _entriesById = new Dictionary<string, GuideEntry>(StringComparer.Ordinal);
        foreach (GuideSection? section in Sections)
        {
            if (section?.Entries is null)
            {
                continue;
            }

            foreach (GuideEntry? entry in section.Entries)
            {
                if (entry?.Id is not null && !_entriesById.ContainsKey(entry.Id))
                {
                    _entriesById[entry.Id] = entry;
                }
            }
        }
    }

    /// <summary>Каталог по умолчанию, собранный из <see cref="GuideContent.Sections"/>.</summary>
    public static GuideCatalog Default { get; } = new(GuideContent.Sections);

    /// <summary>Разделы в порядке отображения.</summary>
    public IReadOnlyList<GuideSection> Sections { get; }

    /// <summary>Находит статью по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор статьи.</param>
    public GuideEntry? FindEntry(string id)
        => id is not null && _entriesById.TryGetValue(id, out GuideEntry? entry) ? entry : null;

    /// <summary>
    /// Ищет статьи по подстроке заголовка без учёта регистра.
    /// Пустой запрос возвращает пустой список.
    /// </summary>
    /// <param name="query">Строка поиска.</param>
    public IReadOnlyList<GuideEntry> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return Array.Empty<GuideEntry>();
        }

        var result = new List<GuideEntry>();
        foreach (GuideSection section in Sections)
        {
            foreach (GuideEntry entry in section.Entries)
            {
                if (entry.Title.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(entry);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Проверяет целостность каталога: уникальность и формат идентификаторов, непустые заголовки и тела,
    /// длину строк, наличие <see cref="GuideEntry.DlcNote"/> у тизеров.
    /// </summary>
    /// <returns>Список описаний ошибок; пустой список означает, что каталог корректен.</returns>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (Sections.Count < 3)
        {
            errors.Add("В путеводителе должно быть не менее трёх разделов.");
        }

        var sectionIds = new HashSet<string>(StringComparer.Ordinal);
        var entryIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (GuideSection section in Sections)
        {
            if (section is null)
            {
                errors.Add("Раздел не может быть null.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(section.Id) || !IdPattern.IsMatch(section.Id))
            {
                errors.Add($"Некорректный идентификатор раздела: «{section.Id}».");
            }
            else if (!sectionIds.Add(section.Id))
            {
                errors.Add($"Дублирующийся идентификатор раздела: «{section.Id}».");
            }

            if (string.IsNullOrWhiteSpace(section.Title))
            {
                errors.Add($"Раздел «{section.Id}» без названия.");
            }

            if (section.Entries is null || section.Entries.Length == 0)
            {
                errors.Add($"Раздел «{section.Id}» пуст.");
                continue;
            }

            foreach (GuideEntry? entry in section.Entries)
            {
                if (entry is null)
                {
                    errors.Add("Статья не может быть null.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.Id) || !IdPattern.IsMatch(entry.Id))
                {
                    errors.Add($"Некорректный идентификатор статьи: «{entry.Id}».");
                }
                else if (!entryIds.Add(entry.Id))
                {
                    errors.Add($"Дублирующийся идентификатор статьи: «{entry.Id}».");
                }

                if (string.IsNullOrWhiteSpace(entry.Title))
                {
                    errors.Add($"Статья «{entry.Id}» без заголовка.");
                }

                if (entry.Kind == GuideEntryKind.Teaser && string.IsNullOrWhiteSpace(entry.DlcNote))
                {
                    errors.Add($"Тизер «{entry.Id}» обязан иметь DlcNote.");
                }

                if (entry.Body is null || entry.Body.Length == 0)
                {
                    errors.Add($"Статья «{entry.Id}» без текста.");
                    continue;
                }

                foreach (string? line in entry.Body)
                {
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        errors.Add($"Статья «{entry.Id}» содержит пустой абзац.");
                    }
                    else if (line.Length > MaxLineLength)
                    {
                        errors.Add($"Статья «{entry.Id}»: строка длиннее {MaxLineLength} символов ({line.Length}).");
                    }
                }
            }
        }

        return errors;
    }
}
