using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>
/// Детерминированная фабрика векторных глифов: строит форму по ключу, стилю и варианту начертания.
/// </summary>
/// <remarks>
/// Форма зависит только от ключа, стиля, параметров варианта и номера попытки. Никаких
/// случайных источников, кроме <see cref="DeterministicRandom"/> с производным сидом.
/// Все координаты остаются внутри квадрата 0…1 с полями.
/// </remarks>
internal static class AlienGlyphFactory
{
    /// <summary>Создаёт глиф.</summary>
    /// <param name="key">Ключ глифа.</param>
    /// <param name="kind">Категория глифа.</param>
    /// <param name="phonemeCode">Код фонемы (пусто для нефонемных глифов).</param>
    /// <param name="variant">Вариант начертания.</param>
    /// <param name="scriptSeed">Сид письменности.</param>
    /// <param name="attempt">Номер попытки (для разрешения коллизий подписей).</param>
    public static AlienGlyph Build(
        string key,
        AlienGlyphKind kind,
        string phonemeCode,
        AlienScriptVariant variant,
        ulong scriptSeed,
        int attempt)
    {
        ulong glyphSeed = AlienLanguageSeeds.For(
            scriptSeed,
            AlienSeedPurpose.GlyphShapePick,
            SeedHelper.FromString(key),
            variant.Index,
            attempt);
        var random = new DeterministicRandom(glyphSeed);
        var path = new List<AlienPathCommand>(10);
        switch (variant.Style)
        {
            case AlienGlyphStyle.Strokes:
                BuildStrokes(path, variant, random);
                break;
            case AlienGlyphStyle.Runic:
                BuildRunic(path, variant, random);
                break;
            case AlienGlyphStyle.Cuneiform:
                BuildCuneiform(path, variant, random);
                break;
            case AlienGlyphStyle.Flowing:
                BuildFlowing(path, variant, random);
                break;
            case AlienGlyphStyle.Geometric:
                BuildGeometric(path, variant, random);
                break;
            case AlienGlyphStyle.DotMatrix:
                BuildDotMatrix(path, variant, random);
                break;
            case AlienGlyphStyle.ArcWire:
                BuildArcWire(path, variant, random);
                break;
            default:
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidGlyph,
                    $"Неизвестный стиль глифа: {variant.Style}.");
        }

        if (attempt > 0)
        {
            // Уникальная метка-точка разрешает редкие коллизии одинаковых путей.
            float x = 0.1f + ((attempt * 37) % 80) / 100f;
            float y = 0.1f + ((attempt * 53) % 80) / 100f;
            path.Add(AlienPathCommand.Dot(Clamp01(x), Clamp01(y), 0.03f));
        }

