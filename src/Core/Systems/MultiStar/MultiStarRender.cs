using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Lighting;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Бюджет представления кратной системы: сколько звёздных источников и сколько солнечных дисков
/// неба разрешено на устройстве. Низкий бюджет — Anbernic H700 / Mali-G31 (LowSpec).
/// </summary>
/// <param name="MaxLightSources">Максимум звёздных источников света в сцене (≥ 1).</param>
/// <param name="MaxSkyDiscs">Максимум дополнительных дисков на небе (0 — не рисовать).</param>
public readonly record struct MultiStarRenderBudget(int MaxLightSources, int MaxSkyDiscs)
{
    /// <summary>Максимум источников света на обычном устройстве.</summary>
    public const int FullLightSources = 4;

    /// <summary>Максимум источников света на LowSpec (H700): главная + самый яркий компаньон.</summary>
    public const int LowSpecLightSources = 2;

    /// <summary>Максимум дополнительных солнечных дисков на небе обычного устройства.</summary>
    public const int FullSkyDiscs = 3;

    /// <summary>Максимум дополнительных дисков на LowSpec.</summary>
    public const int LowSpecSkyDiscs = 1;

    /// <summary>Бюджет обычного устройства.</summary>
    public static MultiStarRenderBudget Full => new(FullLightSources, FullSkyDiscs);

    /// <summary>Бюджет LowSpec (H700).</summary>
    public static MultiStarRenderBudget LowSpec => new(LowSpecLightSources, LowSpecSkyDiscs);

    /// <summary>Бюджет по признаку слабого устройства.</summary>
    /// <param name="lowSpec">Слабое устройство (LowSpec/H700).</param>
    public static MultiStarRenderBudget From(bool lowSpec) => lowSpec ? LowSpec : Full;

    /// <summary>Зажимает значения в допустимые границы (защита от испорченного состояния/сохранения).</summary>
    public MultiStarRenderBudget Clamped() => new(
        Math.Clamp(MaxLightSources, 1, MultiStarGenerator.MaxStars),
        Math.Clamp(MaxSkyDiscs, 0, FullSkyDiscs));
}

/// <summary>Диск звезды на процедурном небе: направление, угловой размер, цвет и относительная яркость.</summary>
/// <remarks>
/// Используется презентацией для юниформ <c>space_sky.gdshader</c>: главная звезда рисуется
/// отдельным 3D-мешем, поэтому диски описывают компаньонов кратной системы.
/// </remarks>
public sealed class MultiStarSkyDisc
{
    /// <summary>Индекс звезды в системе.</summary>
    public int StarIndex { get; set; }

    /// <summary>Буквенный идентификатор (A, B, C, ...).</summary>
    public string StarId { get; set; } = string.Empty;

    /// <summary>Спектральная метка (G2V, K5III, DA, NS, BH).</summary>
    public string SpectralLabel { get; set; } = string.Empty;

    /// <summary>Единичное направление «наблюдатель → звезда» по X (мировая ось).</summary>
    public double DirectionX { get; set; }

    /// <summary>Единичное направление «наблюдатель → звезда» по Y (мировая ось).</summary>
    public double DirectionY { get; set; }

    /// <summary>Единичное направление «наблюдатель → звезда» по Z (мировая ось).</summary>
    public double DirectionZ { get; set; }

    /// <summary>Угловой радиус диска с точки наблюдателя, рад.</summary>
    public double AngularRadiusRadians { get; set; }

    /// <summary>Относительный поток L / d² (в долях солнечной постоянной на 1 AU), с учётом затмений.</summary>
    public double RelativeFlux { get; set; }

    /// <summary>Яркость относительно самой яркой звезды системы, 0..1.</summary>
    public double RelativeBrightness { get; set; }

    /// <summary>Множитель видимости 0..1 (0 — звезда полностью за диском компаньона).</summary>
    public double EclipseFactor { get; set; } = 1.0;

    /// <summary>Цвет излучения packed RGB (0xRRGGBB).</summary>
    public uint ColorRgb { get; set; }

    /// <summary>Является ли звезда самой яркой в системе.</summary>
    public bool IsDominant { get; set; }
}

/// <summary>
/// Мост «кратная система → рендер»: звёздные источники света и диски неба без зависимости от движка.
/// </summary>
/// <remarks>
/// <para>
/// Позиции звёзд берутся из иерархической кеплеровской модели
/// (<see cref="KeplerMechanics.ComputeStarPositionsAu"/>) и переносятся в систему координат
/// главной звезды A: golden-модель системы (<c>StarSystemModel</c>) и меш звезды в сцене стоят в
/// начале координат, поэтому только так свет и небо согласуются с видимой звездой. Внутренняя
/// барицентрическая модель и симуляция при этом не меняются — это чистая презентация.
/// </para>
/// <para>
/// Светимость профиля <see cref="StarLightProfile"/> выводится из радиуса и температуры по тому же
/// закону Стефана — Больцмана, что и в <see cref="MultiStarCatalog"/>, поэтому поток звезды в
/// рендере совпадает с физикой кратной системы (обратные квадраты, затмения — в
/// <see cref="MultiStarLighting"/>).
/// </para>
/// </remarks>
public static class MultiStarRender
{
    private const double MinDistanceAu = 1.0e-12;

