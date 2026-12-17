using System;

namespace DarkSpace.Core.Language;

/// <summary>Растровый битмап одного глифа без зависимости от Godot.</summary>
/// <param name="Width">Ширина в пикселях.</param>
/// <param name="Height">Высота в пикселях.</param>
/// <param name="Pixels">Пиксели: альфа 0…255 либо только 0/255.</param>
/// <param name="Format">Формат пикселей.</param>
public sealed record AlienGlyphBitmap(
    int Width,
    int Height,
    byte[] Pixels,
    AlienBitmapFormat Format)
{
    /// <summary>Число пикселей с ненулевой альфой.</summary>
    public int InkPixelCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Pixels.Length; i++)
            {
                if (Pixels[i] != 0)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Доля закрашенных пикселей 0…1.</summary>
    public float InkCoverage
    {
        get
        {
            int total = Width * Height;
            return total <= 0 ? 0f : InkPixelCount / (float)total;
        }
    }

    /// <summary>Пуст ли битмап (нет ни одного закрашенного пикселя).</summary>
    public bool IsEmpty => InkPixelCount == 0;

    /// <summary>Возвращает альфу пикселя; вне границ — 0.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    public byte GetPixel(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            return 0;
        }

        return Pixels[(y * Width) + x];
    }
}

/// <summary>
/// Растеризатор векторных путей глифа в 1-бит или альфа-битмап фиксированного размера.
/// </summary>
/// <remarks>
/// Координаты глифа нормированы (0…1, Y вниз) и масштабируются в квадрат
/// <c>size × size</c>. Штрихи рисуются круглой кистью с линейным сглаживанием;
/// бинарный формат получается порогом 0.5. Алгоритм детерминирован и не использует
/// тригонометрию, что важно для воспроизводимости на разных платформах.
/// </remarks>
public static class AlienGlyphRasterizer
{
    private const int CurveSteps = 14;
    private const float MinimumRadiusPx = 0.7f;
    private const float SoftEdge = 0.55f;

