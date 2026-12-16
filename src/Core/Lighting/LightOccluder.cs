using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Простой сферический окклюдер для затмений: планета, луна или диск, перекрывающий свет звезды.
/// </summary>
/// <remarks>
/// Непрозрачность задаётся <see cref="Transparency01"/>: 0 — полностью непрозрачное тело (полное
/// затмение при совпадении дисков), 1 — полностью прозрачное. Покрытие диска звезды считается
/// как площадь пересечения двух кругов в угловой проекции (см. <c>CosmicLightingModel.DiscOverlapFraction</c>).
/// </remarks>
public sealed record LightOccluder
{
    /// <summary>Максимальный допустимый радиус окклюдера, AU.</summary>
    public const double MaxRadiusAu = 100_000.0;

    /// <summary>Имя окклюдера (для отладки).</summary>
    public string Name { get; init; } = "occluder";

    /// <summary>Положение центра окклюдера в системе координат сцены, AU.</summary>
    public Vector3D PositionAu { get; init; }

    /// <summary>Радиус окклюдера, AU.</summary>
    public double RadiusAu { get; init; }

    /// <summary>Прозрачность 0..1 (0 — непрозрачный, 1 — не заслоняет свет).</summary>
    public double Transparency01 { get; init; }

    /// <summary>Возвращает копию с конечными и допустимыми значениями полей.</summary>
    public LightOccluder Clamped()
    {
        return new LightOccluder
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "occluder" : Name.Trim(),
            PositionAu = LightingMath.IsFinite(PositionAu) ? PositionAu : Vector3D.Zero,
            RadiusAu = LightingMath.ClampFinite(RadiusAu, 0.0, MaxRadiusAu, 0.0),
            Transparency01 = LightingMath.ClampFinite(Transparency01, 0.0, 1.0, 0.0),
        };
    }
}
