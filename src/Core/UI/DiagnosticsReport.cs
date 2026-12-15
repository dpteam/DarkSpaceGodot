using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Input;

namespace DarkSpace.Core.UI;

/// <summary>
/// Безопасный снимок окружения для кнопки «Скопировать диагностику».
/// </summary>
/// <remarks>
/// Содержит только обезличенные технические данные: версии, ОС, рендерер, разрешение,
/// настройки звука и управления. Токены, пароли, коды комнат и личные пути сюда не входят;
/// строковые поля дополнительно чистятся <see cref="DiagnosticsReport.Sanitize"/>.
/// </remarks>
public sealed record DiagnosticsInput
{
    /// <summary>Версия игры (из <c>project.godot</c> или константы).</summary>
    public string GameVersion { get; init; } = WhatsNewCatalog.DefaultVersion;

    /// <summary>Имя ОС (например, «Windows»).</summary>
    public string OsName { get; init; } = string.Empty;

    /// <summary>Версия ОС (без имён пользователей и путей).</summary>
    public string OsVersion { get; init; } = string.Empty;

    /// <summary>Версия движка Godot.</summary>
    public string GodotVersion { get; init; } = string.Empty;

    /// <summary>Имя драйвера окна/дисплея (<c>DisplayServer.GetName()</c>).</summary>
    public string DisplayDriver { get; init; } = string.Empty;

    /// <summary>Метод рендеринга (<c>RenderingServer.GetCurrentRenderingMethod()</c>).</summary>
    public string Renderer { get; init; } = string.Empty;

    /// <summary>Строка GPU: производитель и адаптер.</summary>
    public string Gpu { get; init; } = string.Empty;

    /// <summary>Логическая ширина кадра (базовые 640).</summary>
    public int LogicalWidth { get; init; }

    /// <summary>Логическая высота кадра (базовые 480).</summary>
    public int LogicalHeight { get; init; }

    /// <summary>Ширина окна в пикселях (0 — неизвестно/headless).</summary>
    public int WindowWidth { get; init; }

    /// <summary>Высота окна в пикселях (0 — неизвестно/headless).</summary>
    public int WindowHeight { get; init; }

    /// <summary>Включён ли щадящий профиль устройства.</summary>
    public bool LowSpec { get; init; }

    /// <summary>Активна ли сетевая сессия (без кода комнаты и адресов).</summary>
    public bool NetworkActive { get; init; }

    /// <summary>Текущие настройки звука/управления.</summary>
    public GameSettings Settings { get; init; } = new();

    /// <summary>Название активного пресета громкости либо <see langword="null"/> для ручного режима.</summary>
    public string? ActivePresetTitle { get; init; }
}

/// <summary>
/// Чистый сборщик текста диагностики для буфера обмена.
/// </summary>
/// <remarks>
/// Без Godot-типов, без системных часов и без обращений к файловой системе. Форматирование
/// инвариантно к культуре (точка в дробных числах), а <see cref="Sanitize"/> вырезает
/// управляющие символы, имена пользователей в путях и значения токенов/кодов комнат.
/// </remarks>
public static class DiagnosticsReport
{
    /// <summary>Максимальная длина одного строкового поля.</summary>
    public const int MaxFieldLength = 160;

