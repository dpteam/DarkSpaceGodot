using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Language;

/// <summary>JSON-запись команды пути глифа.</summary>
public sealed class AlienCommandSave
{
    /// <summary>Имя команды (<see cref="AlienPathCommandKind"/>).</summary>
    public string? Kind { get; set; }

    /// <summary>Первая координата X.</summary>
    public float X1 { get; set; }

    /// <summary>Первая координата Y.</summary>
    public float Y1 { get; set; }

    /// <summary>Вторая координата X.</summary>
    public float X2 { get; set; }

    /// <summary>Вторая координата Y.</summary>
    public float Y2 { get; set; }

    /// <summary>Третья координата X.</summary>
    public float X3 { get; set; }

    /// <summary>Третья координата Y.</summary>
    public float Y3 { get; set; }

    /// <summary>Радиус точки.</summary>
    public float Radius { get; set; }
}

/// <summary>JSON-запись глифа.</summary>
public sealed class AlienGlyphSave
{
    /// <summary>Индекс варианта начертания.</summary>
    public int Variant { get; set; }

    /// <summary>Ключ глифа.</summary>
    public string? Key { get; set; }

    /// <summary>Категория глифа (<see cref="AlienGlyphKind"/>).</summary>
    public string? Kind { get; set; }

    /// <summary>Стиль начертания (<see cref="AlienGlyphStyle"/>).</summary>
    public string? Style { get; set; }

    /// <summary>Код фонемы (если есть).</summary>
    public string? PhonemeCode { get; set; }

    /// <summary>Продвижение в em.</summary>
    public float Advance { get; set; }

    /// <summary>Толщина штриха в em.</summary>
    public float StrokeWidth { get; set; }

    /// <summary>Боковой отступ в em.</summary>
    public float SideBearing { get; set; }

    /// <summary>Соединяется ли глиф с соседом.</summary>
    public bool IsConnected { get; set; }

    /// <summary>Путь глифа.</summary>
    public List<AlienCommandSave> Path { get; set; } = new();
}

/// <summary>JSON-запись варианта начертания.</summary>
public sealed class AlienVariantSave
{
    /// <summary>Индекс варианта.</summary>
    public int Index { get; set; }

    /// <summary>Русское имя варианта.</summary>
    public string? Name { get; set; }

    /// <summary>Стиль начертания.</summary>
    public string? Style { get; set; }

    /// <summary>Наклон.</summary>
    public float Slant { get; set; }

    /// <summary>Толщина штриха.</summary>
    public float StrokeWidth { get; set; }

    /// <summary>Округлость.</summary>
    public float Roundness { get; set; }

    /// <summary>Межбуквенный интервал.</summary>
    public float LetterSpacing { get; set; }

    /// <summary>Связность глифов.</summary>
    public bool IsConnected { get; set; }
}

/// <summary>JSON-запись метрик шрифта.</summary>
public sealed class AlienMetricsSave
{
    /// <summary>Размер em.</summary>
    public float EmSize { get; set; } = 1f;

    /// <summary>Высота над базовой линией.</summary>
    public float Ascent { get; set; } = 0.78f;

    /// <summary>Глубина под базовой линией.</summary>
    public float Descent { get; set; } = 0.22f;

    /// <summary>Положение базовой линии.</summary>
    public float Baseline { get; set; } = 0.78f;

    /// <summary>Межстрочный интервал.</summary>
    public float LineHeight { get; set; } = 1.12f;

    /// <summary>Продвижение по умолчанию.</summary>
    public float DefaultAdvance { get; set; } = 0.72f;
}

