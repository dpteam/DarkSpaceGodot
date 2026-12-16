using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Локальный искусственный/эмиссионный источник: станция, корабль, факел двигателя, светящаяся поверхность.
/// </summary>
/// <remarks>
/// Фотометрическая модель: сила света в канделах даёт освещённость <c>Ev = I / d²</c> (люкс) на
/// расстоянии <c>d</c> в метрах — закон обратных квадратов без дополнительных допущений.
/// Необязательный <see cref="RangeAu"/> задаёт плавное затухание к нулю (для экономии вкладов
/// в дальней зоне): <c>fade = (1 − (d/r)²)²</c> при <c>d &lt; r</c>, иначе 0.
/// </remarks>
public sealed record LocalLightSource
{
    /// <summary>Максимальная допустимая сила света, кд.</summary>
    public const double MaxLuminousIntensityCandela = 1.0e15;

    /// <summary>Имя источника (для отладки и вкладов).</summary>
    public string Name { get; init; } = "light";

    /// <summary>Тип локального источника.</summary>
    public LocalLightKind Kind { get; init; } = LocalLightKind.Station;

    /// <summary>Положение источника в системе координат сцены, AU.</summary>
    public Vector3D PositionAu { get; init; }

    /// <summary>Сила света, канделы (кд = лм/ср).</summary>
    public double LuminousIntensityCandela { get; init; }

    /// <summary>Линейный цвет источника (нормируется по максимуму при расчёте).</summary>
    public LightingRgb Color { get; init; } = LightingRgb.White;

    /// <summary>Радиус действия в AU (≤ 0 — без ограничения, чистый обратный квадрат).</summary>
    public double RangeAu { get; init; }

    /// <summary>Возвращает копию с конечными и допустимыми значениями полей.</summary>
    public LocalLightSource Clamped()
    {
        LocalLightKind kind = Enum.IsDefined(typeof(LocalLightKind), Kind) ? Kind : LocalLightKind.Station;
        LightingRgb color = Color.Sanitized();
        color = new LightingRgb(
            LightingMath.ClampFinite(color.R, 0.0, 100.0, 1.0),
            LightingMath.ClampFinite(color.G, 0.0, 100.0, 1.0),
            LightingMath.ClampFinite(color.B, 0.0, 100.0, 1.0));
        if (!(color.MaxChannel > LightingMath.Epsilon))
        {
            color = LightingRgb.White;
        }

        return new LocalLightSource
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "light" : Name.Trim(),
            Kind = kind,
            PositionAu = LightingMath.IsFinite(PositionAu) ? PositionAu : Vector3D.Zero,
            LuminousIntensityCandela = LightingMath.ClampFinite(LuminousIntensityCandela, 0.0, MaxLuminousIntensityCandela, 0.0),
            Color = color,
            RangeAu = LightingMath.ClampFinite(RangeAu, 0.0, 1.0e9, 0.0),
        };
    }
}