    private static readonly Regex UserPathPattern = new(
        @"[A-Za-z]:\\Users\\[^\\\s]+|/home/[^/\s]+|/Users/[^/\s]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    private static readonly Regex SecretPattern = new(
        @"(?<key>token|password|passwd|secret|room\s*code|roomcode|код\s*комнаты)\s*[:=]\s*\S+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    /// <summary>Собирает многострочный текст диагностики.</summary>
    /// <param name="input">Снимок окружения и настроек.</param>
    /// <returns>Готовый текст для буфера обмена (строки через <c>\n</c>).</returns>
    public static string Build(DiagnosticsInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        GameSettings settings = input.Settings ?? new GameSettings();
        ControlsSettings controls = settings.Controls ?? new ControlsSettings();

        var builder = new StringBuilder(1024);
        AppendLine(builder, "Dark Space — диагностика");
        AppendLine(builder, $"Версия игры: {WhatsNewCatalog.NormalizeVersion(input.GameVersion)}");
        AppendLine(builder, $"ОС: {JoinFields(input.OsName, input.OsVersion)}");
        AppendLine(builder, $"Godot: {Sanitize(input.GodotVersion)}");
        AppendLine(builder, $"Драйвер окна: {Sanitize(input.DisplayDriver)} · рендер: {Sanitize(input.Renderer)}");
        AppendLine(builder, $"GPU: {Sanitize(input.Gpu)}");
        AppendLine(builder, $"Разрешение: {FormatResolution(input.LogicalWidth, input.LogicalHeight)} · окно: {FormatResolution(input.WindowWidth, input.WindowHeight)} · LowSpec: {YesNo(input.LowSpec)}");
        AppendLine(builder, $"Сеть: {(input.NetworkActive ? "активна (без кода комнаты)" : "офлайн")}");

        string preset = string.IsNullOrWhiteSpace(input.ActivePresetTitle)
            ? "вручную"
            : Sanitize(input.ActivePresetTitle);
        AppendLine(
            builder,
            "Звук: пресет " + preset
            + $" · мастер {Percent(settings.MasterVolume)}"
            + $" · музыка {Percent(settings.MusicVolume)}"
            + $" · эмбиент {Percent(settings.AmbienceVolume)}"
            + $" · эффекты {Percent(settings.EffectsVolume)}"
            + $" · интерфейс {Percent(settings.UiVolume)}");
        AppendLine(builder, $"Звук: Mute {YesNo(settings.Muted)} · SpacePlasma {YesNo(settings.SpacePlasma)}");

        AppendLine(
            builder,
            $"Управление: профиль {controls.FlightProfile} · подсказки {controls.HintLayout}"
            + $" · мышь {Fixed2(controls.MouseSensitivity)}"
            + $" · стик {Fixed2(controls.StickSensitivity)}"
            + $" · мёртвая зона {Fixed2(controls.StickDeadzone)}"
            + $" · экспонента {Fixed2(controls.StickExponent)}"
            + $" · обзор {Fixed2(controls.LookSensitivity)}");
        AppendLine(
            builder,
            "Управление: инверсия тангажа " + YesNo(controls.InvertFlightY)
            + " · инверсия обзора " + YesNo(controls.InvertLookY)
            + " · вибрация " + YesNo(controls.VibrationEnabled)
            + " · удержание подтверждения " + YesNo(controls.HoldToConfirm)
            + " · Esc удержанием " + YesNo(controls.HoldToExitKeyboard)
            + " · подсказки " + YesNo(controls.ShowHints));

        return builder.ToString().TrimEnd('\n');
    }

    /// <summary>
    /// Очищает строковое поле диагностики: убирает управляющие символы и переводы строк,
    /// скрывает имена пользователей в путях и значения токенов/кодов комнат, ограничивает длину.
    /// </summary>
    /// <param name="value">Сырое значение.</param>
    /// <returns>Безопасная строка (или «—» для пустого значения).</returns>
    public static string Sanitize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "—";
        }

        var builder = new StringBuilder(Math.Min(value.Length, MaxFieldLength + 8));
        foreach (char c in value)
        {
            builder.Append(char.IsControl(c) ? ' ' : c);
        }

        string text = builder.ToString().Trim();
        try
        {
            text = UserPathPattern.Replace(text, "…");
            text = SecretPattern.Replace(text, "${key}: [скрыто]");
        }
        catch (RegexMatchTimeoutException)
        {
            return "[скрыто]";
        }

        text = text.Trim();
        if (text.Length > MaxFieldLength)
        {
            text = text[..MaxFieldLength] + "…";
        }

        return text.Length == 0 ? "—" : text;
    }

    private static void AppendLine(StringBuilder builder, string line) => builder.Append(line).Append('\n');

    private static string JoinFields(string? first, string? second)
    {
        string left = Sanitize(first);
        string right = Sanitize(second);
        if (left == "—")
        {
            return right;
        }

        return right == "—" ? left : left + " " + right;
    }

    private static string FormatResolution(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return "неизвестно";
        }

        return string.Create(CultureInfo.InvariantCulture, $"{width}×{height}");
    }

    private static string Percent(float value)
    {
        float safe = float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
        int percent = (int)Math.Round(safe * 100f, MidpointRounding.AwayFromZero);
        return percent.ToString(CultureInfo.InvariantCulture) + "%";
    }

    private static string Fixed2(float value)
    {
        float safe = float.IsFinite(value) ? value : 0f;
        return safe.ToString("0.00", CultureInfo.InvariantCulture);
    }

    private static string YesNo(bool value) => value ? "да" : "нет";
}