        float advance = kind == AlienGlyphKind.Punctuation
            ? 0.42f
            : 0.56f + ((float)random.NextDouble() * 0.34f);
        return new AlienGlyph(
            key,
            kind,
            variant.Style,
            phonemeCode,
            path.AsReadOnly(),
            advance,
            variant.StrokeWidth,
            0.05f,
            variant.IsConnected);
    }

    private static void BuildStrokes(
        List<AlienPathCommand> path,
        AlienScriptVariant variant,
        DeterministicRandom random)
    {
        int form = random.NextInt(3);
        float stemX = 0.28f + (float)random.NextDouble() * 0.18f;
        if (form == 0)
        {
            path.Add(AlienPathCommand.MoveTo(Slant(variant, stemX, 0.12f), 0.12f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, stemX, 0.88f), 0.88f));
            path.Add(AlienPathCommand.MoveTo(Slant(variant, stemX, 0.46f), 0.46f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.78f, 0.22f), 0.22f));
            return;
        }

        if (form == 1)
        {
            path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.2f, 0.3f), 0.3f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.5f, 0.12f), 0.12f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.78f, 0.42f), 0.42f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.36f, 0.74f), 0.74f));
            return;
        }

        path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.24f, 0.2f), 0.2f));
        path.Add(AlienPathCommand.LineTo(Slant(variant, 0.72f, 0.2f), 0.2f));
        path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.48f, 0.2f), 0.2f));
        path.Add(AlienPathCommand.LineTo(Slant(variant, 0.48f, 0.82f), 0.82f));
        path.Add(AlienPathCommand.LineTo(Slant(variant, 0.7f, 0.64f), 0.64f));
    }

    private static void BuildRunic(
        List<AlienPathCommand> path,
        AlienScriptVariant variant,
        DeterministicRandom random)
    {
        int strokes = 3 + random.NextInt(2);
        float x = 0.22f + (float)random.NextDouble() * 0.12f;
        float y = 0.14f;
        path.Add(AlienPathCommand.MoveTo(Slant(variant, x, y), y));
        for (int i = 0; i < strokes; i++)
        {
            float nextX = 0.24f + (float)random.NextDouble() * 0.54f;
            float nextY = 0.14f + (0.68f * (i + 1) / strokes);
            path.Add(AlienPathCommand.LineTo(Slant(variant, nextX, nextY), nextY));
            if (random.NextDouble() < 0.35)
            {
                path.Add(AlienPathCommand.MoveTo(Slant(variant, x, nextY), nextY));
            }
        }

        path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.3f, 0.16f), 0.16f));
        path.Add(AlienPathCommand.LineTo(Slant(variant, 0.78f, 0.16f), 0.16f));
    }

    private static void BuildCuneiform(
        List<AlienPathCommand> path,
        AlienScriptVariant variant,
        DeterministicRandom random)
    {
        int rows = 2 + random.NextInt(2);
        for (int row = 0; row < rows; row++)
        {
            float y = 0.24f + (row * (0.5f / Math.Max(1, rows - 1)));
            float x = 0.18f + (float)random.NextDouble() * 0.1f;
            path.Add(AlienPathCommand.MoveTo(Slant(variant, x, y), y));
            path.Add(AlienPathCommand.LineTo(Slant(variant, x + 0.24f, y + 0.02f), y + 0.02f));
            path.Add(AlienPathCommand.MoveTo(Slant(variant, x + 0.12f, y - 0.04f), y - 0.04f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, x + 0.12f, y + 0.08f), y + 0.08f));
        }

        int dots = 1 + random.NextInt(2);
        for (int i = 0; i < dots; i++)
        {
            path.Add(AlienPathCommand.Dot(
                Clamp01(Slant(variant, 0.7f, 0.3f + (i * 0.18f))),
                0.3f + (i * 0.18f),
                0.035f));
        }
    }

    private static void BuildFlowing(
        List<AlienPathCommand> path,
        AlienScriptVariant variant,
        DeterministicRandom random)
    {
        float startX = 0.16f;
        float startY = 0.72f;
        path.Add(AlienPathCommand.MoveTo(Slant(variant, startX, startY), startY));
        float control1X = 0.3f + (float)random.NextDouble() * 0.14f;
        float control1Y = 0.1f + (0.2f * variant.Roundness);
        float control2X = 0.72f + (float)random.NextDouble() * 0.12f;
        float control2Y = 0.3f + (0.3f * variant.Roundness);
        path.Add(AlienPathCommand.CubicTo(
            Slant(variant, control1X, control1Y),
            control1Y,
            Slant(variant, control2X, control2Y),
            control2Y,
            Slant(variant, 0.82f, 0.78f),
            0.78f));
        if (random.NextDouble() < 0.6)
        {
            path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.24f, 0.84f), 0.84f));
            path.Add(AlienPathCommand.QuadTo(
                Slant(variant, 0.5f, 0.58f),
                0.58f,
                Slant(variant, 0.76f, 0.84f),
                0.84f));
        }
    }

    private static void BuildGeometric(
        List<AlienPathCommand> path,
        AlienScriptVariant variant,
        DeterministicRandom random)
    {
        bool triangle = random.NextDouble() < 0.4;
        if (triangle)
        {
            path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.5f, 0.14f), 0.14f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.82f, 0.8f), 0.8f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.18f, 0.8f), 0.8f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.5f, 0.14f), 0.14f));
            path.Add(AlienPathCommand.Close());
            path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.5f, 0.36f), 0.36f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.5f, 0.66f), 0.66f));
            return;
        }

        float left = 0.22f;
        float right = 0.78f;
        float top = 0.2f;
        float bottom = 0.78f;
        path.Add(AlienPathCommand.MoveTo(Slant(variant, left, top), top));
        path.Add(AlienPathCommand.LineTo(Slant(variant, right, top), top));
        path.Add(AlienPathCommand.LineTo(Slant(variant, right, bottom), bottom));
        path.Add(AlienPathCommand.LineTo(Slant(variant, left, bottom), bottom));
        path.Add(AlienPathCommand.LineTo(Slant(variant, left, top), top));
        path.Add(AlienPathCommand.Close());
        if (random.NextDouble() < 0.6)
        {
            path.Add(AlienPathCommand.MoveTo(Slant(variant, left, 0.5f), 0.5f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, right, 0.5f), 0.5f));
        }
    }

    private static void BuildDotMatrix(
        List<AlienPathCommand> path,
        AlienScriptVariant variant,
        DeterministicRandom random)
    {
        int dots = 3 + random.NextInt(4);
        var used = new HashSet<int>();
        int guard = 0;
        while (used.Count < dots && guard < 32)
        {
            guard++;
            int cell = random.NextInt(9);
            if (!used.Add(cell))
            {
                continue;
            }

            float x = 0.24f + ((cell % 3) * 0.26f);
            float y = 0.22f + ((cell / 3) * 0.26f);
            path.Add(AlienPathCommand.Dot(Clamp01(Slant(variant, x, y)), y, 0.045f));
        }

        path.Add(AlienPathCommand.Dot(Clamp01(Slant(variant, 0.5f, 0.12f)), 0.12f, 0.03f));
        path.Add(AlienPathCommand.Dot(Clamp01(Slant(variant, 0.5f, 0.88f)), 0.88f, 0.03f));
    }

    private static void BuildArcWire(
        List<AlienPathCommand> path,
        AlienScriptVariant variant,
        DeterministicRandom random)
    {
        float y = 0.7f;
        path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.18f, y), y));
        path.Add(AlienPathCommand.QuadTo(
            Slant(variant, 0.5f, 0.16f - (0.08f * variant.Roundness)),
            0.16f - (0.08f * variant.Roundness),
            Slant(variant, 0.82f, y),
            y));
        path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.5f, 0.2f), 0.2f));
        path.Add(AlienPathCommand.LineTo(Slant(variant, 0.5f, 0.86f), 0.86f));
        if (random.NextDouble() < 0.55)
        {
            path.Add(AlienPathCommand.MoveTo(Slant(variant, 0.26f, 0.48f), 0.48f));
            path.Add(AlienPathCommand.LineTo(Slant(variant, 0.74f, 0.48f), 0.48f));
        }
    }

    private static float Slant(AlienScriptVariant variant, float x, float y)
        => Clamp01(x + (variant.Slant * (1f - y)));

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}