namespace DarkSpace.Core.Exotic;

/// <summary>
/// Цветовые и визуальные подсказки-данные для будущего рендера экзотического объекта.
/// </summary>
/// <remarks>
/// Модуль не зависит от движка и шейдеров: здесь только детерминированные числа и цвета,
/// которые слой представления сможет передать в шейдеры (аккреционный диск, лучи, линзирование).
/// </remarks>
/// <param name="PrimaryColor">Основной цвет объекта (поверхность/силуэт).</param>
/// <param name="AccentColor">Акцентный цвет (диск, корона, атмосферные полосы).</param>
/// <param name="BeamColor">Цвет лучей/импульсов компактных объектов.</param>
/// <param name="GlowScale">Множитель свечения/ореола (1 — базовый).</param>
/// <param name="LensingStrength">Сила гравитационного линзирования 0..1 (0 — без линзирования).</param>
/// <param name="DiskTiltDegrees">Наклон аккреционного диска к плоскости эклиптики, градусы.</param>
public readonly record struct ExoticVisualHints(
    ExoticColor PrimaryColor,
    ExoticColor AccentColor,
    ExoticColor BeamColor,
    double GlowScale,
    double LensingStrength,
    double DiskTiltDegrees)
{
    /// <summary>Нейтральные визуальные подсказки по умолчанию.</summary>
    public static ExoticVisualHints Default => new(
        ExoticColor.Black,
        new ExoticColor(120, 140, 180),
        new ExoticColor(180, 210, 255),
        1.0,
        0.0,
        0.0);
}
