using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Language;

/// <summary>Точка векторного штриха в пикселях (Y направлен вниз).</summary>
/// <param name="X">Координата X.</param>
/// <param name="Y">Координата Y.</param>
public readonly record struct AlienViewPoint(float X, float Y);

/// <summary>Готовый к отрисовке штрих глифа в пикселях (ломаная или точка).</summary>
/// <param name="Points">Точки ломаной; для точки — один центр.</param>
/// <param name="WidthPx">Толщина линии в пикселях.</param>
/// <param name="IsDot">Является ли штрих закрашенной точкой.</param>
/// <param name="RadiusPx">Радиус точки в пикселях (0 для ломаной).</param>
public sealed record AlienViewStroke(
    IReadOnlyList<AlienViewPoint> Points,
    float WidthPx,
    bool IsDot,
    float RadiusPx)
{
    /// <summary>Все координаты и размеры конечны.</summary>
    public bool IsFinite
    {
        get
        {
            if (!float.IsFinite(WidthPx) || !float.IsFinite(RadiusPx))
            {
                return false;
            }

            foreach (AlienViewPoint point in Points)
            {
                if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Возвращает стабильную подпись штриха (invariant culture).</summary>
    public string Signature()
    {
        var builder = new StringBuilder(64 + (Points.Count * 24));
        builder.Append(IsDot ? 'd' : 'p');
        builder.Append('|');
        builder.Append(WidthPx.ToString("0.####", CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(RadiusPx.ToString("0.####", CultureInfo.InvariantCulture));
        foreach (AlienViewPoint point in Points)
        {
            builder.Append(';');
            builder.Append(point.X.ToString("0.####", CultureInfo.InvariantCulture));
            builder.Append(',');
            builder.Append(point.Y.ToString("0.####", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }
}

/// <summary>Размещение одного глифа внутри слова: рамка, метрики и штрихи в пикселях.</summary>
/// <param name="Index">Порядковый номер глифа в слове (логический порядок).</param>
/// <param name="GlyphKey">Ключ глифа письменности.</param>
/// <param name="Kind">Категория глифа.</param>
/// <param name="X">Левый край em-квадрата глифа в пикселях.</param>
/// <param name="Y">Верхний край em-квадрата глифа в пикселях.</param>
/// <param name="SizePx">Размер em-квадрата в пикселях.</param>
/// <param name="AdvancePx">Продвижение глифа в пикселях (без межбуквенного интервала).</param>
/// <param name="StrokeWidthPx">Толщина штриха в пикселях.</param>
/// <param name="BoundsMinX">Левая граница чернил глифа.</param>
/// <param name="BoundsMinY">Верхняя граница чернил глифа.</param>
/// <param name="BoundsMaxX">Правая граница чернил глифа.</param>
/// <param name="BoundsMaxY">Нижняя граница чернил глифа.</param>
/// <param name="Strokes">Штрихи глифа в абсолютных пикселях.</param>
public sealed record AlienGlyphPlacement(
    int Index,
    string GlyphKey,
    AlienGlyphKind Kind,
    float X,
    float Y,
    float SizePx,
    float AdvancePx,
    float StrokeWidthPx,
    float BoundsMinX,
    float BoundsMinY,
    float BoundsMaxX,
    float BoundsMaxY,
    IReadOnlyList<AlienViewStroke> Strokes)
{
    /// <summary>Возвращает стабильную подпись размещения глифа.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(128);
        builder.Append(Index);
        builder.Append('|');
        builder.Append(GlyphKey);
        builder.Append('|');
        builder.Append(X.ToString("0.####", CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(Y.ToString("0.####", CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(SizePx.ToString("0.####", CultureInfo.InvariantCulture));
        foreach (AlienViewStroke stroke in Strokes)
        {
            builder.Append(';');
            builder.Append(stroke.Signature());
        }

        return builder.ToString();
    }
}

/// <summary>Раскладка одного слова: размещения глифов, штрихи и границы в пикселях.</summary>
/// <param name="Word">Исходное слово.</param>
/// <param name="Direction">Направление письма.</param>
/// <param name="VariantIndex">Индекс варианта начертания.</param>
/// <param name="OriginX">Левый край рамки слова.</param>
/// <param name="OriginY">Верхний край рамки слова.</param>
/// <param name="SizePx">Размер em в пикселях.</param>
/// <param name="WidthPx">Ширина рамки слова в пикселях.</param>
/// <param name="HeightPx">Высота рамки слова в пикселях.</param>
/// <param name="BoundsMinX">Левая граница чернил слова.</param>
/// <param name="BoundsMinY">Верхняя граница чернил слова.</param>
/// <param name="BoundsMaxX">Правая граница чернил слова.</param>
/// <param name="BoundsMaxY">Нижняя граница чернил слова.</param>
/// <param name="Glyphs">Глифы в логическом порядке.</param>
public sealed record AlienWordLayout(
    string Word,
    AlienScriptDirection Direction,
    int VariantIndex,
    float OriginX,
    float OriginY,
    float SizePx,
    float WidthPx,
    float HeightPx,
    float BoundsMinX,
    float BoundsMinY,
    float BoundsMaxX,
    float BoundsMaxY,
    IReadOnlyList<AlienGlyphPlacement> Glyphs)
{
    /// <summary>Возвращает стабильную подпись раскладки слова.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(256);
        builder.Append(Word);
        builder.Append('|');
        builder.Append((int)Direction);
        builder.Append('|');
        builder.Append(VariantIndex);
        builder.Append('|');
        builder.Append(OriginX.ToString("0.####", CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(OriginY.ToString("0.####", CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(SizePx.ToString("0.####", CultureInfo.InvariantCulture));
        foreach (AlienGlyphPlacement glyph in Glyphs)
        {
            builder.Append(';');
            builder.Append(glyph.Signature());
        }

        return builder.ToString();
    }
}

/// <summary>Строка/столбец многословной раскладки текста.</summary>
/// <param name="LineIndex">Логический номер строки (сверху вниз).</param>
/// <param name="VisualLineIndex">Визуальный номер строки/столбца с учётом направления.</param>
/// <param name="X">Левый край строки/столбца.</param>
/// <param name="Y">Верхний край строки/столбца.</param>
/// <param name="WidthPx">Ширина строки/столбца.</param>
/// <param name="HeightPx">Высота строки/столбца.</param>
/// <param name="BoundsMinX">Левая граница чернил строки.</param>
/// <param name="BoundsMinY">Верхняя граница чернил строки.</param>
/// <param name="BoundsMaxX">Правая граница чернил строки.</param>
/// <param name="BoundsMaxY">Нижняя граница чернил строки.</param>
/// <param name="Words">Слова строки в визуальном порядке отрисовки.</param>
public sealed record AlienTextLineLayout(
    int LineIndex,
    int VisualLineIndex,
    float X,
    float Y,
    float WidthPx,
    float HeightPx,
    float BoundsMinX,
    float BoundsMinY,
    float BoundsMaxX,
    float BoundsMaxY,
    IReadOnlyList<AlienWordLayout> Words);

/// <summary>Раскладка многословного текста: строки/столбцы, слова, глифы и штрихи в пикселях.</summary>
/// <param name="Text">Исходный текст.</param>
/// <param name="Direction">Направление письма.</param>
/// <param name="VariantIndex">Индекс варианта начертания.</param>
/// <param name="OriginX">Левый край рамки текста.</param>
/// <param name="OriginY">Верхний край рамки текста.</param>
/// <param name="SizePx">Размер em в пикселях.</param>
/// <param name="WidthPx">Ширина рамки текста.</param>
/// <param name="HeightPx">Высота рамки текста.</param>
/// <param name="BoundsMinX">Левая граница чернил текста.</param>
/// <param name="BoundsMinY">Верхняя граница чернил текста.</param>
/// <param name="BoundsMaxX">Правая граница чернил текста.</param>
/// <param name="BoundsMaxY">Нижняя граница чернил текста.</param>
/// <param name="Lines">Строки/столбцы в логическом порядке.</param>
public sealed record AlienTextLayout(
    string Text,
    AlienScriptDirection Direction,
    int VariantIndex,
    float OriginX,
    float OriginY,
    float SizePx,
    float WidthPx,
    float HeightPx,
    float BoundsMinX,
    float BoundsMinY,
    float BoundsMaxX,
    float BoundsMaxY,
    IReadOnlyList<AlienTextLineLayout> Lines)
{
    /// <summary>Все слова текста в порядке строк.</summary>
    public IReadOnlyList<AlienWordLayout> Words
    {
        get
        {
            var words = new List<AlienWordLayout>();
            foreach (AlienTextLineLayout line in Lines)
            {
                words.AddRange(line.Words);
            }

            return words.AsReadOnly();
        }
    }

    /// <summary>Возвращает стабильную подпись раскладки текста.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(512);
        builder.Append(Text);
        builder.Append('|');
        builder.Append((int)Direction);
        builder.Append('|');
        builder.Append(VariantIndex);
        builder.Append('|');
        builder.Append(OriginX.ToString("0.####", CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(OriginY.ToString("0.####", CultureInfo.InvariantCulture));
        builder.Append(',');
        builder.Append(SizePx.ToString("0.####", CultureInfo.InvariantCulture));
        foreach (AlienWordLayout word in Words)
        {
            builder.Append(';');
            builder.Append(word.Signature());
        }

        return builder.ToString();
    }
}

/// <summary>
/// Детерминированная раскладка глифов инопланетного письма в пиксельные штрихи.
/// </summary>
/// <remarks>
/// <para>
/// UI получает готовые ломаные и точки в пикселях и рисует их без текстур и атласа:
/// <see cref="AlienWordLayout"/> и <see cref="AlienTextLayout"/> не зависят от Godot.
/// Кривые Безье сэмплируются тем же числом шагов (14), что и в растеризаторе, поэтому
/// векторная и растровая формы совпадают по геометрии.
/// </para>
/// <para>
/// Направление письма учитывается как в <see cref="AlienScript.Transcribe"/>: LTR — слева
/// направо, RTL — первая логическая буква справа, вертикальное письмо — глифы столбцом
/// сверху вниз, столбцы идут справа налево. Все расчёты детерминированы и не зависят от
/// культуры/платформы.
/// </para>
/// </remarks>
public static class AlienScriptLayout
{
    /// <summary>Число шагов сэмплирования кривых Безье (совпадает с растеризатором).</summary>
    public const int CurveSteps = 14;

    private const float MinimumStrokeWidthPx = 0.5f;
    private const float MinimumDotRadiusPx = 0.5f;

    /// <summary>Строит раскладку одного слова в пиксельные штрихи.</summary>
    /// <param name="script">Письменность.</param>
    /// <param name="word">Романизированное слово без пробелов.</param>
    /// <param name="variantIndex">Индекс варианта начертания.</param>
    /// <param name="originX">Левый край рамки слова в пикселях.</param>
    /// <param name="originY">Верхний край рамки слова в пикселях.</param>
    /// <param name="sizePx">Размер em в пикселях (&gt; 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="script"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если слово/вариант/размер некорректны.</exception>
    public static AlienWordLayout LayoutWord(
        AlienScript script,
        string word,
        int variantIndex = 0,
        float originX = 0f,
        float originY = 0f,
        float sizePx = 24f)
    {
        ArgumentNullException.ThrowIfNull(script);
        ValidateSizeAndOrigin(sizePx, originX, originY);
        IReadOnlyList<AlienGlyph> glyphs = script.GlyphsFor(word, variantIndex);
        AlienScriptVariant variant = script.Variant(variantIndex);
        float spacing = (script.LetterSpacing + variant.LetterSpacing) * sizePx;
        bool vertical = script.Direction == AlienScriptDirection.VerticalTopDown;
        bool rightToLeft = script.Direction == AlienScriptDirection.RightToLeft;

        float sumAdvance = 0f;
        float maxAdvance = 0f;
        foreach (AlienGlyph glyph in glyphs)
        {
            float advance = glyph.Advance * sizePx;
            sumAdvance += advance;
            if (advance > maxAdvance)
            {
                maxAdvance = advance;
            }
        }

        float total = sumAdvance + (spacing * Math.Max(0, glyphs.Count - 1));
        float boxWidth = vertical ? maxAdvance : total;
        float boxHeight = vertical ? total : sizePx;

        var placements = new List<AlienGlyphPlacement>(glyphs.Count);
        if (vertical)
        {
            float cursorY = originY;
            for (int index = 0; index < glyphs.Count; index++)
            {
                AlienGlyph glyph = glyphs[index];
                placements.Add(BuildPlacement(glyph, index, originX, cursorY, sizePx));
                cursorY += (glyph.Advance * sizePx) + spacing;
            }
        }
        else if (rightToLeft)
        {
            float cursorX = originX + total;
            for (int index = 0; index < glyphs.Count; index++)
            {
                AlienGlyph glyph = glyphs[index];
                float advance = glyph.Advance * sizePx;
                cursorX -= advance;
                placements.Add(BuildPlacement(glyph, index, cursorX, originY, sizePx));
                cursorX -= spacing;
            }
        }
        else
        {
            float cursorX = originX;
            for (int index = 0; index < glyphs.Count; index++)
            {
                AlienGlyph glyph = glyphs[index];
                placements.Add(BuildPlacement(glyph, index, cursorX, originY, sizePx));
                cursorX += (glyph.Advance * sizePx) + spacing;
            }
        }

        float minX = placements[0].BoundsMinX;
        float minY = placements[0].BoundsMinY;
        float maxX = placements[0].BoundsMaxX;
        float maxY = placements[0].BoundsMaxY;
        foreach (AlienGlyphPlacement placement in placements)
        {
            if (placement.BoundsMinX < minX)
            {
                minX = placement.BoundsMinX;
            }

            if (placement.BoundsMinY < minY)
            {
                minY = placement.BoundsMinY;
            }

            if (placement.BoundsMaxX > maxX)
            {
                maxX = placement.BoundsMaxX;
            }

            if (placement.BoundsMaxY > maxY)
            {
                maxY = placement.BoundsMaxY;
            }
        }

        return new AlienWordLayout(
            word,
            script.Direction,
            variantIndex,
            originX,
            originY,
            sizePx,
            boxWidth,
            boxHeight,
            minX,
            minY,
            maxX,
            maxY,
            placements.AsReadOnly());
    }

    /// <summary>Строит раскладку многословного/многострочного текста в пиксельные штрихи.</summary>
    /// <param name="script">Письменность.</param>
    /// <param name="text">Романизированный текст (пробелы — слова, переводы строк — строки).</param>
    /// <param name="variantIndex">Индекс варианта начертания.</param>
    /// <param name="originX">Левый край рамки текста в пикселях.</param>
    /// <param name="originY">Верхний край рамки текста в пикселях.</param>
    /// <param name="sizePx">Размер em в пикселях (&gt; 0).</param>
    /// <param name="wordGapEm">Пробел между словами в долях em (&gt;= 0).</param>
    /// <param name="lineGapEm">Дополнительный интервал между строками/столбцами в долях em (&gt;= 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="script"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если текст/вариант/размер/интервалы некорректны.</exception>
    public static AlienTextLayout LayoutText(
        AlienScript script,
        string text,
        int variantIndex = 0,
        float originX = 0f,
        float originY = 0f,
        float sizePx = 24f,
        float wordGapEm = 0.4f,
        float lineGapEm = 0.25f)
    {
        ArgumentNullException.ThrowIfNull(script);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.EmptyText);
        }

        ValidateSizeAndOrigin(sizePx, originX, originY);
        if (!float.IsFinite(wordGapEm) || wordGapEm < 0f || !float.IsFinite(lineGapEm) || lineGapEm < 0f)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Интервалы между словами и строками должны быть конечными и неотрицательными.");
        }

        string[] rawLines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
        var lineWords = new List<string[]>(rawLines.Length);
        foreach (string rawLine in rawLines)
        {
            string[] words = rawLine.Split(
                new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 0)
            {
                lineWords.Add(words);
            }
        }

        if (lineWords.Count == 0)
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.EmptyText);
        }

        float wordGapPx = wordGapEm * sizePx;
        float lineGapPx = lineGapEm * sizePx;
        bool vertical = script.Direction == AlienScriptDirection.VerticalTopDown;
        bool rightToLeft = script.Direction == AlienScriptDirection.RightToLeft;
        var lines = new List<AlienTextLineLayout>(lineWords.Count);
        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;

        if (vertical)
        {
            var columnWidths = new float[lineWords.Count];
            var columnHeights = new float[lineWords.Count];
            float totalWidth = 0f;
            float maxHeight = 0f;
            for (int lineIndex = 0; lineIndex < lineWords.Count; lineIndex++)
            {
                string[] words = lineWords[lineIndex];
                float width = 0f;
                float height = 0f;
                for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
                {
                    AlienWordLayout measured = LayoutWord(script, words[wordIndex], variantIndex, 0f, 0f, sizePx);
                    if (measured.WidthPx > width)
                    {
                        width = measured.WidthPx;
                    }

                    height += measured.HeightPx;
                    if (wordIndex > 0)
                    {
                        height += wordGapPx;
                    }
                }

                columnWidths[lineIndex] = width;
                columnHeights[lineIndex] = height;
                totalWidth += width;
                if (lineIndex > 0)
                {
                    totalWidth += lineGapPx;
                }

                if (height > maxHeight)
                {
                    maxHeight = height;
                }
            }

            float cursorRight = originX + totalWidth;
            for (int lineIndex = 0; lineIndex < lineWords.Count; lineIndex++)
            {
                string[] words = lineWords[lineIndex];
                float columnX = cursorRight - columnWidths[lineIndex];
                float cursorY = originY;
                var placed = new List<AlienWordLayout>(words.Length);
                foreach (string word in words)
                {
                    AlienWordLayout layout = LayoutWord(script, word, variantIndex, columnX, cursorY, sizePx);
                    placed.Add(layout);
                    cursorY += layout.HeightPx + wordGapPx;
                }

                Rect bounds = UnionBounds(placed, columnX, originY, columnWidths[lineIndex], columnHeights[lineIndex]);
                Expand(ref minX, ref minY, ref maxX, ref maxY, bounds);
                lines.Add(new AlienTextLineLayout(
                    lineIndex,
                    lineWords.Count - 1 - lineIndex,
                    columnX,
                    originY,
                    columnWidths[lineIndex],
                    columnHeights[lineIndex],
                    bounds.MinX,
                    bounds.MinY,
                    bounds.MaxX,
                    bounds.MaxY,
                    placed.AsReadOnly()));
                cursorRight = columnX - lineGapPx;
            }

            return new AlienTextLayout(
                text,
                script.Direction,
                variantIndex,
                originX,
                originY,
                sizePx,
                totalWidth,
                maxHeight,
                minX,
                minY,
                maxX,
                maxY,
                lines.AsReadOnly());
        }
        else
        {
            float cursorY = originY;
            float maxWidth = 0f;
            for (int lineIndex = 0; lineIndex < lineWords.Count; lineIndex++)
            {
                string[] words = lineWords[lineIndex];
                float rowWidth = 0f;
                float rowHeight = 0f;
                for (int wordIndex = 0; wordIndex < words.Length; wordIndex++)
                {
                    AlienWordLayout measured = LayoutWord(script, words[wordIndex], variantIndex, 0f, 0f, sizePx);
                    rowWidth += measured.WidthPx;
                    if (wordIndex > 0)
                    {
                        rowWidth += wordGapPx;
                    }

                    if (measured.HeightPx > rowHeight)
                    {
                        rowHeight = measured.HeightPx;
                    }
                }

                var placed = new List<AlienWordLayout>(words.Length);
                float cursorX = rightToLeft ? originX + rowWidth : originX;
                foreach (string word in words)
                {
                    AlienWordLayout measured = LayoutWord(script, word, variantIndex, 0f, 0f, sizePx);
                    float wordX;
                    if (rightToLeft)
                    {
                        cursorX -= measured.WidthPx;
                        wordX = cursorX;
                        cursorX -= wordGapPx;
                    }
                    else
                    {
                        wordX = cursorX;
                        cursorX += measured.WidthPx + wordGapPx;
                    }

                    placed.Add(LayoutWord(script, word, variantIndex, wordX, cursorY, sizePx));
                }

                Rect bounds = UnionBounds(placed, originX, cursorY, rowWidth, rowHeight);
                Expand(ref minX, ref minY, ref maxX, ref maxY, bounds);
                lines.Add(new AlienTextLineLayout(
                    lineIndex,
                    lineIndex,
                    originX,
                    cursorY,
                    rowWidth,
                    rowHeight,
                    bounds.MinX,
                    bounds.MinY,
                    bounds.MaxX,
                    bounds.MaxY,
                    placed.AsReadOnly()));
                if (rowWidth > maxWidth)
                {
                    maxWidth = rowWidth;
                }

                cursorY += rowHeight + lineGapPx;
            }

            float totalHeight = cursorY - originY - lineGapPx;
            return new AlienTextLayout(
                text,
                script.Direction,
                variantIndex,
                originX,
                originY,
                sizePx,
                maxWidth,
                totalHeight,
                minX,
                minY,
                maxX,
                maxY,
                lines.AsReadOnly());
        }
    }

    private static void ValidateSizeAndOrigin(float sizePx, float originX, float originY)
    {
        if (!float.IsFinite(sizePx) || sizePx <= 0f)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Размер em должен быть конечным и положительным: {sizePx}.");
        }

        if (!float.IsFinite(originX) || !float.IsFinite(originY))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Начало раскладки должно быть конечным.");
        }
    }

    private static AlienGlyphPlacement BuildPlacement(
        AlienGlyph glyph,
        int index,
        float originX,
        float originY,
        float sizePx)
    {
        float strokeWidth = MathF.Max(MinimumStrokeWidthPx, glyph.StrokeWidth * sizePx);
        float halfStroke = strokeWidth * 0.5f;
        var strokes = new List<AlienViewStroke>(glyph.Path.Count);
        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;

        float currentX = 0f;
        float currentY = 0f;
        float startX = 0f;
        float startY = 0f;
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
                    AppendSegment(
                        strokes,
                        ref minX,
                        ref minY,
                        ref maxX,
                        ref maxY,
                        originX,
                        originY,
                        sizePx,
                        halfStroke,
                        strokeWidth,
                        currentX,
                        currentY,
                        command.X1,
                        command.Y1);
                    currentX = command.X1;
                    currentY = command.Y1;
                    break;
                case AlienPathCommandKind.QuadTo:
                    AppendQuad(
                        strokes,
                        ref minX,
                        ref minY,
                        ref maxX,
                        ref maxY,
                        originX,
                        originY,
                        sizePx,
                        halfStroke,
                        strokeWidth,
                        currentX,
                        currentY,
                        command.X1,
                        command.Y1,
                        command.X2,
                        command.Y2);
                    currentX = command.X2;
                    currentY = command.Y2;
                    break;
                case AlienPathCommandKind.CubicTo:
                    AppendCubic(
                        strokes,
                        ref minX,
                        ref minY,
                        ref maxX,
                        ref maxY,
                        originX,
                        originY,
                        sizePx,
                        halfStroke,
                        strokeWidth,
                        currentX,
                        currentY,
                        command.X1,
                        command.Y1,
                        command.X2,
                        command.Y2,
                        command.X3,
                        command.Y3);
                    currentX = command.X3;
                    currentY = command.Y3;
                    break;
                case AlienPathCommandKind.Dot:
                {
                    float radius = MathF.Max(MinimumDotRadiusPx, MathF.Max(strokeWidth * 0.5f, command.Radius * sizePx));
                    float px = originX + (command.X1 * sizePx);
                    float py = originY + (command.Y1 * sizePx);
                    strokes.Add(new AlienViewStroke(
                        new[] { new AlienViewPoint(px, py) },
                        strokeWidth,
                        true,
                        radius));
                    ExpandPoint(ref minX, ref minY, ref maxX, ref maxY, px, py, radius);
                    currentX = command.X1;
                    currentY = command.Y1;
                    break;
                }

                case AlienPathCommandKind.Close:
                    AppendSegment(
                        strokes,
                        ref minX,
                        ref minY,
                        ref maxX,
                        ref maxY,
                        originX,
                        originY,
                        sizePx,
                        halfStroke,
                        strokeWidth,
                        currentX,
                        currentY,
                        startX,
                        startY);
                    currentX = startX;
                    currentY = startY;
                    break;
                default:
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.InvalidPath,
                        $"Неизвестная команда пути: {command.Kind}.");
            }
        }

        if (strokes.Count == 0)
        {
            minX = originX;
            minY = originY;
            maxX = originX + sizePx;
            maxY = originY + sizePx;
        }

        return new AlienGlyphPlacement(
            index,
            glyph.Key,
            glyph.Kind,
            originX,
            originY,
            sizePx,
            glyph.Advance * sizePx,
            strokeWidth,
            minX,
            minY,
            maxX,
            maxY,
            strokes.AsReadOnly());
    }

    private static void AppendSegment(
        List<AlienViewStroke> strokes,
        ref float minX,
        ref float minY,
        ref float maxX,
        ref float maxY,
        float originX,
        float originY,
        float sizePx,
        float halfStroke,
        float strokeWidth,
        float x0,
        float y0,
        float x1,
        float y1)
    {
        var points = new[]
        {
            new AlienViewPoint(originX + (x0 * sizePx), originY + (y0 * sizePx)),
            new AlienViewPoint(originX + (x1 * sizePx), originY + (y1 * sizePx)),
        };
        AddPolyline(strokes, ref minX, ref minY, ref maxX, ref maxY, points, strokeWidth, halfStroke);
    }

    private static void AppendQuad(
        List<AlienViewStroke> strokes,
        ref float minX,
        ref float minY,
        ref float maxX,
        ref float maxY,
        float originX,
        float originY,
        float sizePx,
        float halfStroke,
        float strokeWidth,
        float x0,
        float y0,
        float cx,
        float cy,
        float x1,
        float y1)
    {
        var points = new AlienViewPoint[CurveSteps + 1];
        for (int step = 0; step <= CurveSteps; step++)
        {
            float t = step / (float)CurveSteps;
            float inv = 1f - t;
            float x = (inv * inv * x0) + (2f * inv * t * cx) + (t * t * x1);
            float y = (inv * inv * y0) + (2f * inv * t * cy) + (t * t * y1);
            points[step] = new AlienViewPoint(originX + (x * sizePx), originY + (y * sizePx));
        }

        AddPolyline(strokes, ref minX, ref minY, ref maxX, ref maxY, points, strokeWidth, halfStroke);
    }

    private static void AppendCubic(
        List<AlienViewStroke> strokes,
        ref float minX,
        ref float minY,
        ref float maxX,
        ref float maxY,
        float originX,
        float originY,
        float sizePx,
        float halfStroke,
        float strokeWidth,
        float x0,
        float y0,
        float c1x,
        float c1y,
        float c2x,
        float c2y,
        float x1,
        float y1)
    {
        var points = new AlienViewPoint[CurveSteps + 1];
        for (int step = 0; step <= CurveSteps; step++)
        {
            float t = step / (float)CurveSteps;
            float inv = 1f - t;
            float inv2 = inv * inv;
            float t2 = t * t;
            float x = (inv2 * inv * x0) + (3f * inv2 * t * c1x) + (3f * inv * t2 * c2x) + (t2 * t * x1);
            float y = (inv2 * inv * y0) + (3f * inv2 * t * c1y) + (3f * inv * t2 * c2y) + (t2 * t * y1);
            points[step] = new AlienViewPoint(originX + (x * sizePx), originY + (y * sizePx));
        }

        AddPolyline(strokes, ref minX, ref minY, ref maxX, ref maxY, points, strokeWidth, halfStroke);
    }

    private static void AddPolyline(
        List<AlienViewStroke> strokes,
        ref float minX,
        ref float minY,
        ref float maxX,
        ref float maxY,
        AlienViewPoint[] points,
        float strokeWidth,
        float halfStroke)
    {
        strokes.Add(new AlienViewStroke(points, strokeWidth, false, 0f));
        foreach (AlienViewPoint point in points)
        {
            ExpandPoint(ref minX, ref minY, ref maxX, ref maxY, point.X, point.Y, halfStroke);
        }
    }

    private static void ExpandPoint(
        ref float minX,
        ref float minY,
        ref float maxX,
        ref float maxY,
        float x,
        float y,
        float radius)
    {
        if (x - radius < minX)
        {
            minX = x - radius;
        }

        if (y - radius < minY)
        {
            minY = y - radius;
        }

        if (x + radius > maxX)
        {
            maxX = x + radius;
        }

        if (y + radius > maxY)
        {
            maxY = y + radius;
        }
    }

    private static Rect UnionBounds(
        IReadOnlyList<AlienWordLayout> words,
        float fallbackX,
        float fallbackY,
        float fallbackWidth,
        float fallbackHeight)
    {
        if (words.Count == 0)
        {
            return new Rect(
                fallbackX,
                fallbackY,
                fallbackX + fallbackWidth,
                fallbackY + fallbackHeight);
        }

        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;
        foreach (AlienWordLayout word in words)
        {
            if (word.BoundsMinX < minX)
            {
                minX = word.BoundsMinX;
            }

            if (word.BoundsMinY < minY)
            {
                minY = word.BoundsMinY;
            }

            if (word.BoundsMaxX > maxX)
            {
                maxX = word.BoundsMaxX;
            }

            if (word.BoundsMaxY > maxY)
            {
                maxY = word.BoundsMaxY;
            }
        }

        return new Rect(minX, minY, maxX, maxY);
    }

    private static void Expand(
        ref float minX,
        ref float minY,
        ref float maxX,
        ref float maxY,
        Rect bounds)
    {
        if (bounds.MinX < minX)
        {
            minX = bounds.MinX;
        }

        if (bounds.MinY < minY)
        {
            minY = bounds.MinY;
        }

        if (bounds.MaxX > maxX)
        {
            maxX = bounds.MaxX;
        }

        if (bounds.MaxY > maxY)
        {
            maxY = bounds.MaxY;
        }
    }

    private readonly record struct Rect(float MinX, float MinY, float MaxX, float MaxY);
}
