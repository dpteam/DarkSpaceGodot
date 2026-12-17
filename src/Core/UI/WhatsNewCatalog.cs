using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Versioning;

namespace DarkSpace.Core.UI;

/// <summary>
/// Одна запись экрана «Что нового»: короткий заголовок и пояснение в одну-две строки.
/// </summary>
/// <param name="Title">Заголовок изменения.</param>
/// <param name="Summary">Краткое описание без спойлеров и скрытых деталей.</param>
public sealed record WhatsNewEntry(string Title, string Summary);

/// <summary>
/// Чистый каталог последних изменений для экрана «Что нового» в главном меню.
/// </summary>
/// <remarks>
/// Не зависит от Godot и системных часов: версия либо передаётся из <c>ProjectSettings</c>
/// на границе UI, либо берётся из <see cref="DefaultVersion"/>. Список ведётся вручную и
/// описывает только видимые игроку возможности текущей сборки.
/// </remarks>
public static class WhatsNewCatalog
{
    /// <summary>Версия по умолчанию (резерв, если <c>project.godot</c> недоступен).</summary>
    public const string DefaultVersion = GameVersion.Version;

    /// <summary>Максимальная длина нормализованной строки версии.</summary>
    public const int MaxVersionLength = 32;

    /// <summary>Максимальная длина заголовка записи.</summary>
    public const int MaxTitleLength = 40;

    /// <summary>Максимальная длина описания записи.</summary>
    public const int MaxSummaryLength = 160;

    private static readonly WhatsNewEntry[] EntriesInternal =
    {
        new("Кооп-пинги", "Метка P — 6 типов маркеров с ником и дистанцией: язык экипажа без микрофона."),
        new("Сходка недели", "Сходка от недели и сида мира, доска почёта и «Печать признания»."),
        new("Живая станция", "CRT-табло с новостями, слухи бармена и сводка «Пока вас не было»."),
        new("Профили полёта", "ClassicElite и Frontier6DOF, чувствительность, мёртвая зона и кривые стика."),
        new("Смена и станция", "3D-интро, доска L, рынок M, заправка R, «Каскадёр» J и автонавигация N."),
        new("Колесо эмоций", "V — 8 процедурных жестов колобка, баннер и реплика в чат."),
        new("Сеть и кооп", "Вход по коду комнаты, роли и управление, общий хаб и плавный док."),
        new("Портальные переходы", "Панели меню, пауза и смена сцен уходят в портал; в LowSpec переход короче."),
        new("Меню и исправления", "Пресеты звука, «Скопировать диагностику», честное «Продолжить», геймпад-глифы."),
        new("0.3.0: голос и вселенная", "TTS и субтитры, песочница, розыск, сохранения-слоты, грозы, СМИ и дневник."),
    };

    /// <summary>Последние изменения в порядке показа (сверху вниз).</summary>
    public static IReadOnlyList<WhatsNewEntry> Entries => EntriesInternal;

    /// <summary>
    /// Нормализует строку версии: убирает управляющие символы и лишние пробелы,
    /// ограничивает длину, а при пустом значении возвращает <see cref="DefaultVersion"/>.
    /// </summary>
    /// <param name="raw">Сырая версия из <c>ProjectSettings</c> или константы.</param>
    /// <returns>Очищенная версия, пригодная для показа и диагностики.</returns>
    public static string NormalizeVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return DefaultVersion;
        }

        var builder = new StringBuilder(Math.Min(raw.Length, MaxVersionLength));
        bool previousSpace = false;
        foreach (char c in raw)
        {
            char next = char.IsControl(c) || char.IsWhiteSpace(c) ? ' ' : c;
            if (next == ' ')
            {
                if (builder.Length == 0 || previousSpace)
                {
                    continue;
                }

                previousSpace = true;
                builder.Append(' ');
                continue;
            }

            previousSpace = false;
            if (builder.Length < MaxVersionLength)
            {
                builder.Append(next);
            }
        }

        string cleaned = builder.ToString().Trim();
        return cleaned.Length == 0 ? DefaultVersion : cleaned;
    }

    /// <summary>Короткая версия для бейджа в углу меню: «v0.3.0».</summary>
    /// <param name="version">Версия (может быть <see langword="null"/>).</param>
    /// <returns>Строка с префиксом <c>v</c>.</returns>
    public static string VersionBadge(string? version) => "v" + NormalizeVersion(version);

    /// <summary>Подпись версии для заголовка панели: «версия 0.3.0».</summary>
    /// <param name="version">Версия (может быть <see langword="null"/>).</param>
    /// <returns>Человекочитаемая подпись версии.</returns>
    public static string VersionLabel(string? version) => "версия " + NormalizeVersion(version);

    /// <summary>Текстовое представление каталога (для тестов, буфера обмена и отладки).</summary>
    /// <param name="version">Версия сборки.</param>
    /// <returns>Многострочный список «• Заголовок — описание».</returns>
    public static IReadOnlyList<string> ToPlainLines(string? version)
    {
        var lines = new List<string>(EntriesInternal.Length + 1)
        {
            $"Dark Space — что нового ({VersionLabel(version)})",
        };

        foreach (WhatsNewEntry entry in EntriesInternal)
        {
            lines.Add($"• {entry.Title} — {entry.Summary}");
        }

        return lines;
    }
}
