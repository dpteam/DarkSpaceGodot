using System;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Ambient-пол читаемости космического полёта: поднимает слишком тёмный фоновый свет до
/// минимальной яркости, сохраняя оттенок. Нужен поверхностям, которые освещает сам движок
/// (корпус корабля, станция, астероиды): их материалы — обычные spatial-шейдеры, а планеты
/// рисуются собственными шейдерами с уже посчитанным <c>sun_direction</c> и <c>ambient</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Зачем пол.</b> Физически честный deep-space ambient (<see cref="LightingContext.DeepSpaceAmbient"/>,
/// яркость ≈ 0.09) в Filmic-тонмаппинге превращает ночную сторону корабля и станции в чёрный
/// силуэт: детали не читаются, хотя планета и звёзды светятся. Пол оставляет физику света звезды
/// как есть (диффуз от источника не меняется), но задаёт минимальную фоновую подсветку — так же,
/// как PS1-эпоха рисовала «ambient term» материала.
/// </para>
/// <para>
/// <b>Детерминизм.</b> Функция чистая: тот же вход — тот же выход. Ни сидов, ни времени, ни
/// состояния; пригодна для проверки unit-тестами без движка (AGENT.md §3).
/// </para>
/// <para>
/// <b>Бесшовный мир (AGENT.md §3.2).</b> Это правило представления космоса в общей сцене: оно не
/// создаёт сцен/загрузок и одинаково работает в любой полосе масштаба (O/P), куда бы ни пришёл
/// корабль.
/// </para>
/// </remarks>
public static class SpaceAmbientFloor
{
    /// <summary>
    /// Минимальная яркость (BT.709 luminance) фонового света космического полёта: ниже неё
    /// ночная сторона корпуса не читается после Filmic-тонмаппинга и квантования PS1-палитры.
    /// </summary>
    public const double MinReadableLuminance = 0.30;

    /// <summary>
    /// Предел усиления цвета: насыщенный оттенок (например, багровая туманность) не должен
    /// разгоняться в пересвет только ради яркости.
    /// </summary>
    public const double MaxGain = 4.0;

    /// <summary>
    /// Поднимает ambient до читаемой яркости, сохраняя оттенок; уже яркий свет не трогает.
    /// </summary>
    /// <param name="ambient">Фоновый свет плана освещения (линейный RGB, обычно 0..1).</param>
    /// <returns>
    /// Тот же оттенок с яркостью не ниже <see cref="MinReadableLuminance"/> (в пределах
    /// <see cref="MaxGain"/> и клампа каналов в 0..1); для нулевого/нефинитного входа —
    /// нейтральный серый пол.
    /// </returns>
    public static LightingRgb Apply(LightingRgb ambient)
    {
        LightingRgb safe = ambient.Sanitized();
        double luminance = safe.Luminance;
        if (!double.IsFinite(luminance) || !(luminance > LightingMath.Epsilon))
        {
            // Цвета нет (чёрная дыра/пустой контекст): нейтральный пол, иначе сцена станет чёрной.
            return new LightingRgb(MinReadableLuminance, MinReadableLuminance, MinReadableLuminance);
        }

        if (luminance >= MinReadableLuminance)
        {
            return safe.Clamped01();
        }

        double gain = Math.Min(MinReadableLuminance / luminance, MaxGain);
        return (safe * gain).Clamped01();
    }
}