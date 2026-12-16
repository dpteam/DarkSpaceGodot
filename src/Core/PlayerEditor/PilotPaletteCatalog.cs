using System;
using System.Collections.Generic;

namespace DarkSpace.Core.PlayerEditor;

/// <summary>
/// Один свотч палитры пилота: строковый идентификатор, русское название и HEX-цвет.
/// </summary>
/// <param name="Id">Стабильный идентификатор свотча (латиница, kebab-case).</param>
/// <param name="Title">Название цвета для интерфейса.</param>
/// <param name="Hex">Цвет в формате <c>#RRGGBB</c> (верхний регистр).</param>
public sealed record PilotColorSwatch(string Id, string Title, string Hex);

/// <summary>
/// Палитра и утилиты работы с HEX-цветами профиля пилота.
/// </summary>
/// <remarks>
/// Ядро не зависит от Godot и не хранит <c>Godot.Color</c>: цвета профиля — строки
/// <c>#RRGGBB</c>, которые нормализуются и проверяются здесь. Свотчи — общая бесплатная
/// палитра для всех игроков (никаких платных или сезонных цветов).
/// </remarks>
public static class PilotPaletteCatalog
{
    /// <summary>Цвет по умолчанию для основного цвета колобка (светло-оранжевый пилот).</summary>
    public const string DefaultPrimaryHex = "#FFC773";

    /// <summary>Цвет по умолчанию для акцента (неоновый голубой).</summary>
    public const string DefaultAccentHex = "#26E3FF";

    /// <summary>Цвет по умолчанию для глаз.</summary>
    public const string DefaultEyeHex = "#E8EEF2";

    /// <summary>Цвет по умолчанию для обуви.</summary>
    public const string DefaultBootHex = "#273142";

    /// <summary>Цвет по умолчанию для скафандра/одежды.</summary>
    public const string DefaultSuitHex = "#FF9433";

    /// <summary>Точный цвет фирменного пресета «Цвет DPT 1».</summary>
    public const string DptColor1Hex = "#0088FF";

    /// <summary>Точный цвет фирменного пресета «Цвет DPT 2».</summary>
    public const string DptColor2Hex = "#0080FF";

    private static readonly PilotColorSwatch[] SwatchesInternal =
    {
        new("light-orange", "Персиковый", "#FFC773"),
        new("orange", "Оранжевый", "#FF9433"),
        new("amber", "Янтарный", "#FFC34D"),
        new("yellow", "Жёлтый", "#F0E05A"),
        new("mint", "Мятный", "#9FE8FF"),
        new("lime", "Лаймовый", "#8BD94B"),
        new("green", "Зелёный", "#3FA65C"),
        new("teal", "Бирюзовый", "#2CC9B8"),
        new("cyan", "Голубой", "#26E3FF"),
        new("blue", "Синий", "#3D7BE0"),
        new("navy", "Тёмно-синий", "#1F3A6E"),
        new("violet", "Фиолетовый", "#9B59D0"),
        new("pink", "Розовый", "#F06BA8"),
        new("red", "Красный", "#E04747"),
        new("sand", "Песочный", "#D9A066"),
        new("brown", "Коричневый", "#8A5A36"),
        new("gold", "Золотой", "#D9B44A"),
        new("steel", "Стальной", "#8A98AA"),
        new("white", "Белый", "#E8EEF2"),
        new("dark", "Тёмный", "#273142"),
        new("dpt-1", "Цвет DPT 1", DptColor1Hex),
        new("dpt-2", "Цвет DPT 2", DptColor2Hex),
    };

    /// <summary>Все доступные свотчи палитры в порядке прокрутки.</summary>
    public static IReadOnlyList<PilotColorSwatch> Swatches => SwatchesInternal;

    /// <summary>Ищет свотч по строковому идентификатору (без учёта регистра).</summary>
    /// <param name="id">Идентификатор свотча, например <c>dpt-1</c>.</param>
    /// <returns>Найденный свотч или <see langword="null"/>.</returns>
    public static PilotColorSwatch? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string trimmed = id.Trim();
        foreach (PilotColorSwatch swatch in SwatchesInternal)
        {
            if (string.Equals(swatch.Id, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return swatch;
            }
        }

        return null;
    }

    /// <summary>Ищет свотч по HEX-цвету (без учёта регистра и ведущего <c>#</c>).</summary>
    /// <param name="hex">Цвет в формате <c>#RRGGBB</c> или <c>RRGGBB</c>.</param>
    /// <returns>Найденный свотч или <see langword="null"/>.</returns>
    public static PilotColorSwatch? FindByHex(string? hex)
    {
        if (!TryParseHex(hex, out byte r, out byte g, out byte b))
        {
            return null;
        }

        string normalized = ToHex(r, g, b);
        foreach (PilotColorSwatch swatch in SwatchesInternal)
        {
            if (string.Equals(swatch.Hex, normalized, StringComparison.OrdinalIgnoreCase))
            {
                return swatch;
            }
        }

        return null;
    }

