using System;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Language;

/// <summary>
/// Команда нормализованного векторного пути глифа.
/// </summary>
/// <remarks>
/// Координаты нормированы в квадрат 0…1: X — слева направо, Y — сверху вниз,
/// базовая линия задаётся <see cref="AlienGlyphMetrics.Baseline"/>. Семантика полей:
/// <list type="bullet">
/// <item><see cref="AlienPathCommandKind.MoveTo"/> — X1/Y1;</item>
/// <item><see cref="AlienPathCommandKind.LineTo"/> — X1/Y1 (конец отрезка);</item>
/// <item><see cref="AlienPathCommandKind.QuadTo"/> — X1/Y1 (контроль), X2/Y2 (конец);</item>
/// <item><see cref="AlienPathCommandKind.CubicTo"/> — X1/Y1 и X2/Y2 (контроли), X3/Y3 (конец);</item>
/// <item><see cref="AlienPathCommandKind.Dot"/> — X1/Y1 (центр), <see cref="Radius"/>;</item>
/// <item><see cref="AlienPathCommandKind.Close"/> — поля не используются.</item>
/// </list>
/// </remarks>
/// <param name="Kind">Тип команды.</param>
/// <param name="X1">Первая координата X.</param>
/// <param name="Y1">Первая координата Y.</param>
/// <param name="X2">Вторая координата X.</param>
/// <param name="Y2">Вторая координата Y.</param>
/// <param name="X3">Третья координата X.</param>
/// <param name="Y3">Третья координата Y.</param>
/// <param name="Radius">Радиус точки (для <see cref="AlienPathCommandKind.Dot"/>).</param>
public readonly record struct AlienPathCommand(
    AlienPathCommandKind Kind,
    float X1,
    float Y1,
    float X2,
    float Y2,
    float X3,
    float Y3,
    float Radius)
{
    /// <summary>Создаёт команду перехода.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    public static AlienPathCommand MoveTo(float x, float y)
        => new(AlienPathCommandKind.MoveTo, x, y, 0f, 0f, 0f, 0f, 0f);

    /// <summary>Создаёт команду отрезка.</summary>
    /// <param name="x">Координата X конца.</param>
    /// <param name="y">Координата Y конца.</param>
    public static AlienPathCommand LineTo(float x, float y)
        => new(AlienPathCommandKind.LineTo, x, y, 0f, 0f, 0f, 0f, 0f);

    /// <summary>Создаёт квадратичную кривую Безье.</summary>
    /// <param name="controlX">Контроль X.</param>
    /// <param name="controlY">Контроль Y.</param>
    /// <param name="x">Конец X.</param>
    /// <param name="y">Конец Y.</param>
    public static AlienPathCommand QuadTo(float controlX, float controlY, float x, float y)
        => new(AlienPathCommandKind.QuadTo, controlX, controlY, x, y, 0f, 0f, 0f);

    /// <summary>Создаёт кубическую кривую Безье.</summary>
    /// <param name="control1X">Первый контроль X.</param>
    /// <param name="control1Y">Первый контроль Y.</param>
    /// <param name="control2X">Второй контроль X.</param>
    /// <param name="control2Y">Второй контроль Y.</param>
    /// <param name="x">Конец X.</param>
    /// <param name="y">Конец Y.</param>
    public static AlienPathCommand CubicTo(
        float control1X,
        float control1Y,
        float control2X,
        float control2Y,
        float x,
        float y)
        => new(AlienPathCommandKind.CubicTo, control1X, control1Y, control2X, control2Y, x, y, 0f);

    /// <summary>Создаёт точку.</summary>
    /// <param name="x">Центр X.</param>
    /// <param name="y">Центр Y.</param>
    /// <param name="radius">Радиус.</param>
    public static AlienPathCommand Dot(float x, float y, float radius)
        => new(AlienPathCommandKind.Dot, x, y, 0f, 0f, 0f, 0f, radius);

    /// <summary>Создаёт команду замыкания.</summary>
    public static AlienPathCommand Close()
        => new(AlienPathCommandKind.Close, 0f, 0f, 0f, 0f, 0f, 0f, 0f);

    /// <summary>Рисует ли команда что-либо (линия, кривая или точка).</summary>
    public bool IsDraw => Kind is AlienPathCommandKind.LineTo
        or AlienPathCommandKind.QuadTo
        or AlienPathCommandKind.CubicTo
        or AlienPathCommandKind.Dot;

    /// <summary>Все числа конечны (не NaN и не бесконечность).</summary>
    public bool IsFinite
        => float.IsFinite(X1) && float.IsFinite(Y1)
           && float.IsFinite(X2) && float.IsFinite(Y2)
           && float.IsFinite(X3) && float.IsFinite(Y3)
           && float.IsFinite(Radius);

    /// <summary>Возвращает копию с клампами координат и радиуса.</summary>
    public AlienPathCommand Clamp()
    {
        float radius = Kind == AlienPathCommandKind.Dot
            ? Math.Clamp(Radius, 0.01f, 0.25f)
            : 0f;
        return this with
        {
            X1 = Math.Clamp(X1, 0f, 1f),
            Y1 = Math.Clamp(Y1, 0f, 1f),
            X2 = Math.Clamp(X2, 0f, 1f),
            Y2 = Math.Clamp(Y2, 0f, 1f),
            X3 = Math.Clamp(X3, 0f, 1f),
            Y3 = Math.Clamp(Y3, 0f, 1f),
            Radius = radius,
        };
    }

    /// <summary>Возвращает стабильную подпись команды (invariant culture).</summary>
    public string Signature()
    {
        var builder = new StringBuilder(48);
        builder.Append((int)Kind);
        Append(builder, X1);
        Append(builder, Y1);
        Append(builder, X2);
        Append(builder, Y2);
        Append(builder, X3);
        Append(builder, Y3);
        Append(builder, Radius);
        return builder.ToString();
    }

    private static void Append(StringBuilder builder, float value)
    {
        builder.Append(',');
        builder.Append(value.ToString("0.####", CultureInfo.InvariantCulture));
    }
}

