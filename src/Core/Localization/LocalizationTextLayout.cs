using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Бюджет вёрстки текста на экране 640×480: ширина, кегль, число строк и лимит символов.
/// </summary>
/// <param name="Name">Имя пресета (для диагностики).</param>
/// <param name="MaxWidthPx">Максимальная ширина текста в пикселях.</param>
/// <param name="FontSize">Кегль шрифта в пикселях.</param>
/// <param name="MaxLines">Максимальное число строк.</param>
/// <param name="MaxCharacters">Максимальная длина в Unicode-символах (с пробелами).</param>
/// <param name="AllowWordWrap">Разрешён ли перенос по словам.</param>
public sealed record LocalizationLayoutPreset(
    string Name,
    float MaxWidthPx,
    int FontSize,
    int MaxLines,
    int MaxCharacters,
    bool AllowWordWrap);

/// <summary>
/// Константы и пресеты вёрстки локализованного текста для базового разрешения 640×480.
/// </summary>
public static class LocalizationTextLayout
{
    /// <summary>Базовая ширина кадра PS1 UI.</summary>
    public const int ScreenWidth = 640;

    /// <summary>Базовая высота кадра PS1 UI.</summary>
    public const int ScreenHeight = 480;

    /// <summary>Безопасное поле панели от края экрана.</summary>
    public const int SafeMargin = 16;

    /// <summary>Доступная ширина контента панели (640 − 2×16).</summary>
    public const int ContentWidth = ScreenWidth - (SafeMargin * 2);

    /// <summary>Кнопка главного меню / настроек: одна строка, без переноса.</summary>
    public static LocalizationLayoutPreset MenuButton { get; } = new(
        "MenuButton",
        MaxWidthPx: 220f,
        FontSize: 12,
        MaxLines: 1,
        MaxCharacters: 22,
        AllowWordWrap: false);

    /// <summary>Строка HUD: одна строка, без переноса.</summary>
    public static LocalizationLayoutPreset HudLine { get; } = new(
        "HudLine",
        MaxWidthPx: 280f,
        FontSize: 10,
        MaxLines: 1,
        MaxCharacters: 36,
        AllowWordWrap: false);

    /// <summary>Ячейка торговой таблицы/списка: одна короткая строка.</summary>
    public static LocalizationLayoutPreset TradeRow { get; } = new(
        "TradeRow",
        MaxWidthPx: 200f,
        FontSize: 10,
        MaxLines: 1,
        MaxCharacters: 26,
        AllowWordWrap: false);

    /// <summary>Заголовок панели: одна строка крупным кеглем.</summary>
    public static LocalizationLayoutPreset HeaderTitle { get; } = new(
        "HeaderTitle",
        MaxWidthPx: ContentWidth,
        FontSize: 18,
        MaxLines: 1,
        MaxCharacters: 30,
        AllowWordWrap: false);

    /// <summary>Реплика диалога: до трёх строк с переносом.</summary>
    public static LocalizationLayoutPreset DialogLine { get; } = new(
        "DialogLine",
        MaxWidthPx: 488f,
        FontSize: 11,
        MaxLines: 3,
        MaxCharacters: 150,
        AllowWordWrap: true);

    /// <summary>Основной текст панели/путеводителя: до четырёх строк с переносом.</summary>
    public static LocalizationLayoutPreset PanelBody { get; } = new(
        "PanelBody",
        MaxWidthPx: 560f,
        FontSize: 11,
        MaxLines: 4,
        MaxCharacters: 180,
        AllowWordWrap: true);

    /// <summary>Все пресеты в детерминированном порядке.</summary>
    public static IReadOnlyList<LocalizationLayoutPreset> Presets { get; } = new[]
    {
        MenuButton,
        HudLine,
        TradeRow,
        HeaderTitle,
        DialogLine,
        PanelBody,
    };

    /// <summary>Возвращает пресет по имени или <see langword="null"/>.</summary>
    /// <param name="name">Имя пресета.</param>
    public static LocalizationLayoutPreset? GetPreset(string? name)
    {
        for (int i = 0; i < Presets.Count; i++)
        {
            if (string.Equals(Presets[i].Name, name, StringComparison.Ordinal))
            {
                return Presets[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Подбирает пресет по префиксу ключа (<c>menu.</c>, <c>hud.</c>, <c>trade.</c>,
    /// <c>dialog.</c>, <c>title.</c>); для остальных ключей — <see cref="PanelBody"/>.
    /// </summary>
    /// <param name="key">Ключ локализации.</param>
    public static LocalizationLayoutPreset ForKey(string key)
    {
        if (key.StartsWith("menu.", StringComparison.Ordinal))
        {
            return MenuButton;
        }

        if (key.StartsWith("hud.", StringComparison.Ordinal))
        {
            return HudLine;
        }

        if (key.StartsWith("trade.", StringComparison.Ordinal))
        {
            return TradeRow;
        }

        if (key.StartsWith("title.", StringComparison.Ordinal))
        {
            return HeaderTitle;
        }

        if (key.StartsWith("dialog.", StringComparison.Ordinal))
        {
            return DialogLine;
        }

        return PanelBody;
    }
}
