using System;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>
/// Длительности фаз межзвёздного гиперпрыжка: раскрутка привода, вход в FTL, крейсерский
/// коридор, торможение и вспышка прибытия.
/// </summary>
/// <remarks>
/// <para>
/// Формула длительности детерминирована и зависит только от дистанции и класса привода:
/// <c>cruise = clamp(distance / rate(drive), MinCruiseSeconds, MaxCruiseSeconds)</c>, где
/// <c>rate(drive) = 1000 / 60 · driveMultiplier</c> св. лет в секунду. Для обычного привода
/// (<see cref="JumpTech.Standard"/>) это ровно 60 секунд крейсера на каждые 1000 св. лет;
/// «частичный обман скорости света» ускоряет коридор в 2.5 раза, «взлом физики» — в 50 раз.
/// </para>
/// <para>
/// Крейсер ограничен сверху, чтобы межгалактический маршрут не превращался в многочасовое
/// ожидание: длинный прыжок можно пропустить (см. <see cref="DarkSpace.Core.UI.HyperjumpTimeline"/>).
/// Креативный переход не зависит от дистанции и укладывается в <see cref="CreativeTotalSeconds"/>:
/// мгновенный по правилам мира, но с коротким (~1 с) визуальным коридором.
/// </para>
/// <para>
/// Класс не содержит движковых типов, случайности и системного времени — пригоден для unit-тестов.
/// </para>
/// </remarks>
public readonly record struct HyperjumpDuration
{
    /// <summary>Время крейсерского коридора обычного привода на 1000 св. лет, секунды.</summary>
    public const double NormalSecondsPerThousandLy = 60.0;

    /// <summary>Множитель скорости «частичного обмана скорости света» относительно обычного привода.</summary>
    public const double LightCheatDriveMultiplier = 2.5;

    /// <summary>Множитель скорости «взлома физики» относительно обычного привода.</summary>
    public const double PhysicsHackDriveMultiplier = 50.0;

    /// <summary>Длительность раскрутки привода до входа в FTL (обычный профиль), секунды.</summary>
    public const float NormalSpoolSeconds = 0.8f;

    /// <summary>Длительность разгона до крейсерской скорости (обычный профиль), секунды.</summary>
    public const float NormalAccelSeconds = 1.2f;

    /// <summary>Длительность торможения на выходе из FTL (обычный профиль), секунды.</summary>
    public const float NormalDecelSeconds = 1.6f;

    /// <summary>Длительность вспышки прибытия (обычный профиль), секунды.</summary>
    public const float NormalFlashSeconds = 0.45f;

    /// <summary>Минимальная длительность крейсерского коридора, секунды.</summary>
    public const float MinCruiseSeconds = 0.35f;

    /// <summary>Максимальная длительность крейсерского коридора, секунды (дальше — только пропуск).</summary>
    public const float MaxCruiseSeconds = 150.0f;

    /// <summary>Множитель фаз разгона/торможения для щадящего профиля (<c>PlatformProfile.LowSpec</c>).</summary>
    public const float LowSpecPhaseScale = 0.6f;

    /// <summary>Раскрутка привода креативного перехода, секунды.</summary>
    public const float CreativeSpoolSeconds = 0.12f;

    /// <summary>Разгон креативного перехода, секунды.</summary>
    public const float CreativeAccelSeconds = 0.18f;

    /// <summary>Крейсер креативного перехода, секунды.</summary>
    public const float CreativeCruiseSeconds = 0.35f;

    /// <summary>Торможение креативного перехода, секунды.</summary>
    public const float CreativeDecelSeconds = 0.25f;

    /// <summary>Вспышка прибытия креативного перехода, секунды.</summary>
    public const float CreativeFlashSeconds = 0.1f;

    /// <summary>Полная длительность визуального креативного перехода, секунды.</summary>
    public const float CreativeTotalSeconds = CreativeSpoolSeconds + CreativeAccelSeconds + CreativeCruiseSeconds
        + CreativeDecelSeconds + CreativeFlashSeconds;

    /// <summary>Доля дистанции, покрываемая разгоном до входа в крейсерский коридор.</summary>
    public const double AccelDistanceFraction = 0.02;

    /// <summary>Доля дистанции, после которой начинается торможение.</summary>
    public const double DecelDistanceFraction = 0.98;

    /// <summary>Дистанция прыжка, св. лет (0 для неизвестной/нулевой дистанции).</summary>
    public double DistanceLy { get; init; }

    /// <summary>Класс привода, задающий скорость крейсерского коридора.</summary>
    public JumpTech Drive { get; init; }

    /// <summary>Креативный переход: дистанция не влияет на длительность.</summary>
    public bool Creative { get; init; }

    /// <summary>Щадящий профиль: короче фазы разгона/торможения.</summary>
    public bool LowSpec { get; init; }

    /// <summary>Раскрутка привода, секунды.</summary>
    public float SpoolSeconds { get; init; }

    /// <summary>Разгон до FTL, секунды.</summary>
    public float AccelSeconds { get; init; }

    /// <summary>Крейсерский коридор, секунды.</summary>
    public float CruiseSeconds { get; init; }

    /// <summary>Торможение, секунды.</summary>
    public float DecelSeconds { get; init; }

    /// <summary>Вспышка прибытия, секунды.</summary>
    public float FlashSeconds { get; init; }

    /// <summary>Полная длительность перехода, секунды.</summary>
    public float TotalSeconds => SpoolSeconds + AccelSeconds + CruiseSeconds + DecelSeconds + FlashSeconds;

    /// <summary>Крейсерская скорость коридора, св. лет в секунду (с учётом зажима длительности).</summary>
    public double CruiseLyPerSecond => CruiseSeconds > 0.0f
        ? (DistanceLy * (DecelDistanceFraction - AccelDistanceFraction)) / CruiseSeconds
        : 0.0;

    /// <summary>Средняя скорость перехода с учётом фаз, св. лет в секунду.</summary>
    public double AverageLyPerSecond => TotalSeconds > 0.0f ? DistanceLy / TotalSeconds : 0.0;

    /// <summary>Множитель скорости привода относительно обычного (для FTL-рамки и тестов).</summary>
    public double DriveSpeedMultiplier => DriveMultiplier(Drive);

    /// <summary>Проверяет, что все фазы конечны, неотрицательны, а полная длительность положительна.</summary>
    public bool IsValid
        => float.IsFinite(SpoolSeconds) && float.IsFinite(AccelSeconds) && float.IsFinite(CruiseSeconds)
            && float.IsFinite(DecelSeconds) && float.IsFinite(FlashSeconds)
            && SpoolSeconds >= 0.0f && AccelSeconds >= 0.0f && CruiseSeconds >= 0.0f
            && DecelSeconds >= 0.0f && FlashSeconds >= 0.0f
            && TotalSeconds > 0.0f
            && double.IsFinite(DistanceLy) && DistanceLy >= 0.0;

    /// <summary>Скорость крейсерского коридора для класса привода, св. лет в секунду.</summary>
    /// <param name="drive">Класс привода; неизвестные значения трактуются как обычный привод.</param>
    /// <returns>Скорость в св. годах за секунду игрового времени.</returns>
    public static double RateLyPerSecond(JumpTech drive)
        => (1000.0 / NormalSecondsPerThousandLy) * DriveMultiplier(drive);

    /// <summary>Множитель скорости привода относительно обычного.</summary>
    /// <param name="drive">Класс привода; неизвестные значения трактуются как обычный привод.</param>
    /// <returns>Множитель 1, 2.5 или 50.</returns>
    public static double DriveMultiplier(JumpTech drive) => drive switch
    {
        JumpTech.PartialLightCheat => LightCheatDriveMultiplier,
        JumpTech.PhysicsHack => PhysicsHackDriveMultiplier,
        _ => 1.0,
    };

    /// <summary>
    /// Строит длительности перехода для дистанции и привода: обычный профиль — минута крейсера
    /// на 1000 св. лет, креативный — фиксированные ~1 с независимо от дистанции.
    /// </summary>
    /// <param name="distanceLy">Дистанция прыжка в св. годах; NaN/∞/отрицательные значения считаются нулём.</param>
    /// <param name="drive">Класс привода (ступень апгрейда дальности/скорости).</param>
    /// <param name="creative">Креативный/песочный переход: короткий фиксированный коридор.</param>
    /// <param name="lowSpec">Щадящий профиль: короче фазы разгона и торможения.</param>
    /// <returns>Санитизированные длительности фаз.</returns>
    public static HyperjumpDuration For(double distanceLy, JumpTech drive, bool creative, bool lowSpec = false)
    {
        double distance = double.IsFinite(distanceLy) && distanceLy > 0.0 ? distanceLy : 0.0;
        if (creative)
        {
            return new HyperjumpDuration
            {
                DistanceLy = distance,
                Drive = drive,
                Creative = true,
                LowSpec = lowSpec,
                SpoolSeconds = CreativeSpoolSeconds,
                AccelSeconds = CreativeAccelSeconds,
                CruiseSeconds = CreativeCruiseSeconds,
                DecelSeconds = CreativeDecelSeconds,
                FlashSeconds = CreativeFlashSeconds,
            };
        }

        float phaseScale = lowSpec ? LowSpecPhaseScale : 1.0f;
        double rawCruise = distance / RateLyPerSecond(drive);
        float cruise = distance > 0.0
            ? (float)Math.Clamp(rawCruise, MinCruiseSeconds, MaxCruiseSeconds)
            : MinCruiseSeconds;
        return new HyperjumpDuration
        {
            DistanceLy = distance,
            Drive = drive,
            Creative = false,
            LowSpec = lowSpec,
            SpoolSeconds = NormalSpoolSeconds * phaseScale,
            AccelSeconds = NormalAccelSeconds * phaseScale,
            CruiseSeconds = cruise,
            DecelSeconds = NormalDecelSeconds * phaseScale,
            FlashSeconds = NormalFlashSeconds * phaseScale,
        };
    }

    /// <summary>Приводит длительности к безопасному виду: NaN/∞ заменяются профилем, отрицательные — нулём.</summary>
    /// <param name="value">Исходные длительности.</param>
    /// <returns>Копия, у которой полная длительность положительна, а все фазы конечны.</returns>
    public static HyperjumpDuration Sanitize(HyperjumpDuration value)
    {
        double distance = double.IsFinite(value.DistanceLy) && value.DistanceLy > 0.0 ? value.DistanceLy : 0.0;
        float spool = SanitizePhase(value.SpoolSeconds, NormalSpoolSeconds);
        float accel = SanitizePhase(value.AccelSeconds, NormalAccelSeconds);
        float cruise = SanitizePhase(value.CruiseSeconds, MinCruiseSeconds);
        float decel = SanitizePhase(value.DecelSeconds, NormalDecelSeconds);
        float flash = SanitizePhase(value.FlashSeconds, NormalFlashSeconds);
        if (spool + accel + cruise + decel + flash <= 0.0f)
        {
            spool = CreativeSpoolSeconds;
            accel = CreativeAccelSeconds;
            cruise = CreativeCruiseSeconds;
            decel = CreativeDecelSeconds;
            flash = CreativeFlashSeconds;
        }

        return new HyperjumpDuration
        {
            DistanceLy = distance,
            Drive = value.Drive,
            Creative = value.Creative,
            LowSpec = value.LowSpec,
            SpoolSeconds = spool,
            AccelSeconds = accel,
            CruiseSeconds = cruise,
            DecelSeconds = decel,
            FlashSeconds = flash,
        };
    }

    private static float SanitizePhase(float value, float fallback)
        => float.IsFinite(value) ? MathF.Max(value, 0.0f) : fallback;
}