    /// <summary>Возвращает следующий свотч по кругу относительно текущего цвета.</summary>
    /// <param name="currentHex">Текущий цвет (может быть вне палитры).</param>
    /// <param name="direction">Шаг: положительный — вперёд, отрицательный — назад.</param>
    /// <returns>HEX-цвет следующего свотча.</returns>
    public static string CycleHex(string? currentHex, int direction)
    {
        int index = IndexOfHex(currentHex);
        int count = SwatchesInternal.Length;
        if (index < 0)
        {
            int start = direction >= 0 ? 0 : count - 1;
            return SwatchesInternal[start].Hex;
        }

        int next = ((index + direction) % count + count) % count;
        return SwatchesInternal[next].Hex;
    }

    /// <summary>Индекс свотча для цвета; −1, если цвет не входит в палитру.</summary>
    /// <param name="hex">Проверяемый цвет.</param>
    /// <returns>Индекс в <see cref="Swatches"/> или −1.</returns>
    public static int IndexOfHex(string? hex)
    {
        PilotColorSwatch? swatch = FindByHex(hex);
        if (swatch is null)
        {
            return -1;
        }

        for (int i = 0; i < SwatchesInternal.Length; i++)
        {
            if (ReferenceEquals(SwatchesInternal[i], swatch))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Разбирает HEX-цвет <c>#RRGGBB</c> (ведущий <c>#</c> необязателен).
    /// </summary>
    /// <param name="hex">Исходная строка.</param>
    /// <param name="r">Красная компонента 0..255.</param>
    /// <param name="g">Зелёная компонента 0..255.</param>
    /// <param name="b">Синяя компонента 0..255.</param>
    /// <returns><see langword="true"/>, если строка является корректным цветом.</returns>
    public static bool TryParseHex(string? hex, out byte r, out byte g, out byte b)
    {
        r = 0;
        g = 0;
        b = 0;
        if (string.IsNullOrWhiteSpace(hex))
        {
            return false;
        }

        ReadOnlySpan<char> span = hex.AsSpan().Trim();
        if (span.Length > 0 && span[0] == '#')
        {
            span = span[1..];
        }

        if (span.Length != 6)
        {
            return false;
        }

        if (!TryParseByte(span[..2], out r) || !TryParseByte(span[2..4], out g) || !TryParseByte(span[4..6], out b))
        {
            r = 0;
            g = 0;
            b = 0;
            return false;
        }

        return true;
    }

    /// <summary>Форматирует RGB в <c>#RRGGBB</c> (верхний регистр, инвариантно к культуре).</summary>
    /// <param name="r">Красная компонента.</param>
    /// <param name="g">Зелёная компонента.</param>
    /// <param name="b">Синяя компонента.</param>
    /// <returns>Строка цвета вида <c>#FF9433</c>.</returns>
    public static string ToHex(byte r, byte g, byte b)
        => "#" + r.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)
            + g.ToString("X2", System.Globalization.CultureInfo.InvariantCulture)
            + b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Нормализует HEX-цвет к виду <c>#RRGGBB</c>; при мусоре возвращает нормализованный fallback.
    /// </summary>
    /// <param name="raw">Исходная строка цвета (может быть <see langword="null"/>).</param>
    /// <param name="fallbackHex">Запасной корректный цвет.</param>
    /// <returns>Корректный цвет в верхнем регистре.</returns>
    public static string NormalizeHex(string? raw, string fallbackHex)
    {
        if (TryParseHex(raw, out byte r, out byte g, out byte b))
        {
            return ToHex(r, g, b);
        }

        if (TryParseHex(fallbackHex, out byte fr, out byte fg, out byte fb))
        {
            return ToHex(fr, fg, fb);
        }

        return ToHex(0xFF, 0x94, 0x33);
    }

    private static bool TryParseByte(ReadOnlySpan<char> span, out byte value)
    {
        value = 0;
        if (span.Length != 2)
        {
            return false;
        }

        int high = HexNibble(span[0]);
        int low = HexNibble(span[1]);
        if (high < 0 || low < 0)
        {
            return false;
        }

        value = (byte)((high << 4) | low);
        return true;
    }

    private static int HexNibble(char c)
    {
        if (c >= '0' && c <= '9')
        {
            return c - '0';
        }

        if (c >= 'a' && c <= 'f')
        {
            return c - 'a' + 10;
        }

        if (c >= 'A' && c <= 'F')
        {
            return c - 'A' + 10;
        }

        return -1;
    }
}
