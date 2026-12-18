using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Сохраняемое представление настроек панели чтения СМИ (schema 1): закладки и режимы показа.
/// </summary>
/// <remarks>
/// DTO отделён от <see cref="MediaReaderPreferences"/>, чтобы JSON-схема была явной и
/// переживала переименования внутренних полей. Все числовые перечисления хранятся как числа:
/// старые значения не ломаются при добавлении новых вариантов в конец.
/// </remarks>
public sealed class MediaReaderSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид, к которому относятся закладки.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Режим заголовка: 0 — перевод, 1 — инопланетный оригинал.</summary>
    public int TitleMode { get; set; }

    /// <summary>Порядок сортировки ленты.</summary>
    public int Sort { get; set; }

    /// <summary>Последняя вкладка.</summary>
    public int Tab { get; set; }

    /// <summary>Показывать устаревшие выпуски.</summary>
    public bool IncludeExpired { get; set; } = true;

    /// <summary>Закладки (порядок нормализуется при загрузке).</summary>
    public List<ulong> Bookmarks { get; set; } = new();

    /// <summary>Возвращает исправленную копию: допустимые перечисления, сортировка, лимит и дубликаты.</summary>
    public MediaReaderSaveState Clamped()
    {
        var result = new MediaReaderSaveState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            WorldSeed = WorldSeed,
            TitleMode = ClampEnum(TitleMode, typeof(MediaReaderTitleMode)),
            Sort = ClampEnum(Sort, typeof(MediaReaderSort)),
            Tab = ClampEnum(Tab, typeof(MediaReaderTab)),
            IncludeExpired = IncludeExpired,
            Bookmarks = new List<ulong>(MediaReaderPreferences.MaxBookmarks),
        };
        IReadOnlyList<ulong> source = Bookmarks ?? (IReadOnlyList<ulong>)Array.Empty<ulong>();
        var seen = new HashSet<ulong>();
        for (int i = 0; i < source.Count; i++)
        {
            ulong id = source[i];
            if (result.Bookmarks.Count >= MediaReaderPreferences.MaxBookmarks)
            {
                break;
            }

            if (seen.Add(id))
            {
                result.Bookmarks.Add(id);
            }
        }

        result.Bookmarks.Sort();
        return result;
    }

    private static int ClampEnum(int value, Type enumType)
    {
        if (Enum.IsDefined(enumType, value))
        {
            return value;
        }

        return 0;
    }
}
