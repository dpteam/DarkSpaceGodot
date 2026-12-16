using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Тело, отражающее звёздный свет: планета, луна или кольцо (аннулус вокруг тела).
/// </summary>
/// <remarks>
/// <para>
/// Модель — ламбертовский отражающий диск с геометрическим альбедо <see cref="Albedo"/> и фазовой
/// функцией сферы Ламберта <c>Φ(α) = (sin α + (π − α)·cos α) / π</c>, нормированной к 1 в полной фазе.
/// Освещённость у наблюдателя: <c>Ev = Ev_звезды(у тела) · A · Φ(α) · (R² / d²) · k_ring</c>,
/// где <c>k_ring = (R_out² − R_in²) / R² · opacity</c> для кольца и 1 для сферы.
/// </para>
/// <para>
/// Газовые гиганты отражают больше за счёт большого радиуса (<c>R²</c>), кольца — за счёт площади
/// аннулуса и прозрачности. Внутреннее свечение поверхности (лава/атмосфера) в Phase 0 не моделируется.
/// </para>
/// </remarks>
public sealed record ReflectedLightSource
{
    /// <summary>Максимальный геометрический альбедо.</summary>
    public const double MaxAlbedo = 1.0;

    /// <summary>Максимальный допустимый радиус тела, AU.</summary>
    public const double MaxRadiusAu = 10_000.0;

    /// <summary>Имя тела (для отладки и вкладов).</summary>
    public string Name { get; init; } = "body";

    /// <summary>Положение центра тела в системе координат сцены, AU.</summary>
    public Vector3D PositionAu { get; init; }

    /// <summary>Радиус тела, AU.</summary>
    public double RadiusAu { get; init; } = 4.2587505e-5;

    /// <summary>Геометрическое альбедо 0..1 (океанический мир ≈ 0.3, каменистый ≈ 0.12, лёд ≈ 0.6).</summary>
    public double Albedo { get; init; } = 0.12;

    /// <summary>Истина, если светится кольцо (аннулус вокруг тела), а не сферический диск.</summary>
    public bool IsRing { get; init; }

    /// <summary>Внутренний радиус кольца, AU (используется при <see cref="IsRing"/>).</summary>
    public double RingInnerRadiusAu { get; init; }

    /// <summary>Внешний радиус кольца, AU (используется при <see cref="IsRing"/>).</summary>
    public double RingOuterRadiusAu { get; init; }

    /// <summary>Непрозрачность/заполнение кольца 0..1 (доля отражающей площади аннулуса).</summary>
    public double RingOpacity01 { get; init; } = 0.5;

    /// <summary>
    /// Эффективный квадрат отражающего радиуса: <c>R²</c> для сферы или
    /// <c>(R_out² − R_in²)·opacity</c> для кольца.
    /// </summary>
    public double EffectiveReflectingRadiusSquared()
    {
        if (!IsRing)
        {
            double r = LightingMath.Safe(RadiusAu);
            return r > 0.0 ? r * r : 0.0;
        }

        double inner = LightingMath.Safe(RingInnerRadiusAu);
        double outer = LightingMath.Safe(RingOuterRadiusAu);
        if (!(outer > inner) || inner < 0.0)
        {
            return 0.0;
        }

        double opacity = LightingMath.ClampFinite(RingOpacity01, 0.0, 1.0, 0.0);
        return (outer * outer - inner * inner) * opacity;
    }

    /// <summary>Возвращает копию с конечными и допустимыми значениями полей.</summary>
    public ReflectedLightSource Clamped()
    {
        double radius = LightingMath.ClampFinite(RadiusAu, 0.0, MaxRadiusAu, 4.2587505e-5);
        double inner = LightingMath.ClampFinite(RingInnerRadiusAu, 0.0, MaxRadiusAu, 0.0);
        double outer = LightingMath.ClampFinite(RingOuterRadiusAu, 0.0, MaxRadiusAu, 0.0);
        if (outer < inner)
        {
            outer = inner;
        }

        return new ReflectedLightSource
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "body" : Name.Trim(),
            PositionAu = LightingMath.IsFinite(PositionAu) ? PositionAu : Vector3D.Zero,
            RadiusAu = radius,
            Albedo = LightingMath.ClampFinite(Albedo, 0.0, MaxAlbedo, 0.0),
            IsRing = IsRing,
            RingInnerRadiusAu = inner,
            RingOuterRadiusAu = outer,
            RingOpacity01 = LightingMath.ClampFinite(RingOpacity01, 0.0, 1.0, 0.0),
        };
    }
}
