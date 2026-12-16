using System.Text.Json.Serialization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Lighting;

/// <summary>Звезда как источник света в сцене: профиль и положение в инерциальной системе, AU.</summary>
public sealed record StarLightSource
{
    /// <summary>Имя источника (для отладки и вкладов; не пустое).</summary>
    public string Name { get; init; } = "star";

    /// <summary>Профиль звезды (температура, радиус, спектр, активность).</summary>
    [JsonRequired]
    public StarLightProfile Profile { get; init; } = StarLightProfile.Sun;

    /// <summary>Положение центра звезды в системе координат сцены, AU.</summary>
    public Vector3D PositionAu { get; init; }

    /// <summary>Истина, если профиль способен излучать свет (ненулевые светимость и температура).</summary>
    [JsonIgnore]
    public bool IsEmitting => Profile is not null && Profile.LuminositySolar > 0.0 && Profile.SurfaceTemperatureK > 0.0;

    /// <summary>Возвращает копию с нормализованными полями.</summary>
    public StarLightSource Clamped()
    {
        return new StarLightSource
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "star" : Name.Trim(),
            Profile = (Profile ?? StarLightProfile.Sun).Clamped(),
            PositionAu = LightingMath.IsFinite(PositionAu) ? PositionAu : Vector3D.Zero,
        };
    }
}