/// <summary>
/// JSON-сохранение схемы письменности (schema 1): стиль, направление, варианты, глифы и метрики.
/// </summary>
/// <remarks>
/// Загрузка клампит координаты и метрики в допустимые диапазоны, отклоняет NaN/бесконечности,
/// неизвестные enum-значения, пустые пути и дублирующиеся ключи глифов (<see cref="AlienErrorCode.CorruptData"/>).
/// </remarks>
public sealed class AlienScriptSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Сид письменности.</summary>
    public ulong Seed { get; set; }

    /// <summary>Основной стиль (<see cref="AlienGlyphStyle"/>).</summary>
    public string? PrimaryStyle { get; set; }

    /// <summary>Направление письма (<see cref="AlienScriptDirection"/>).</summary>
    public string? Direction { get; set; }

    /// <summary>Межбуквенный интервал.</summary>
    public float LetterSpacing { get; set; }

    /// <summary>Межстрочный интервал.</summary>
    public float LineHeight { get; set; }

    /// <summary>Соединяются ли слова.</summary>
    public bool WordsJoined { get; set; }

    /// <summary>Метрики шрифта.</summary>
    public AlienMetricsSave Metrics { get; set; } = new();

    /// <summary>Варианты начертания.</summary>
    public List<AlienVariantSave> Variants { get; set; } = new();

    /// <summary>Глифы всех вариантов.</summary>
    public List<AlienGlyphSave> Glyphs { get; set; } = new();

    /// <summary>Создаёт снимок письменности.</summary>
    /// <param name="script">Письменность.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="script"/> равен <see langword="null"/>.</exception>
    public static AlienScriptSaveState Capture(AlienScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        var state = new AlienScriptSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            Seed = script.Seed,
            PrimaryStyle = script.PrimaryStyle.ToString(),
            Direction = script.Direction.ToString(),
            LetterSpacing = script.LetterSpacing,
            LineHeight = script.LineHeight,
            WordsJoined = script.WordsJoined,
            Metrics = new AlienMetricsSave
            {
                EmSize = script.Metrics.EmSize,
                Ascent = script.Metrics.Ascent,
                Descent = script.Metrics.Descent,
                Baseline = script.Metrics.Baseline,
                LineHeight = script.Metrics.LineHeight,
                DefaultAdvance = script.Metrics.DefaultAdvance,
            },
        };

        foreach (AlienScriptVariant variant in script.Variants)
        {
            state.Variants.Add(new AlienVariantSave
            {
                Index = variant.Index,
                Name = variant.Name,
                Style = variant.Style.ToString(),
                Slant = variant.Slant,
                StrokeWidth = variant.StrokeWidth,
                Roundness = variant.Roundness,
                LetterSpacing = variant.LetterSpacing,
                IsConnected = variant.IsConnected,
            });
        }

        for (int variantIndex = 0; variantIndex < script.VariantGlyphs.Count; variantIndex++)
        {
            foreach (AlienGlyph glyph in script.VariantGlyphs[variantIndex])
            {
                var save = new AlienGlyphSave
                {
                    Variant = variantIndex,
                    Key = glyph.Key,
                    Kind = glyph.Kind.ToString(),
                    Style = glyph.Style.ToString(),
                    PhonemeCode = glyph.PhonemeCode,
                    Advance = glyph.Advance,
                    StrokeWidth = glyph.StrokeWidth,
                    SideBearing = glyph.SideBearing,
                    IsConnected = glyph.IsConnected,
                };
                foreach (AlienPathCommand command in glyph.Path)
                {
                    save.Path.Add(new AlienCommandSave
                    {
                        Kind = command.Kind.ToString(),
                        X1 = command.X1,
                        Y1 = command.Y1,
                        X2 = command.X2,
                        Y2 = command.Y2,
                        X3 = command.X3,
                        Y3 = command.Y3,
                        Radius = command.Radius,
                    });
                }

                state.Glyphs.Add(save);
            }
        }

        return state;
    }

    /// <summary>Сериализует письменность в JSON.</summary>
    /// <param name="script">Письменность.</param>
    public static string ToJson(AlienScript script) => ToJson(Capture(script));

    /// <summary>Сериализует это состояние в JSON.</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Сериализует состояние в JSON.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если состояние не проходит валидацию.</exception>
    public static string ToJson(AlienScriptSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Validate();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает JSON письменности.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(AlienScript)"/>.</param>
    /// <exception cref="AlienLanguageException">Если JSON повреждён или несовместим.</exception>
    public static AlienScriptSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.CorruptData, "Пустое сохранение письменности.");
        }

        AlienScriptSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<AlienScriptSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AlienLanguageException(AlienErrorCode.CorruptData, "Сохранение письменности повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new AlienLanguageException(
                AlienErrorCode.CorruptData,
                "Сохранение письменности имеет неподдерживаемый формат.",
                ex);
        }

        if (state == null)
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.CorruptData);
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON сохранения.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out AlienScriptSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (AlienLanguageException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Проверяет схему, варианты, глифы и метрики.</summary>
    /// <exception cref="AlienLanguageException">Если данные некорректны.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidSchema,
                $"Несовместимая версия схемы письменности: {SchemaVersion}.");
        }

        if (!TryParse(PrimaryStyle, out AlienGlyphStyle _)
            || !TryParse(Direction, out AlienScriptDirection _))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                "Стиль или направление письма в сохранении неизвестны.");
        }

        if (!IsFinite(LetterSpacing) || !IsFinite(LineHeight) || Metrics == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                "Метрики письменности содержат нечисловые значения.");
        }

        if (!IsFinite(Metrics.EmSize) || !IsFinite(Metrics.Ascent) || !IsFinite(Metrics.Descent)
            || !IsFinite(Metrics.Baseline) || !IsFinite(Metrics.LineHeight)
            || !IsFinite(Metrics.DefaultAdvance))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                "Метрики шрифта содержат нечисловые значения.");
        }

        if (Variants == null || Variants.Count is < 3 or > 5)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                "Ожидалось 3…5 вариантов начертания.");
        }

        var variantIndices = new HashSet<int>();
        foreach (AlienVariantSave? variant in Variants)
        {
            if (variant == null || !variantIndices.Add(variant.Index)
                || variant.Index < 0 || variant.Index >= Variants.Count
                || !TryParse(variant.Style, out AlienGlyphStyle _))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Вариант начертания задан некорректно.");
            }

            if (!IsFinite(variant.Slant) || !IsFinite(variant.StrokeWidth)
                || !IsFinite(variant.Roundness) || !IsFinite(variant.LetterSpacing))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Параметры варианта содержат нечисловые значения.");
            }
        }

        if (Glyphs == null || Glyphs.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                "Сохранение не содержит глифов.");
        }

        var keys = new HashSet<(int, string)>();
        foreach (AlienGlyphSave? glyph in Glyphs)
        {
            if (glyph == null || string.IsNullOrWhiteSpace(glyph.Key)
                || glyph.Variant < 0 || glyph.Variant >= Variants.Count
                || !TryParse(glyph.Kind, out AlienGlyphKind _)
                || !TryParse(glyph.Style, out AlienGlyphStyle _))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Глиф задан некорректно.");
            }

            if (!keys.Add((glyph.Variant, glyph.Key)))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Повторный глиф «{glyph.Key}» в варианте {glyph.Variant}.");
            }

            if (!IsFinite(glyph.Advance) || !IsFinite(glyph.StrokeWidth) || !IsFinite(glyph.SideBearing))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Метрики глифа «{glyph.Key}» содержат нечисловые значения.");
            }

            if (glyph.Path == null || glyph.Path.Count == 0 || glyph.Path.Count > 64)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Путь глифа «{glyph.Key}» пуст или слишком длинный.");
            }

            bool hasDraw = false;
            foreach (AlienCommandSave? command in glyph.Path)
            {
                if (command == null || !TryParse(command.Kind, out AlienPathCommandKind kind))
                {
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.CorruptData,
                        $"Команда пути глифа «{glyph.Key}» неизвестна.");
                }

                if (!IsFinite(command.X1) || !IsFinite(command.Y1)
                    || !IsFinite(command.X2) || !IsFinite(command.Y2)
                    || !IsFinite(command.X3) || !IsFinite(command.Y3)
                    || !IsFinite(command.Radius))
                {
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.CorruptData,
                        $"Координаты глифа «{glyph.Key}» содержат нечисловые значения.");
                }

                if (kind is AlienPathCommandKind.LineTo
                    or AlienPathCommandKind.QuadTo
                    or AlienPathCommandKind.CubicTo
                    or AlienPathCommandKind.Dot)
                {
                    hasDraw = true;
                }
            }

            if (!hasDraw)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Глиф «{glyph.Key}» не содержит рисуемых команд.");
            }
        }
    }

    /// <summary>Восстанавливает письменность с клампами координат и метрик.</summary>
    /// <exception cref="AlienLanguageException">Если данные некорректны.</exception>
    public AlienScript ToScript()
    {
        Validate();
        var variants = new List<AlienScriptVariant>(Variants.Count);
        var ordered = new AlienVariantSave[Variants.Count];
        foreach (AlienVariantSave variant in Variants)
        {
            ordered[variant.Index] = variant;
        }

        foreach (AlienVariantSave variant in ordered)
        {
            _ = TryParse(variant.Style, out AlienGlyphStyle style);
            variants.Add(new AlienScriptVariant(
                variant.Index,
                string.IsNullOrWhiteSpace(variant.Name) ? "Вариант" : variant.Name!,
                style,
                Math.Clamp(variant.Slant, -0.2f, 0.3f),
                Math.Clamp(variant.StrokeWidth, 0.02f, 0.3f),
                Math.Clamp(variant.Roundness, 0f, 1f),
                Math.Clamp(variant.LetterSpacing, 0f, 0.3f),
                variant.IsConnected));
        }

        var variantGlyphs = new List<List<AlienGlyph>>(variants.Count);
        for (int i = 0; i < variants.Count; i++)
        {
            variantGlyphs.Add(new List<AlienGlyph>());
        }

        foreach (AlienGlyphSave save in Glyphs)
        {
            _ = TryParse(save.Kind, out AlienGlyphKind kind);
            _ = TryParse(save.Style, out AlienGlyphStyle style);
            var path = new List<AlienPathCommand>(save.Path.Count);
            foreach (AlienCommandSave command in save.Path)
            {
                _ = TryParse(command.Kind, out AlienPathCommandKind commandKind);
                path.Add(new AlienPathCommand(
                    commandKind,
                    command.X1,
                    command.Y1,
                    command.X2,
                    command.Y2,
                    command.X3,
                    command.Y3,
                    command.Radius).Clamp());
            }

            var glyph = new AlienGlyph(
                save.Key!,
                kind,
                style,
                save.PhonemeCode ?? string.Empty,
                path.AsReadOnly(),
                Math.Clamp(save.Advance, 0.15f, 2f),
                Math.Clamp(save.StrokeWidth, 0.02f, 0.3f),
                Math.Clamp(save.SideBearing, 0f, 0.4f),
                save.IsConnected);
            variantGlyphs[save.Variant].Add(glyph);
        }

        var readOnlyGlyphs = new List<IReadOnlyList<AlienGlyph>>(variants.Count);
        foreach (List<AlienGlyph> glyphs in variantGlyphs)
        {
            if (glyphs.Count == 0)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Один из вариантов не содержит глифов.");
            }

            readOnlyGlyphs.Add(glyphs.AsReadOnly());
        }

        _ = TryParse(PrimaryStyle, out AlienGlyphStyle primaryStyle);
        _ = TryParse(Direction, out AlienScriptDirection direction);
        var metrics = new AlienGlyphMetrics(
            Math.Clamp(Metrics.EmSize <= 0f ? 1f : Metrics.EmSize, 0.5f, 2f),
            Math.Clamp(Metrics.Ascent, 0.4f, 0.98f),
            Math.Clamp(Metrics.Descent, 0.02f, 0.5f),
            Math.Clamp(Metrics.Baseline, 0.5f, 0.95f),
            Math.Clamp(Metrics.LineHeight, 0.8f, 2f),
            Math.Clamp(Metrics.DefaultAdvance, 0.15f, 2f));
        var script = new AlienScript(
            Seed,
            primaryStyle,
            direction,
            variants.AsReadOnly(),
            metrics,
            Math.Clamp(LetterSpacing, 0f, 0.3f),
            Math.Clamp(LineHeight, 0.8f, 2f),
            WordsJoined,
            readOnlyGlyphs[0],
            readOnlyGlyphs.AsReadOnly());
        script.Validate();
        return script;
    }

    private static bool TryParse<T>(string? value, out T result)
        where T : struct, Enum
    {
        result = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (!Enum.TryParse(value, ignoreCase: true, out result))
        {
            return false;
        }

        return Enum.IsDefined(typeof(T), result);
    }

    private static bool IsFinite(float value) => float.IsFinite(value);
}