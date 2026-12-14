using DarkSpace.Core.Computers;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Процедурный растровый шрифт 5x7, палитра из 16 цветов и рендер текстового экрана 32x12
/// бортового компьютера «Архитектор-16» в изображение 256x144 (RGB8).
/// </summary>
/// <remarks>
/// <para>
/// Шрифт полностью процедурный: 95 печатных символов ASCII (32..126) хранятся в компактной
/// таблице <c>ulong</c> (по 35 бит на глиф). Неизвестные символы (в том числе не-ASCII)
/// выводятся как пробел.
/// </para>
/// <para>
/// Экран — 32 колонки x 12 строк, ячейка 8x12 пикселей, глиф 5x7 рисуется со смещением (2, 2)
/// внутри ячейки. Младшая тетрада байта атрибута задаёт цвет символа, старшая — цвет фона
/// (индексы палитры 0..15). Рендер детерминирован и не использует внешние ассеты.
/// </para>
/// </remarks>
public static class Archi16Font
{
    /// <summary>Число колонок текстового экрана.</summary>
    public const int Columns = 32;

    /// <summary>Число строк текстового экрана.</summary>
    public const int Rows = 12;

    /// <summary>Ширина ячейки знака в пикселях.</summary>
    public const int CellWidth = 8;

    /// <summary>Высота ячейки знака в пикселях.</summary>
    public const int CellHeight = 12;

    /// <summary>Ширина экрана в пикселях (256; панель масштабирует её x2).</summary>
    public const int ScreenPixelWidth = Columns * CellWidth;

    /// <summary>Высота экрана в пикселях (144; панель масштабирует её x2).</summary>
    public const int ScreenPixelHeight = Rows * CellHeight;

    /// <summary>Ширина глифа в пикселях.</summary>
    public const int GlyphWidth = 5;

    /// <summary>Высота глифа в пикселях.</summary>
    public const int GlyphHeight = 7;

    /// <summary>Горизонтальный отступ глифа внутри ячейки в пикселях.</summary>
    public const int GlyphOffsetX = 2;

    /// <summary>Вертикальный отступ глифа внутри ячейки в пикселях.</summary>
    public const int GlyphOffsetY = 2;

    /// <summary>Количество цветов палитры (ANSI-подобные индексы 0..15).</summary>
    public const int PaletteSize = 16;

    /// <summary>Атрибут ячейки по умолчанию: ярко-зелёный текст (10) на чёрном фоне (0).</summary>
    public const int DefaultAttribute = 0x0A;

    private const int FirstPrintableAscii = 32;
    private const int LastPrintableAscii = 126;
    private const int PaletteMask = PaletteSize - 1;
    private const int BackgroundShift = 4;
    private const int BytesPerPixel = 3;
    private const int GlyphRowMask = (1 << GlyphWidth) - 1;

    // ANSI-подобная палитра: индекс -> (R, G, B).
    private static readonly (byte R, byte G, byte B)[] Palette =
    {
        (0, 0, 0),       // 0  чёрный
        (0, 0, 170),     // 1  синий
        (0, 170, 0),     // 2  зелёный
        (0, 170, 170),   // 3  циан
        (170, 0, 0),     // 4  красный
        (170, 0, 170),   // 5  пурпурный
        (170, 85, 0),    // 6  коричневый
        (170, 170, 170), // 7  светло-серый
        (85, 85, 85),    // 8  тёмно-серый
        (85, 85, 255),   // 9  ярко-синий
        (85, 255, 85),   // 10 ярко-зелёный
        (85, 255, 255),  // 11 ярко-циан
        (255, 85, 85),   // 12 ярко-красный
        (255, 85, 255),  // 13 ярко-пурпурный
        (255, 255, 85),  // 14 жёлтый
        (255, 255, 255), // 15 белый
    };

