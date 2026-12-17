using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Diary;

/// <summary>Формат экспорта дневника.</summary>
public enum DiaryExportFormat
{
    /// <summary>Простой текст для буфера обмена или чата.</summary>
    PlainText = 0,

    /// <summary>Markdown для файла/летописи.</summary>
    Markdown = 1,

    /// <summary>JSON schema 1 (полное состояние для резервной копии).</summary>
    Json = 2,
}

/// <summary>Параметры экспорта сводки смены и дневника.</summary>
public sealed class DiaryExportOptions
{
    /// <summary>Формат результата.</summary>
    public DiaryExportFormat Format { get; init; } = DiaryExportFormat.PlainText;

    /// <summary>Включать ручные заметки.</summary>
    public bool IncludeManual { get; init; } = true;

    /// <summary>Включать автозаписи.</summary>
    public bool IncludeAuto { get; init; } = true;

    /// <summary>Только закреплённые записи.</summary>
    public bool PinnedOnly { get; init; }

    /// <summary>Фильтр по главе (без учёта регистра) или <see langword="null"/>.</summary>
    public string? Chapter { get; init; }

    /// <summary>Максимум записей в сводке (0 — без ограничения, но не более 400).</summary>
    public int MaxEntries { get; init; } = 60;

    /// <summary>Включать связи (чат/СМИ/достижения/скриншоты/записи).</summary>
    public bool IncludeLinks { get; init; } = true;

    /// <summary>Маскировать личные данные в итоговом тексте (всегда включено для безопасности).</summary>
    public bool ShareSafe { get; init; } = true;

    /// <summary>Игровая секунда для голоса/подписи; отрицательное значение — самая новая запись.</summary>
    public long NowSecond { get; init; } = -1L;

    /// <summary>Тон голоса (по умолчанию — тон дневника).</summary>
    public DiaryTone? ToneOverride { get; init; }

    /// <summary>Максимальная длина текста одной записи в сводке, символы.</summary>
    public int MaxTextPerEntry { get; init; } = 700;
}

/// <summary>Статистика и метаданные экспортируемой сводки.</summary>
/// <param name="EntryCount">Сколько записей попало в сводку.</param>
/// <param name="Skipped">Сколько записей отсечено лимитом.</param>
/// <param name="Tone">Тон голоса.</param>
/// <param name="Format">Формат.</param>
/// <param name="PeriodLine">Строка периода.</param>
/// <param name="StatsLine">Строка статистики.</param>
public sealed record DiaryExportInfo(
    int EntryCount,
    int Skipped,
    DiaryTone Tone,
    DiaryExportFormat Format,
    string PeriodLine,
    string StatsLine);

/// <summary>
/// Детерминированный экспорт дневника: сводка смены, летопись, доля одной записи.
/// </summary>
/// <remarks>
/// <para>
/// Экспорт не использует системные часы, культуру системы и случайность: период, порядок
/// записей, голосовые реплики и статистика выводятся из игровых секунд и мирового сида.
/// Записи упорядочиваются по игровому времени (старые → новые); при превышении
/// <see cref="DiaryExportOptions.MaxEntries"/> в сводку попадают сначала закреплённые и
/// важные записи, затем более новые, после чего они снова сортируются по времени.
/// </para>
/// <para>
/// Итоговый текст всегда проходит <see cref="DiarySafety.MaskPrivate"/>, поэтому путями,
/// почтой и токенами поделиться не получится, даже если они были в исходном тексте.
/// </para>
/// </remarks>
public static class DiaryExport
{
    /// <summary>Абсолютный предел числа записей в одной сводке.</summary>
    public const int AbsoluteMaxEntries = 400;

    /// <summary>Собирает сводку смены («летопись») в выбранном формате.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="options">Параметры (необязательно).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string BuildSummary(DiaryState state, DiaryExportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        DiaryExportOptions resolved = options ?? new DiaryExportOptions();
        if (resolved.Format == DiaryExportFormat.Json)
        {
            return state.ToJson();
        }