    /// <summary>Растеризует глиф.</summary>
    /// <param name="glyph">Глиф с нормированным путём.</param>
    /// <param name="size">Размер ячейки (8, 12 или 16 пикселей; клампится).</param>
    /// <param name="format">Формат пикселей.</param>
    /// <exception cref="AlienLanguageException">Если глиф некорректен.</exception>
    public static AlienGlyphBitmap Rasterize(AlienGlyph glyph, int size, AlienBitmapFormat format)
    {
        ArgumentNullException.ThrowIfNull(glyph);
        int cell = AlienAtlasOptions.NormalizeCellSize(size);
        if (!glyph.IsFinite || glyph.IsEmpty)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidGlyph,
                $"Глиф «{glyph.Key}» пуст или содержит нечисловые координаты.");
        }

        var pixels = new byte[cell * cell];
        float brush = MathF.Max(MinimumRadiusPx, glyph.StrokeWidth * cell * 0.55f);
        float startX = 0f;
        float startY = 0f;
        float currentX = 0f;
        float currentY = 0f;
        foreach (AlienPathCommand command in glyph.Path)
        {
            switch (command.Kind)
            {
                case AlienPathCommandKind.MoveTo:
                    currentX = command.X1;
                    currentY = command.Y1;
                    startX = currentX;
                    startY = currentY;
                    break;
                case AlienPathCommandKind.LineTo:
                    StampLine(pixels, cell, currentX, currentY, command.X1, command.Y1, brush, format);
                    currentX = command.X1;
                    currentY = command.Y1;
                    break;
                case AlienPathCommandKind.QuadTo:
                    StampQuad(
                        pixels,
                        cell,
                        currentX,
                        currentY,
                        command.X1,
                        command.Y1,
                        command.X2,
                        command.Y2,
                        brush,
                        format);
                    currentX = command.X2;
                    currentY = command.Y2;
                    break;
                case AlienPathCommandKind.CubicTo:
                    StampCubic(
                        pixels,
                        cell,
                        currentX,
                        currentY,
                        command.X1,
                        command.Y1,
                        command.X2,
                        command.Y2,
                        command.X3,
                        command.Y3,
                        brush,
                        format);
                    currentX = command.X3;
                    currentY = command.Y3;
                    break;
                case AlienPathCommandKind.Dot:
                    StampDot(
                        pixels,
                        cell,
                        command.X1,
                        command.Y1,
                        MathF.Max(brush, command.Radius * cell),
                        format);
                    currentX = command.X1;
                    currentY = command.Y1;
                    break;
                case AlienPathCommandKind.Close:
                    StampLine(pixels, cell, currentX, currentY, startX, startY, brush, format);
                    currentX = startX;
                    currentY = startY;
                    break;
                default:
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.InvalidPath,
                        $"Неизвестная команда пути: {command.Kind}.");
            }
        }

        if (format == AlienBitmapFormat.Binary)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = pixels[i] >= 128 ? (byte)255 : (byte)0;
            }
        }

        return new AlienGlyphBitmap(cell, cell, pixels, format);
    }

    private static void StampLine(
        byte[] pixels,
        int size,
        float x1,
        float y1,
        float x2,
        float y2,
        float radius,
        AlienBitmapFormat format)
    {
        float dx = (x2 - x1) * size;
        float dy = (y2 - y1) * size;
        float length = MathF.Sqrt((dx * dx) + (dy * dy));
        int steps = Math.Max(2, (int)MathF.Ceiling(length * 2f));
        for (int step = 0; step <= steps; step++)
        {
            float t = step / (float)steps;
            StampPoint(
                pixels,
                size,
                (x1 + ((x2 - x1) * t)) * size,
                (y1 + ((y2 - y1) * t)) * size,
                radius,
                format);
        }
    }

    private static void StampQuad(
        byte[] pixels,
        int size,
        float x0,
        float y0,
        float cx,
        float cy,
        float x1,
        float y1,
        float radius,
        AlienBitmapFormat format)
    {
        for (int step = 0; step <= CurveSteps; step++)
        {
            float t = step / (float)CurveSteps;
            float inv = 1f - t;
            float x = (inv * inv * x0) + (2f * inv * t * cx) + (t * t * x1);
            float y = (inv * inv * y0) + (2f * inv * t * cy) + (t * t * y1);
            StampPoint(pixels, size, x * size, y * size, radius, format);
        }
    }

    private static void StampCubic(
        byte[] pixels,
        int size,
        float x0,
        float y0,
        float c1x,
        float c1y,
        float c2x,
        float c2y,
        float x1,
        float y1,
        float radius,
        AlienBitmapFormat format)
    {
        for (int step = 0; step <= CurveSteps; step++)
        {
            float t = step / (float)CurveSteps;
            float inv = 1f - t;
            float inv2 = inv * inv;
            float t2 = t * t;
            float x = (inv2 * inv * x0) + (3f * inv2 * t * c1x) + (3f * inv * t2 * c2x) + (t2 * t * x1);
            float y = (inv2 * inv * y0) + (3f * inv2 * t * c1y) + (3f * inv * t2 * c2y) + (t2 * t * y1);
            StampPoint(pixels, size, x * size, y * size, radius, format);
        }
    }

    private static void StampDot(
        byte[] pixels,
        int size,
        float x,
        float y,
        float radius,
        AlienBitmapFormat format)
        => StampPoint(pixels, size, x * size, y * size, radius, format);

    private static void StampPoint(
        byte[] pixels,
        int size,
        float x,
        float y,
        float radius,
        AlienBitmapFormat format)
    {
        int minX = Math.Max(0, (int)MathF.Floor(x - radius - 1f));
        int maxX = Math.Min(size - 1, (int)MathF.Ceiling(x + radius + 1f));
        int minY = Math.Max(0, (int)MathF.Floor(y - radius - 1f));
        int maxY = Math.Min(size - 1, (int)MathF.Ceiling(y + radius + 1f));
        float inner = radius * (1f - SoftEdge);
        float edge = MathF.Max(0.35f, radius * SoftEdge);
        for (int py = minY; py <= maxY; py++)
        {
            for (int px = minX; px <= maxX; px++)
            {
                float dx = (px + 0.5f) - x;
                float dy = (py + 0.5f) - y;
                float distance = MathF.Sqrt((dx * dx) + (dy * dy));
                if (distance > radius + 0.5f)
                {
                    continue;
                }

                float coverage = distance <= inner ? 1f : 1f - ((distance - inner) / edge);
                if (coverage <= 0f)
                {
                    continue;
                }

                if (format == AlienBitmapFormat.Binary)
                {
                    if (coverage >= 0.5f)
                    {
                        pixels[(py * size) + px] = 255;
                    }
                }
                else
                {
                    byte value = (byte)Math.Clamp((int)(coverage * 255f), 0, 255);
                    int index = (py * size) + px;
                    if (value > pixels[index])
                    {
                        pixels[index] = value;
                    }
                }
            }
        }
    }
}