    // Глифы для ASCII 32..126 (95 штук). Бит (row * 5 + col) задаёт пиксель (col, row) глифа 5x7,
    // младший бит — левый верхний пиксель. Нулевой элемент — пробел.
    private static readonly ulong[] Glyphs =
    {
        0x00000000000000UL, 0x00000100421084UL, 0x0000000000014AUL, 0x00000295F57D4AUL, //  32.. 35
        0x0000011F4717C4UL, 0x00000632222263UL, 0x00000593532526UL, 0x00000000001084UL, //  36.. 39
        0x00000208210888UL, 0x00000088842082UL, 0x00000009575480UL, 0x000000084F9080UL, //  40.. 43
        0x00000088000000UL, 0x000000000F8000UL, 0x00000100000000UL, 0x00000044222110UL, //  44.. 47
        0x000003A33AE62EUL, 0x000003884210C4UL, 0x000007C444422EUL, 0x000007A107421EUL, //  48.. 51
        0x00000211F4A988UL, 0x000003A3083C3FUL, 0x000003A317842EUL, 0x0000008422221FUL, //  52.. 55
        0x000003A317462EUL, 0x000003A10F462EUL, 0x00000100001000UL, 0x00000088001000UL, //  56.. 59
        0x00000208208888UL, 0x00000001F07C00UL, 0x00000088882082UL, 0x0000010044422EUL, //  60.. 63
        0x00000383DAF62EUL, 0x000004631FC62EUL, 0x000003E317C62FUL, 0x000003A210862EUL, //  64.. 67
        0x000001D318C527UL, 0x000007C217843FUL, 0x0000004217843FUL, 0x000003A31E862EUL, //  68.. 71
        0x000004631FC631UL, 0x0000038842108EUL, 0x0000019284211CUL, 0x00000452519531UL, //  72.. 75
        0x000007C2108421UL, 0x000004631AD771UL, 0x000004631CD671UL, 0x000003A318C62EUL, //  76.. 79
        0x0000004217C62FUL, 0x0000059358C62EUL, 0x0000045257C62FUL, 0x000003E107043EUL, //  80.. 83
        0x0000010842109FUL, 0x000003A318C631UL, 0x0000011518C631UL, 0x000004775AC631UL, //  84.. 87
        0x00000462A22A31UL, 0x00000108422A31UL, 0x000007C222221FUL, 0x0000038421084EUL, //  88.. 91
        0x00000410820841UL, 0x0000039084210EUL, 0x00000000004544UL, 0x000007C0000000UL, //  92.. 95
        0x00000000002082UL, 0x000007A3E83800UL, 0x000003E318BC21UL, 0x0000038218B800UL, //  96.. 99
        0x000007A318FA10UL, 0x00000383F8B800UL, 0x0000008427884CUL, 0x000003A1E8C7C0UL, // 100..103
        0x0000046318BC21UL, 0x00000108421004UL, 0x00000188421004UL, 0x0000024A32A421UL, // 104..107
        0x00000388421086UL, 0x0000056B5AFC00UL, 0x0000046318BC00UL, 0x000003A318B800UL, // 108..111
        0x00000042F8C5E0UL, 0x00000421E8C7C0UL, 0x0000004211B400UL, 0x000003E0E0F800UL, // 112..115
        0x00000304278840UL, 0x000007A318C400UL, 0x0000011518C400UL, 0x000002AB58C400UL, // 116..119
        0x00000454454400UL, 0x000003A1E8C620UL, 0x000007C4447C00UL, 0x00000608411098UL, // 120..123
        0x00000108421084UL, 0x000000C8441083UL, 0x000000008A8800UL,                   // 124..126
    };

    /// <summary>Возвращает цвет палитры по индексу.</summary>
    /// <param name="paletteIndex">Индекс цвета; используются младшие 4 бита (значение по модулю 16).</param>
    /// <returns>Цвет Godot с компонентами в диапазоне 0..1.</returns>
    public static Color GetColor(int paletteIndex)
    {
        (byte r, byte g, byte b) = Palette[paletteIndex & PaletteMask];
        return new Color(r / 255f, g / 255f, b / 255f);
    }