        DiaryExportInfo info = Export(state, resolved, out string text);
        _ = info;
        return text;
    }

    /// <summary>Собирает сводку и возвращает её метаданные (счётчики, период, тон).</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="options">Параметры (необязательно).</param>
    /// <param name="summary">Готовая строка экспорта.</param>
    public static DiaryExportInfo Export(DiaryState state, DiaryExportOptions? options, out string summary)
    {
        ArgumentNullException.ThrowIfNull(state);
        DiaryExportOptions resolved = options ?? new DiaryExportOptions();
        DiaryTone tone = resolved.ToneOverride.HasValue && Enum.IsDefined(typeof(DiaryTone), resolved.ToneOverride.Value)
            ? resolved.ToneOverride.Value
            : state.Tone;
        if (resolved.Format == DiaryExportFormat.Json)
        {
            string json = state.ToJson();
            summary = json;
            return new DiaryExportInfo(state.Store.Count, 0, tone, DiaryExportFormat.Json, string.Empty, string.Empty);
        }

        IReadOnlyList<DiaryEntry> all = state.Store.CaptureEntries();
        var matched = new List<DiaryEntry>(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            DiaryEntry entry = all[i];
            if (entry.Kind == DiaryEntryKind.Manual && !resolved.IncludeManual)
            {
                continue;
            }

            if (entry.Kind == DiaryEntryKind.Auto && !resolved.IncludeAuto)
            {
                continue;
            }

            if (resolved.PinnedOnly && !entry.IsPinned)
            {
                continue;
            }

            if (resolved.Chapter != null
                && !string.Equals(entry.Chapter, resolved.Chapter.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            matched.Add(entry);
        }

        int maxEntries = Math.Clamp(resolved.MaxEntries, 0, AbsoluteMaxEntries);
        int skipped = 0;
        if (maxEntries > 0 && matched.Count > maxEntries)
        {
            var ranked = new List<DiaryEntry>(matched);
            ranked.Sort(CompareForSelection);
            skipped = ranked.Count - maxEntries;
            ranked.RemoveRange(maxEntries, skipped);
            matched = ranked;
        }

        matched.Sort(CompareChronological);
        long newest = matched.Count > 0 ? matched[^1].GameSecond : 0L;
        long nowSecond = resolved.NowSecond >= 0L ? resolved.NowSecond : newest;
        DiaryStatistics stats = state.Statistics();
        string periodLine = stats.Total > 0
            ? DiaryText.FormatDate(stats.OldestSecond) + " — " + DiaryText.FormatDate(stats.NewestSecond)
            : "записей пока нет";
        string statsLine = "всего " + stats.Total.ToString(CultureInfo.InvariantCulture)
            + " · ручных " + stats.Manual.ToString(CultureInfo.InvariantCulture)
            + " · авто " + stats.Auto.ToString(CultureInfo.InvariantCulture)
            + " · закреплено " + stats.Pinned.ToString(CultureInfo.InvariantCulture)
            + " · важных " + stats.MajorOrHistoric.ToString(CultureInfo.InvariantCulture);
        string text = Build(state, resolved, tone, matched, stats, periodLine, statsLine, nowSecond);
        summary = DiarySafety.MaskPrivate(text);
        return new DiaryExportInfo(matched.Count, skipped, tone, resolved.Format, periodLine, statsLine);
    }

    /// <summary>Собирает безопасный фрагмент одной записи для публикации/чата.</summary>
    /// <param name="state">Дневник.</param>
    /// <param name="entryId">Идентификатор записи.</param>
    /// <param name="options">Параметры (используются формат и тон).</param>
    /// <returns>Текст записи или пустая строка, если запись не найдена.</returns>
    public static string BuildShareExcerpt(DiaryState state, ulong entryId, DiaryExportOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        DiaryEntry? entry = state.Store.Get(entryId);
        if (entry == null)
        {
            return string.Empty;
        }

        DiaryExportOptions resolved = options ?? new DiaryExportOptions();
        DiaryTone tone = resolved.ToneOverride.HasValue && Enum.IsDefined(typeof(DiaryTone), resolved.ToneOverride.Value)
            ? resolved.ToneOverride.Value
            : state.Tone;
        long nowSecond = resolved.NowSecond >= 0L ? resolved.NowSecond : entry.GameSecond;
        string text;
        if (resolved.Format == DiaryExportFormat.Json)
        {
            text = BuildExcerptJson(entry, tone);
        }
        else
        {
            var builder = new StringBuilder(512);
            bool markdown = resolved.Format == DiaryExportFormat.Markdown;
            if (markdown)
            {
                builder.Append("## ").Append(entry.Title).Append('\n').Append('\n');
            }
            else
            {
                builder.Append(entry.Title).Append('\n');
            }

            builder.Append(entry.Kind == DiaryEntryKind.Manual ? "Заметка" : "Автозапись")
                .Append(" · ")
                .Append(DiaryText.FormatDate(entry.GameSecond))
                .Append(" · ")
                .Append(entry.Place.FormatShort())
                .Append(" · ")
                .Append(DiaryText.ToneLabel(entry.Tone))
                .Append('\n');
            if (entry.Text.Length > 0)
            {
                builder.Append(entry.Text).Append('\n');
            }

            AppendMeta(builder, entry, resolved, markdown);
            builder.Append('\n').Append(DiaryVoice.Farewell(tone, state.WorldSeed, nowSecond, 1));
            text = builder.ToString();
        }

        return DiarySafety.MaskPrivate(text);
    }

    /// <summary>Возвращает отформатированную строку метаданных записи (дата, место, теги).</summary>
    /// <param name="entry">Запись.</param>
    public static string FormatEntryStamp(DiaryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return DiaryText.FormatDate(entry.GameSecond) + " · " + entry.Place.FormatShort()
            + " · " + DiaryText.ImportanceLabel(entry.Importance)
            + (entry.IsPinned ? " · ★" : string.Empty)
            + (entry.Chapter.Length > 0 ? " · " + entry.Chapter : string.Empty);
    }

    private static string Build(
        DiaryState state,
        DiaryExportOptions options,
        DiaryTone tone,
        IReadOnlyList<DiaryEntry> entries,
        DiaryStatistics stats,
        string periodLine,
        string statsLine,
        long nowSecond)
    {
        bool markdown = options.Format == DiaryExportFormat.Markdown;
        var builder = new StringBuilder(512 + (entries.Count * 128));
        if (markdown)
        {
            builder.Append("# Дневник пилота — ").Append(DiaryText.ToneLabel(tone)).Append('\n').Append('\n');
            builder.Append("> ").Append(DiaryVoice.Greeting(tone, state.WorldSeed, nowSecond)).Append('\n').Append('\n');
            builder.Append("- Период: ").Append(periodLine).Append('\n');
            builder.Append("- Записи: ").Append(statsLine).Append('\n');
            builder.Append("- Глав: ").Append(DiaryManualNotes.ListChapters(state).Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
            builder.Append('\n');
        }
        else
        {
            builder.Append("=== ДНЕВНИК ПИЛОТА — ").Append(DiaryText.ToneLabel(tone).ToUpperInvariant()).Append(" ===\n");
            builder.Append(DiaryVoice.Greeting(tone, state.WorldSeed, nowSecond)).Append('\n');
            builder.Append("Период: ").Append(periodLine).Append('\n');
            builder.Append("Записи: ").Append(statsLine).Append('\n');
            builder.Append(DiaryVoice.Quip(tone, state.WorldSeed, nowSecond)).Append('\n');
            builder.Append('\n');
        }

        if (stats.Tags.Count > 0)
        {
            builder.Append("Теги: ");
            int shownTags = Math.Min(stats.Tags.Count, 8);
            for (int i = 0; i < shownTags; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append('#').Append(stats.Tags[i].Tag).Append(' ').Append('(')
                    .Append(stats.Tags[i].Count.ToString(CultureInfo.InvariantCulture)).Append(')');
            }

            builder.Append('\n').Append('\n');
        }

        if (entries.Count == 0)
        {
            builder.Append(DiaryVoice.EmptyHint(tone, state.WorldSeed, nowSecond)).Append('\n');
        }
        else
        {
            string lastChapter = string.Empty;
            for (int i = 0; i < entries.Count; i++)
            {
                DiaryEntry entry = entries[i];
                if (entry.Chapter.Length > 0 && !string.Equals(entry.Chapter, lastChapter, StringComparison.OrdinalIgnoreCase))
                {
                    if (markdown)
                    {
                        builder.Append("## Глава: ").Append(entry.Chapter).Append('\n').Append('\n');
                    }
                    else
                    {
                        builder.Append("--- ").Append(entry.Chapter.ToUpperInvariant()).Append(" ---\n");
                    }
                }

                lastChapter = entry.Chapter.Length > 0 ? entry.Chapter : lastChapter;
                AppendEntry(builder, entry, options, markdown);
            }
        }

        builder.Append('\n').Append(DiaryVoice.Farewell(tone, state.WorldSeed, nowSecond));
        return builder.ToString();
    }

    private static void AppendEntry(StringBuilder builder, DiaryEntry entry, DiaryExportOptions options, bool markdown)
    {
        if (markdown)
        {
            builder.Append("### ").Append(entry.Title).Append('\n');
            builder.Append('*').Append(FormatEntryStamp(entry)).Append('*').Append('\n').Append('\n');
            if (entry.Text.Length > 0)
            {
                builder.Append(Truncate(entry.Text, options.MaxTextPerEntry)).Append('\n').Append('\n');
            }
        }
        else
        {
            builder.Append('[').Append(FormatEntryStamp(entry)).Append("] ").Append(entry.Title).Append('\n');
            if (entry.Text.Length > 0)
            {
                builder.Append("  ").Append(Truncate(entry.Text, options.MaxTextPerEntry)).Append('\n');
            }
        }

        AppendMeta(builder, entry, options, markdown);
        if (!markdown)
        {
            builder.Append('\n');
        }
    }

    private static void AppendMeta(StringBuilder builder, DiaryEntry entry, DiaryExportOptions options, bool markdown)
    {
        bool any = false;
        if (entry.Tags.Count > 0)
        {
            builder.Append(markdown ? "Теги: " : "  Теги: ");
            for (int i = 0; i < entry.Tags.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append('#').Append(entry.Tags[i]);
            }

            builder.Append('\n');
            any = true;
        }

        if (entry.Participants.Count > 0)
        {
            builder.Append(markdown ? "Участники: " : "  Участники: ").Append(string.Join(", ", entry.Participants)).Append('\n');
            any = true;
        }

        if (options.IncludeLinks && DiaryLinks.HasAnyLink(entry))
        {
            builder.Append(markdown ? "Связи: " : "  Связи: ").Append(DiaryLinks.Describe(entry)).Append('\n');
            any = true;
        }

        if (any && markdown)
        {
            builder.Append('\n');
        }
    }

    private static string BuildExcerptJson(DiaryEntry entry, DiaryTone tone)
    {
        var builder = new StringBuilder(256);
        builder.Append("{\"id\":").Append(entry.Id.ToString(CultureInfo.InvariantCulture));
        builder.Append(",\"kind\":").Append(((int)entry.Kind).ToString(CultureInfo.InvariantCulture));
        builder.Append(",\"title\":\"").Append(EscapeJson(entry.Title)).Append('"');
        builder.Append(",\"text\":\"").Append(EscapeJson(entry.Text)).Append('"');
        builder.Append(",\"gameSecond\":").Append(entry.GameSecond.ToString(CultureInfo.InvariantCulture));
        builder.Append(",\"place\":\"").Append(EscapeJson(entry.Place.CanonicalId)).Append('"');
        builder.Append(",\"tone\":").Append(((int)tone).ToString(CultureInfo.InvariantCulture));
        builder.Append(",\"chapter\":\"").Append(EscapeJson(entry.Chapter)).Append('"');
        builder.Append(",\"color\":").Append(((int)entry.Color).ToString(CultureInfo.InvariantCulture));
        builder.Append(",\"isPinned\":").Append(entry.IsPinned ? "true" : "false");
        builder.Append('}');
        return builder.ToString();
    }

    private static string EscapeJson(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length + 8);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            switch (c)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (c < ' ')
                    {
                        builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    private static string Truncate(string text, int maxLength)
    {
        int limit = Math.Clamp(maxLength, 32, DiaryEntry.MaxTextLength);
        if (text.Length <= limit)
        {
            return text;
        }

        string cut = text.Substring(0, limit);
        if (cut.Length > 0 && char.IsHighSurrogate(cut[^1]))
        {
            cut = cut.Substring(0, cut.Length - 1);
        }

        return cut.TrimEnd() + "…";
    }

    private static int CompareForSelection(DiaryEntry left, DiaryEntry right)
    {
        if (left.IsPinned != right.IsPinned)
        {
            return left.IsPinned ? -1 : 1;
        }

        int byImportance = right.Importance.CompareTo(left.Importance);
        if (byImportance != 0)
        {
            return byImportance;
        }

        int byScore = right.ImportanceScore.CompareTo(left.ImportanceScore);
        if (byScore != 0)
        {
            return byScore;
        }

        int byTime = right.GameSecond.CompareTo(left.GameSecond);
        return byTime != 0 ? byTime : right.Id.CompareTo(left.Id);
    }

    private static int CompareChronological(DiaryEntry left, DiaryEntry right)
    {
        int byTime = left.GameSecond.CompareTo(right.GameSecond);
        return byTime != 0 ? byTime : left.Id.CompareTo(right.Id);
    }
}