/// <summary>Глиф письменности: ключ, категория, векторный путь и метрики.</summary>
/// <param name="Key">Стабильный ключ (<c>p:AH</c>, <c>v:IY</c>, <c>s:ka</c>, <c>l:a</c>, <c>x:.</c>).</param>
/// <param name="Kind">Категория глифа.</param>
/// <param name="Style">Стиль начертания.</param>
/// <param name="PhonemeCode">Код фонемы для фонемных глифов (иначе пусто).</param>
/// <param name="Path">Векторный путь в нормированных координатах.</param>
/// <param name="Advance">Ширина продвижения в em.</param>
/// <param name="StrokeWidth">Толщина штриха в em.</param>
/// <param name="SideBearing">Боковой отступ в em.</param>
/// <param name="IsConnected">Соединяется ли глиф с соседом.</param>
public sealed record AlienGlyph(
    string Key,
    AlienGlyphKind Kind,
    AlienGlyphStyle Style,
    string PhonemeCode,
    IReadOnlyList<AlienPathCommand> Path,
    float Advance,
    float StrokeWidth,
    float SideBearing,
    bool IsConnected)
{
    /// <summary>Содержит ли глиф хотя бы одну рисуемую команду.</summary>
    public bool IsEmpty
    {
        get
        {
            foreach (AlienPathCommand command in Path)
            {
                if (command.IsDraw)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Все команды конечны.</summary>
    public bool IsFinite
    {
        get
        {
            foreach (AlienPathCommand command in Path)
            {
                if (!command.IsFinite)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Возвращает копию с клампами метрик и координат.</summary>
    public AlienGlyph Clamp()
    {
        var path = new AlienPathCommand[Path.Count];
        for (int i = 0; i < Path.Count; i++)
        {
            path[i] = Path[i].Clamp();
        }

        return this with
        {
            Path = Array.AsReadOnly(path),
            Advance = Math.Clamp(Advance, 0.15f, 2f),
            StrokeWidth = Math.Clamp(StrokeWidth, 0.02f, 0.3f),
            SideBearing = Math.Clamp(SideBearing, 0f, 0.4f),
        };
    }

    /// <summary>Возвращает стабильную подпись геометрии (без метрик).</summary>
    public string Signature()
    {
        var builder = new StringBuilder(64 + (Path.Count * 48));
        builder.Append(Key);
        builder.Append('|');
        builder.Append((int)Style);
        builder.Append('|');
        foreach (AlienPathCommand command in Path)
        {
            builder.Append(command.Signature());
            builder.Append(';');
        }

        return builder.ToString();
    }
}

/// <summary>Глобальные метрики шрифта в em.</summary>
/// <param name="EmSize">Размер em (всегда 1 — координаты нормированы).</param>
/// <param name="Ascent">Высота над базовой линией.</param>
/// <param name="Descent">Глубина под базовой линией.</param>
/// <param name="Baseline">Положение базовой линии сверху (0…1).</param>
/// <param name="LineHeight">Межстрочный интервал.</param>
/// <param name="DefaultAdvance">Продвижение по умолчанию.</param>
public sealed record AlienGlyphMetrics(
    float EmSize,
    float Ascent,
    float Descent,
    float Baseline,
    float LineHeight,
    float DefaultAdvance)
{
    /// <summary>Метрики по умолчанию для нормированного PS1-шрифта.</summary>
    public static AlienGlyphMetrics Default { get; } = new(1f, 0.78f, 0.22f, 0.78f, 1.12f, 0.72f);
}

/// <summary>Вариант начертания: стиль, наклон, толщина и связность.</summary>
/// <param name="Index">Индекс варианта (0 — основной).</param>
/// <param name="Name">Русское имя варианта.</param>
/// <param name="Style">Стиль начертания.</param>
/// <param name="Slant">Наклон в долях em.</param>
/// <param name="StrokeWidth">Толщина штриха в em.</param>
/// <param name="Roundness">Округлость 0…1.</param>
/// <param name="LetterSpacing">Межбуквенный интервал в em.</param>
/// <param name="IsConnected">Соединяются ли глифы линией.</param>
public sealed record AlienScriptVariant(
    int Index,
    string Name,
    AlienGlyphStyle Style,
    float Slant,
    float StrokeWidth,
    float Roundness,
    float LetterSpacing,
    bool IsConnected);