    /// <summary>Рендерит текстовый экран снимка в новое изображение 256x144 формата RGB8.</summary>
    /// <param name="snapshot">Снимок бортового компьютера с текстом и атрибутами экрана.</param>
    /// <returns>Новое изображение <see cref="Image"/>; вызывающий код владеет им.</returns>
    /// <remarks>
    /// Сначала каждая ячейка заливается цветом фона из старшей тетрады атрибута, затем поверх
    /// рисуются пиксели глифа цветом из младшей тетрады. Отсутствующие или короткие массивы
    /// <see cref="Archi16Snapshot.ScreenLines"/> и <see cref="Archi16Snapshot.ScreenAttributes"/>
    /// безопасно дополняются пробелами и атрибутом <see cref="DefaultAttribute"/>.
    /// </remarks>
    public static Image RenderScreen(Archi16Snapshot snapshot)
    {
        byte[] pixels = new byte[ScreenPixelWidth * ScreenPixelHeight * BytesPerPixel];
        string[]? lines = snapshot?.ScreenLines;
        byte[]? attributes = snapshot?.ScreenAttributes;

        for (int row = 0; row < Rows; row++)
        {
            string line = string.Empty;
            if (lines is not null && row < lines.Length && lines[row] is not null)
            {
                line = lines[row];
            }

            int cellY = row * CellHeight;
            int attributeRowOffset = row * Columns;
            for (int column = 0; column < Columns; column++)
            {
                int attribute = DefaultAttribute;
                int attributeIndex = attributeRowOffset + column;
                if (attributes is not null && attributeIndex < attributes.Length)
                {
                    attribute = attributes[attributeIndex];
                }

                int foregroundIndex = attribute & PaletteMask;
                int backgroundIndex = (attribute >> BackgroundShift) & PaletteMask;
                (byte fgR, byte fgG, byte fgB) = Palette[foregroundIndex];
                (byte bgR, byte bgG, byte bgB) = Palette[backgroundIndex];

                int cellX = column * CellWidth;
                FillCellBackground(pixels, cellX, cellY, bgR, bgG, bgB);

                char symbol = column < line.Length ? line[column] : ' ';
                ulong glyph = GetGlyphBits(symbol);
                for (int glyphRow = 0; glyphRow < GlyphHeight; glyphRow++)
                {
                    int rowBits = (int)((glyph >> (glyphRow * GlyphWidth)) & GlyphRowMask);
                    if (rowBits == 0)
                    {
                        continue;
                    }

                    int pixelY = cellY + GlyphOffsetY + glyphRow;
                    for (int glyphColumn = 0; glyphColumn < GlyphWidth; glyphColumn++)
                    {
                        if ((rowBits & (1 << glyphColumn)) != 0)
                        {
                            int pixelX = cellX + GlyphOffsetX + glyphColumn;
                            WritePixel(pixels, pixelX, pixelY, fgR, fgG, fgB);
                        }
                    }
                }
            }
        }

        Image image = Image.CreateEmpty(ScreenPixelWidth, ScreenPixelHeight, false, Image.Format.Rgb8);
        image.SetData(ScreenPixelWidth, ScreenPixelHeight, false, Image.Format.Rgb8, pixels);
        return image;
    }

    private static ulong GetGlyphBits(char symbol)
    {
        int index = symbol - FirstPrintableAscii;
        if (index < 0 || index >= (LastPrintableAscii - FirstPrintableAscii + 1))
        {
            return 0UL;
        }

        return Glyphs[index];
    }

    private static void FillCellBackground(byte[] pixels, int cellX, int cellY, byte r, byte g, byte b)
    {
        for (int y = 0; y < CellHeight; y++)
        {
            int offset = (((cellY + y) * ScreenPixelWidth) + cellX) * BytesPerPixel;
            for (int x = 0; x < CellWidth; x++)
            {
                pixels[offset] = r;
                pixels[offset + 1] = g;
                pixels[offset + 2] = b;
                offset += BytesPerPixel;
            }
        }
    }

    private static void WritePixel(byte[] pixels, int pixelX, int pixelY, byte r, byte g, byte b)
    {
        int offset = ((pixelY * ScreenPixelWidth) + pixelX) * BytesPerPixel;
        pixels[offset] = r;
        pixels[offset + 1] = g;
        pixels[offset + 2] = b;
    }
}