    /// <summary>Индекс главной звезды (A) в иерархии кратной системы.</summary>
    public const int PrimaryStarIndex = 0;

    /// <summary>Профиль освещения звезды кратной системы (класс, температура, радиус).</summary>
    /// <param name="star">Звезда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="star"/> равен <see langword="null"/>.</exception>
    public static StarLightProfile ProfileFor(MultiStarStar star)
    {
        ArgumentNullException.ThrowIfNull(star);
        switch (star.Kind)
        {
            case MultiStarStarKind.BlackHole:
                return StarLightProfile.FromSpectralClass(SpectralClass.BlackHole);
            case MultiStarStarKind.NeutronStar:
                return StarLightProfile.FromSpectralClass(SpectralClass.NeutronStar);
            case MultiStarStarKind.WhiteDwarf:
                return StarLightProfile.WhiteDwarf(star.TemperatureK);
        }

        StellarLuminosityClass luminosityClass = star.Kind == MultiStarStarKind.Giant
            ? StellarLuminosityClass.Giant
            : StellarLuminosityClass.MainSequence;
        SpectralClass spectralClass = ToSpectralClass(star.SpectralType);
        return StarLightProfile.FromSpectralClass(spectralClass, luminosityClass) with
        {
            SurfaceTemperatureK = star.TemperatureK,
            RadiusSolar = star.RadiusSolar,
        };
    }

