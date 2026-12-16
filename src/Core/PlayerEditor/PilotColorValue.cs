using System;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>Цветовой компонент внешности колобка-пилота.</summary>
public enum PilotColorSlot
{
    /// <summary>Основной цвет тела/комбинезона (поле <c>PrimaryColor</c>).</summary>
    Primary = 0,

    /// <summary>Акцентный цвет отделки (поле <c>AccentColor</c>).</summary>
    Accent = 1,

    /// <summary>Цвет глаз/визора (поле <c>EyeColor</c>).</summary>
    Eye = 2,

    /// <summary>Цвет обуви (поле <c>BootColor</c>).</summary>
    Boot = 3,

    /// <summary>Цвет скафандра/одежды (поле <c>SuitColor</c>).</summary>
    Suit = 4,
}

/// <summary>
/// Произвольный RGB-цвет одного компонента внешности с признаком «свой цвет» (вне палитры).
/// </summary>
/// <param name="R">Красная компонента 0..255.</param>
/// <param name="G">Зелёная компонента 0..255.</param>
/// <param name="B">Синяя компонента 0..255.</param>
/// <param name="IsCustom">Цвет выбран вручную (HEX-ввод или RGB-ползунки), а не свотч палитры.</param>
/// <remarks>
/// Чистое значение без Godot-типов. В JSON профиля по-прежнему хранятся строки <c>#RRGGBB</c>
/// (<c>primaryColor</c>, <c>accentColor</c> и т.д.) и булевы флаги <c>*ColorCustom</c>; этот тип —
/// удобная обёртка для UI и моделей, позволяющая читать/менять каналы RGB без ручного разбора строк.
/// </remarks>
public readonly record struct PilotColorValue(byte R, byte G, byte B, bool IsCustom = false)
{
    /// <summary>Цвет в формате <c>#RRGGBB</c> (верхний регистр).</summary>
    public string Hex => PilotPaletteCatalog.ToHex(R, G, B);

    /// <summary>
    /// Создаёт цвет из целочисленных каналов 0..255 с зажимом значений в допустимый диапазон.
    /// </summary>
    /// <param name="r">Красный канал (зажимается в 0..255).</param>
    /// <param name="g">Зелёный канал (зажимается в 0..255).</param>
    /// <param name="b">Синий канал (зажимается в 0..255).</param>
    /// <param name="isCustom">Признак «свой цвет».</param>
    /// <returns>Нормализованный цвет.</returns>
    public static PilotColorValue FromRgb(int r, int g, int b, bool isCustom = true)
        => new(
            (byte)Math.Clamp(r, 0, 255),
            (byte)Math.Clamp(g, 0, 255),
            (byte)Math.Clamp(b, 0, 255),
            isCustom);

    /// <summary>
    /// Разбирает строку HEX (<c>#RRGGBB</c> или <c>RRGGBB</c>) и возвращает цвет.
    /// </summary>
    /// <param name="text">Строка цвета (может быть <see langword="null"/>).</param>
    /// <param name="color">Разобранный цвет; при ошибке — чёрный с <see langword="false"/> в <see cref="IsCustom"/>.</param>
    /// <param name="isCustom">Признак «свой цвет» для успешного результата.</param>
    /// <returns><see langword="true"/>, если строка является корректным цветом.</returns>
    public static bool TryParse(string? text, out PilotColorValue color, bool isCustom = false)
    {
        if (PilotPaletteCatalog.TryParseHex(text, out byte r, out byte g, out byte b))
        {
            color = new PilotColorValue(r, g, b, isCustom);
            return true;
        }

        color = new PilotColorValue(0, 0, 0, false);
        return false;
    }

    /// <summary>
    /// Разбирает строку HEX или возвращает запасной цвет (без исключений).
    /// </summary>
    /// <param name="text">Строка цвета (может быть <see langword="null"/> или битой).</param>
    /// <param name="fallback">Запасной цвет для мусора.</param>
    /// <param name="isCustom">Признак «свой цвет» для успешного разбора.</param>
    /// <returns>Корректный цвет.</returns>
    public static PilotColorValue FromHexOrDefault(string? text, PilotColorValue fallback, bool isCustom = false)
        => TryParse(text, out PilotColorValue parsed, isCustom) ? parsed : fallback;

    /// <summary>Возвращает копию цвета с указанным признаком «свой цвет».</summary>
    /// <param name="isCustom">Новый признак.</param>
    /// <returns>Новое значение цвета.</returns>
    public PilotColorValue WithCustom(bool isCustom) => this with { IsCustom = isCustom };

    /// <summary>Возвращает значение канала по индексу 0 (R), 1 (G), 2 (B).</summary>
    /// <param name="channel">Индекс канала 0..2; выход за пределы зажимается.</param>
    /// <returns>Значение канала 0..255.</returns>
    public byte GetChannel(int channel) => Math.Clamp(channel, 0, 2) switch
    {
        0 => R,
        1 => G,
        _ => B,
    };

    /// <summary>
    /// Возвращает копию цвета с изменённым каналом (0 — R, 1 — G, 2 — B) и признаком «свой цвет».
    /// </summary>
    /// <param name="channel">Индекс канала 0..2; выход за пределы зажимается.</param>
    /// <param name="value">Новое значение канала.</param>
    /// <param name="isCustom">Признак «свой цвет» (по умолчанию <see langword="true"/>).</param>
    /// <returns>Новый цвет.</returns>
    public PilotColorValue WithChannel(int channel, int value, bool isCustom = true)
    {
        byte clamped = (byte)Math.Clamp(value, 0, 255);
        return Math.Clamp(channel, 0, 2) switch
        {
            0 => new PilotColorValue(clamped, G, B, isCustom),
            1 => new PilotColorValue(R, clamped, B, isCustom),
            _ => new PilotColorValue(R, G, clamped, isCustom),
        };
    }
}