    /// <summary>
    /// Строит до <see cref="MultiStarRenderBudget.MaxLightSources"/> звёздных источников света в
    /// системе координат звезды A: первым всегда идёт главная звезда A (её рисует меш сцены),
    /// затем компаньоны по убыванию светимости.
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="budget">Бюджет представления (LowSpec ограничивает число источников).</param>
    /// <returns>Источники света; пустой список, если ни одна звезда не светит.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public static IReadOnlyList<StarLightSource> BuildLightSources(
        MultiStarSystem system,
        double timeSeconds,
        MultiStarRenderBudget budget)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        MultiStarRenderBudget clamped = budget.Clamped();
        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, timeSeconds);
        MultiStarVec3 anchor = positions.Length > 0 ? positions[0] : MultiStarVec3.Zero;

        // Главная звезда A всегда первая: её рисует 3D-меш сцены, поэтому её свет не должен
        // пропадать из бюджета LowSpec, даже если компаньон ярче (гигант/сверхгигант).
        StarLightSource? primary = null;
        var companions = new List<StarLightSource>(system.Stars.Count);
        var companionLuminosity = new List<double>(system.Stars.Count);
        for (int i = 0; i < system.Stars.Count; i++)
        {
            MultiStarStar star = system.Stars[i];
            if (!star.IsLuminous)
            {
                continue;
            }

            MultiStarVec3 relative = positions[i] - anchor;
            var source = new StarLightSource
            {
                Name = "multistar-" + (string.IsNullOrEmpty(star.Id) ? "?" : star.Id.ToLowerInvariant()),
                Profile = ProfileFor(star),
                PositionAu = new Vector3D(relative.X, relative.Y, relative.Z),
            };
            if (i == PrimaryStarIndex)
            {
                primary = source;
            }
            else
            {
                companions.Add(source);
                companionLuminosity.Add(star.LuminositySolar);
            }
        }

        SortByLuminosity(companions, companionLuminosity);
        int slots = Math.Max(0, clamped.MaxLightSources - (primary is null ? 0 : 1));
        int companionCount = Math.Min(slots, companions.Count);
        var result = new List<StarLightSource>(companionCount + 1);
        if (primary is not null)
        {
            result.Add(primary);
        }

        for (int i = 0; i < companionCount; i++)
        {
            result.Add(companions[i]);
        }

        return result;
    }

    /// <summary>
    /// Строит диски компаньонов на небе (главная звезда A исключена — её рисует 3D-меш) с учётом
    /// затмений и бюджета LowSpec.
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="observerAu">Точка наблюдателя в системе координат звезды A, AU.</param>
    /// <param name="budget">Бюджет представления.</param>
    /// <returns>Диски, упорядоченные по убыванию потока; пустой список для одиночной/невидимой системы.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время или координаты не конечны.</exception>
    public static List<MultiStarSkyDisc> BuildSkyDiscs(
        MultiStarSystem system,
        double timeSeconds,
        MultiStarVec3 observerAu,
        MultiStarRenderBudget budget)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        if (!double.IsFinite(observerAu.X) || !double.IsFinite(observerAu.Y) || !double.IsFinite(observerAu.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(observerAu), observerAu, "Координаты наблюдателя должны быть конечными.");
        }

        var discs = new List<MultiStarSkyDisc>();
        MultiStarRenderBudget clamped = budget.Clamped();
        if (clamped.MaxSkyDiscs <= 0 || system.Stars.Count < 2)
        {
            return discs;
        }

        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, timeSeconds);
        MultiStarVec3 anchor = positions.Length > 0 ? positions[0] : MultiStarVec3.Zero;
        int count = system.Stars.Count;
        var distance = new double[count];
        var direction = new MultiStarVec3[count];
        var angularRadius = new double[count];
        var flux = new double[count];

        for (int i = 0; i < count; i++)
        {
            MultiStarStar star = system.Stars[i];
            MultiStarVec3 delta = (positions[i] - anchor) - observerAu;
            double d = delta.Length;
            distance[i] = d;
            direction[i] = d > MinDistanceAu ? delta * (1.0 / d) : new MultiStarVec3(0.0, 0.0, 1.0);
            double radiusAu = Math.Max(0.0, star.RadiusAu);
            angularRadius[i] = d <= radiusAu && radiusAu > 0.0
                ? Math.PI * 0.5
                : (d > 0.0 ? Math.Asin(Math.Clamp(radiusAu / d, 0.0, 1.0)) : 0.0);
            if (star.IsLuminous)
            {
                double safeDistance = Math.Max(d, 1.0e-6);
                flux[i] = star.LuminositySolar / (safeDistance * safeDistance);
            }
        }

        double dominantFlux = 0.0;
        int dominantIndex = -1;
        for (int i = 0; i < count; i++)
        {
            if (flux[i] > dominantFlux)
            {
                dominantFlux = flux[i];
                dominantIndex = i;
            }
        }

        if (!(dominantFlux > 0.0))
        {
            return discs;
        }

        for (int i = 1; i < count; i++)
        {
            if (!(flux[i] > 0.0) || !(angularRadius[i] > 0.0))
            {
                continue;
            }

            double eclipseFactor = MultiStarLighting.EclipseFactorFromGeometry(i, distance, direction, angularRadius);
            double shadedFlux = flux[i] * eclipseFactor;
            if (!(shadedFlux > 0.0))
            {
                continue;
            }

            MultiStarStar star = system.Stars[i];
            discs.Add(new MultiStarSkyDisc
            {
                StarIndex = i,
                StarId = star.Id,
                SpectralLabel = star.SpectralLabel,
                DirectionX = direction[i].X,
                DirectionY = direction[i].Y,
                DirectionZ = direction[i].Z,
                AngularRadiusRadians = angularRadius[i],
                RelativeFlux = shadedFlux,
                RelativeBrightness = Math.Clamp(shadedFlux / dominantFlux, 0.0, 1.0),
                EclipseFactor = eclipseFactor,
                ColorRgb = star.ColorRgb != 0 || star.TemperatureK <= 0.0
                    ? star.ColorRgb
                    : MultiStarCatalog.TemperatureToRgb(star.TemperatureK),
                IsDominant = i == dominantIndex,
            });
        }

        SortDiscsByFlux(discs);
        if (discs.Count > clamped.MaxSkyDiscs)
        {
            discs.RemoveRange(clamped.MaxSkyDiscs, discs.Count - clamped.MaxSkyDiscs);
        }

        return discs;
    }

    private static SpectralClass ToSpectralClass(MultiStarSpectralType spectralType) => spectralType switch
    {
        MultiStarSpectralType.O => SpectralClass.O,
        MultiStarSpectralType.B => SpectralClass.B,
        MultiStarSpectralType.A => SpectralClass.A,
        MultiStarSpectralType.F => SpectralClass.F,
        MultiStarSpectralType.G => SpectralClass.G,
        MultiStarSpectralType.K => SpectralClass.K,
        MultiStarSpectralType.M => SpectralClass.M,
        MultiStarSpectralType.NeutronStar => SpectralClass.NeutronStar,
        MultiStarSpectralType.BlackHole => SpectralClass.BlackHole,
        _ => SpectralClass.G,
    };

    /// <summary>Устойчивая сортировка «самый яркий первый» (равные светимости сохраняют порядок).</summary>
    private static void SortByLuminosity(List<StarLightSource> sources, List<double> luminosities)
    {
        for (int i = 1; i < sources.Count; i++)
        {
            int j = i;
            while (j > 0 && luminosities[j] > luminosities[j - 1])
            {
                (luminosities[j], luminosities[j - 1]) = (luminosities[j - 1], luminosities[j]);
                (sources[j], sources[j - 1]) = (sources[j - 1], sources[j]);
                j--;
            }
        }
    }

    /// <summary>Устойчивая сортировка дисков по потоку (индекс звезды — тай-брейк).</summary>
    private static void SortDiscsByFlux(List<MultiStarSkyDisc> discs)
    {
        for (int i = 1; i < discs.Count; i++)
        {
            int j = i;
            while (j > 0 && discs[j].RelativeFlux > discs[j - 1].RelativeFlux)
            {
                (discs[j], discs[j - 1]) = (discs[j - 1], discs[j]);
                j--;
            }
        }
    }
}