using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Lighting;

/// <summary>Тип лампы/источника внутри интерьера (корабль, станция, отсек), для группового масштаба.</summary>
public enum InteriorLightKind
{
    /// <summary>Общий свет отсека (потолочные/настенные лампы).</summary>
    Cabin,

    /// <summary>Экраны и консоли (постоянное техногенное свечение).</summary>
    Console,

    /// <summary>Реактор/двигатель как источник света (эмиссия).</summary>
    Reactor,

    /// <summary>Шлюз/док-фонарь (ярче при стыковке).</summary>
    Airlock,

    /// <summary>Свет из иллюминатора/фонаря (внешнее светило, прошедшее через стекло).</summary>
    Window,

    /// <summary>Прочая эмиссия (аварийные огни, индикаторы, разломы).</summary>
    Emissive,
}

/// <summary>
/// Локальная лампа интерьера как данные: имя, тип, цвет и презентационная энергия (0..4).
/// </summary>
/// <remarks>
/// Ядро не создаёт узлов света: слой представления держит <c>OmniLight3D</c> и умножает их базовую
/// энергию на коэффициенты <see cref="InteriorLightingPlan.ScaleFor"/>.
/// </remarks>
public readonly record struct InteriorLightSource
{
    /// <summary>Явный конструктор без параметров нужен для инициализаторов свойств readonly record struct.</summary>
    public InteriorLightSource()
    {
    }

    /// <summary>Имя лампы (для отладки/журнала).</summary>
    public string Name { get; init; } = "lamp";

    /// <summary>Тип лампы.</summary>
    public InteriorLightKind Kind { get; init; } = InteriorLightKind.Cabin;

    /// <summary>Линейный цвет лампы.</summary>
    public LightingRgb Color { get; init; } = LightingRgb.White;

    /// <summary>Презентационная энергия лампы (0..4, как <c>LightEnergy</c> у OmniLight3D).</summary>
    public double Energy { get; init; }
}

/// <summary>
/// План освещения интерьера в единой модели космического освещения: ambient и свет из окон
/// считаются из той же выборки, что орбита и поверхность, а лампы отсеков масштабируются по
/// фазе суток/затмению/стыковке.
/// </summary>
/// <remarks>
/// <para>
/// Вход — <see cref="RenderPlanetLighting"/> точки снаружи (звезда, затмение, сумерки, фаза) и
/// бюджет качества. Выход — презентационные коэффициенты, а не физические яркости: слой
/// представления уже откалиброван (палитра интерьера, тонмаппинг), поэтому план задаёт
/// <b>относительные</b> величины (tint/weight/scale/energy), чтобы не переписывать авторский свет.
/// </para>
/// <para>
/// Правила: днём в иллюминатор светит ярче (энергия окна и ambient выше), ночью/в затмении окно
/// гаснет, а лампы отсека слегка «добирают» читаемость; в доке добавляется тёплый свет станции.
/// LowSpec-тир не добавляет отдельный <c>OmniLight3D</c> для окна (только ambient), упрощает
/// сумеречный оттенок и обновляет униформы через кадр.
/// </para>
/// <para>Класс детерминирован: нет ГПСЧ, дат и культуры; одинаковый вход даёт одинаковый план.</para>
/// </remarks>
public sealed record InteriorLightingPlan
{
    /// <summary>Минимальная энергия света из окна (тёмная сторона/глубокий космос).</summary>
    public const double MinWindowEnergy = 0.12;

    /// <summary>Максимальная энергия света из окна (яркая звезда вблизи).</summary>
    public const double MaxWindowEnergy = 2.40;

    /// <summary>Прибавка к энергии окна на единицу относительной освещённости звезды.</summary>
    public const double WindowEnergyPerStar = 1.55;

    /// <summary>Прибавка к энергии окна в доке (тёплый свет станции).</summary>
    public const double DockWindowBonus = 0.45;

    /// <summary>Тёплый цвет света станции в доке (линейный, как цвет фонарей дока).</summary>
    public static LightingRgb StationGlowColor { get; } = new(1.0, 0.72, 0.42);

    /// <summary>Минимальный вес полосы tint ambient (ночью интерьер почти не тонируется).</summary>
    public const double MinAmbientTintWeight = 0.08;

    /// <summary>Максимальный вес полосы tint ambient (яркий день/док).</summary>
    public const double MaxAmbientTintWeight = 0.40;

    /// <summary>Показатель сжатия относительной освещённости звёзд для «дневного» фактора.</summary>
    public const double StarlightExponent = 0.25;

    /// <summary>Потолок фактора дневного света (звезда вблизи не «выжигает» интерьер).</summary>
    public const double MaxStarlight = 1.50;

    /// <summary>Бюджет, по которому построен план.</summary>
    public LightingRenderBudget Budget { get; init; } = LightingRenderBudget.Default;

    /// <summary>Нормированный цвет, к которому подмешивается ambient интерьера.</summary>
    public LightingRgb AmbientTint { get; init; } = LightingContext.DeepSpaceAmbient.Normalized();

    /// <summary>Вес подмешивания <see cref="AmbientTint"/> к авторскому ambient (0..<see cref="MaxAmbientTintWeight"/>).</summary>
    public double AmbientTintWeight01 { get; init; } = MinAmbientTintWeight;

    /// <summary>Множитель яркости авторского ambient интерьера (0.62..1.20).</summary>
    public double AmbientScale01 { get; init; } = 1.0;

    /// <summary>Нормированный цвет света из окна (звезда или свет станции в доке).</summary>
    public LightingRgb WindowColor { get; init; } = LightingRgb.White;

    /// <summary>Энергия <c>OmniLight3D</c> из окна (0.12..2.40).</summary>
    public double WindowEnergy { get; init; } = MinWindowEnergy;

    /// <summary>Яркость диска светила за окном (0.12..1.0) для unshaded-материалов.</summary>
    public double WindowGlow01 { get; init; } = 0.12;

    /// <summary>Фактор света станции в доке (1 — стыковка, 0 — космос).</summary>
    public double DockGlow01 { get; init; }

    /// <summary>Множитель ламп отсеков (ночью чуть ярче, чтобы коридоры читались).</summary>
    public double CabinScale01 { get; init; } = 1.0;

    /// <summary>Множитель экранов/консолей (техногенное свечение почти постоянно).</summary>
    public double ConsoleScale01 { get; init; } = 1.0;

    /// <summary>Множитель эмиссии реактора/аварийных огней.</summary>
    public double EmissiveScale01 { get; init; } = 1.0;

    /// <summary>Множитель шлюза/док-фонаря (ярче в доке).</summary>
    public double AirlockScale01 { get; init; } = 1.0;

    /// <summary>Разрешён ли отдельный источник света из окна (на LowSpec — нет, только ambient).</summary>
    public bool WindowLightEnabled { get; init; } = true;

    /// <summary>Период обновления юниформ интерьера в кадрах (1 — каждый кадр, 2 — через кадр).</summary>
    public int UpdatePeriodFrames { get; init; } = LightingRenderBudget.MinUniformUpdatePeriod;

    /// <summary>Сколько локальных ламп описано во входе плана.</summary>
    public int LocalLightCount { get; init; }

    /// <summary>Суммарная презентационная энергия описанных ламп.</summary>
    public double LocalLightEnergy { get; init; }

    /// <summary>Нормированный цвет локальных ламп интерьера (нулевой, если ламп нет).</summary>
    public LightingRgb LocalLightColor { get; init; } = LightingRgb.Zero;

    /// <summary>Фактор дня снаружи 0..1 (0 — ночь, 1 — день).</summary>
    public double DayFactor01 { get; init; }

    /// <summary>Фактор сумерек снаружи 0..1.</summary>
    public double Twilight01 { get; init; }

    /// <summary>Видимость главного светила 0..1 (затмения/окклюзия).</summary>
    public double EclipseVisibility01 { get; init; }

    /// <summary>Фаза суток снаружи.</summary>
    public DayPhase Phase { get; init; } = DayPhase.Night;

    /// <summary>Есть ли свет из окна (энергия выше минимальной).</summary>
    public bool HasWindowLight => WindowEnergy > MinWindowEnergy + LightingMath.Epsilon;

    /// <summary>Светит ли внешнее светило (не затмение и не чёрная дыра).</summary>
    public bool HasOutsideLight => EclipseVisibility01 > LightingMath.Epsilon && WindowGlow01 > 0.12 + LightingMath.Epsilon;

    /// <summary>
    /// Множитель энергии лампы по её типу: отсек/консоль/эмиссия/шлюз.
    /// </summary>
    /// <param name="kind">Тип лампы.</param>
    public double ScaleFor(InteriorLightKind kind) => kind switch
    {
        InteriorLightKind.Cabin => CabinScale01,
        InteriorLightKind.Console => ConsoleScale01,
        InteriorLightKind.Reactor or InteriorLightKind.Emissive => EmissiveScale01,
        InteriorLightKind.Airlock => AirlockScale01,
        _ => 1.0,
    };

    /// <summary>
    /// Строит план интерьера по плану освещения точки снаружи (звезда/затмение/сумерки) и бюджету.
    /// </summary>
    /// <param name="outside">План освещения точки снаружи (обычно <see cref="RenderLightPlan.ForPlanet"/> у корабля/станции).</param>
    /// <param name="budget">Бюджет качества рендера.</param>
    /// <param name="docked">Корабль в доке станции (добавляет тёплый свет станции).</param>
    /// <param name="localLights">Лампы интерьера (необязательно; только сводка для журнала/QA).</param>
    public static InteriorLightingPlan From(
        RenderPlanetLighting outside,
        LightingRenderBudget budget,
        bool docked = false,
        IReadOnlyList<InteriorLightSource>? localLights = null)
    {
        RenderStarLight? star = outside.Primary;
        LightingRgb starColor = star is { } primary ? primary.Color.Normalized() : LightingRgb.Zero;
        double visibility = star is { } visible ? LightingMath.ClampFinite(visible.Visibility01, 0.0, 1.0, 0.0) : 0.0;
        double relative = star is { } bright ? bright.RelativeIntensity : 0.0;
        double starlight = Starlight(relative, visibility);
        double twilight = LightingMath.ClampFinite(outside.Twilight01, 0.0, 1.0, 0.0);
        if (budget.SimplifiedTerminator)
        {
            // LowSpec: широкий терминатор за окном — мягкий оттенок без тонкой подстройки заката.
            twilight *= 0.75;
        }

        LightingRgb deepSpace = LightingContext.DeepSpaceAmbient.Normalized();
        LightingRgb sunset = outside.SunsetColor.Sanitized();
        sunset = sunset.MaxChannel > LightingMath.Epsilon ? sunset.Normalized() : AtmosphericLighting.SunsetSkyTint;
        LightingRgb window = starColor.MaxChannel > LightingMath.Epsilon
            ? LightingRgb.Lerp(starColor, sunset, 0.45 * twilight).Normalized()
            : deepSpace;

        double windowEnergy = LightingMath.ClampFinite(
            MinWindowEnergy + (WindowEnergyPerStar * starlight),
            MinWindowEnergy,
            MaxWindowEnergy,
            MinWindowEnergy);
        double dock = docked ? 1.0 : 0.0;
        if (docked)
        {
            window = LightingRgb.Lerp(window, StationGlowColor.Normalized(), 0.55).Normalized();
            windowEnergy = LightingMath.ClampFinite(
                windowEnergy + DockWindowBonus,
                MinWindowEnergy,
                MaxWindowEnergy,
                MinWindowEnergy);
        }

        double glow = LightingMath.ClampFinite(0.18 + (0.82 * starlight), 0.12, 1.0, 0.12);
        double tintWeight = AmbientTintWeight(starlight, dock, budget);
        double ambientScale = LightingMath.ClampFinite(
            0.76 + (0.26 * starlight) + (0.14 * dock),
            0.62,
            1.20,
            1.0);
        double nightCompensation = 1.0 - Math.Clamp(starlight, 0.0, 1.0);
        double cabin = LightingMath.ClampFinite(1.0 + (0.16 * nightCompensation), 1.0, 1.16, 1.0);
        double console = LightingMath.ClampFinite(0.94 + (0.08 * nightCompensation), 0.94, 1.02, 1.0);
        double emissive = LightingMath.ClampFinite(0.95 + (0.10 * nightCompensation), 0.95, 1.05, 1.0);
        double airlock = docked ? 1.15 : 1.0;
        LightingRgb ambientTint = LightingRgb.Lerp(deepSpace, window, 0.45).Normalized();
        if (ambientTint.MaxChannel <= LightingMath.Epsilon)
        {
            ambientTint = deepSpace;
        }

        SummarizeLocals(localLights, out int localCount, out double localEnergy, out LightingRgb localColor);

        return new InteriorLightingPlan
        {
            Budget = budget,
            AmbientTint = ambientTint,
            AmbientTintWeight01 = tintWeight,
            AmbientScale01 = ambientScale,
            WindowColor = window,
            WindowEnergy = windowEnergy,
            WindowGlow01 = glow,
            DockGlow01 = dock,
            CabinScale01 = cabin,
            ConsoleScale01 = console,
            EmissiveScale01 = emissive,
            AirlockScale01 = airlock,
            WindowLightEnabled = budget.Tier >= LightingRenderTier.Medium,
            UpdatePeriodFrames = Math.Clamp(
                budget.UniformUpdatePeriod,
                LightingRenderBudget.MinUniformUpdatePeriod,
                LightingRenderBudget.MaxUniformUpdatePeriod),
            LocalLightCount = localCount,
            LocalLightEnergy = localEnergy,
            LocalLightColor = localColor,
            DayFactor01 = LightingMath.ClampFinite(outside.DayFactor01, 0.0, 1.0, 0.0),
            Twilight01 = twilight,
            EclipseVisibility01 = visibility,
            Phase = outside.Phase,
        };
    }

    /// <summary>Компактное описание плана интерьера для журнала/QA (без культуры).</summary>
    public string Describe()
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"интерьер: окно E {WindowEnergy:0.00} (tint {AmbientTintWeight01:0.00}, "
            + $"ambient x{AmbientScale01:0.00}), док {DockGlow01:0.00}, день {DayFactor01:0.00}, "
            + $"сумерки {Twilight01:0.00}, затмение {EclipseVisibility01:0.00}, "
            + $"лампы {LocalLightCount} (E {LocalLightEnergy:0.00}), обновление 1/{UpdatePeriodFrames}, "
            + $"{Budget.Describe()}");
    }

    private static double Starlight(double relativeIntensity, double visibility)
    {
        double relative = LightingMath.ClampFinite(relativeIntensity, 0.0, 1.0e9, 0.0);
        if (!(relative > 0.0) || !(visibility > 0.0))
        {
            return 0.0;
        }

        double compressed = Math.Pow(relative, StarlightExponent);
        return LightingMath.ClampFinite(visibility * compressed, 0.0, MaxStarlight, 0.0);
    }

    private static double AmbientTintWeight(double starlight, double dock, LightingRenderBudget budget)
    {
        double weight = 0.10 + (0.20 * starlight) + (0.12 * dock);
        if (budget.Tier == LightingRenderTier.Low)
        {
            // Слабые устройства: меньше ручной цветокоррекции ambient, проще и дешевле.
            weight *= 0.75;
        }

        return LightingMath.ClampFinite(weight, MinAmbientTintWeight, MaxAmbientTintWeight, MinAmbientTintWeight);
    }

    private static void SummarizeLocals(
        IReadOnlyList<InteriorLightSource>? localLights,
        out int count,
        out double energy,
        out LightingRgb color)
    {
        count = 0;
        energy = 0.0;
        LightingRgb sum = LightingRgb.Zero;
        if (localLights is null || localLights.Count == 0)
        {
            color = LightingRgb.Zero;
            return;
        }

        for (int i = 0; i < localLights.Count; i++)
        {
            InteriorLightSource light = localLights[i];
            double lamp = LightingMath.ClampFinite(light.Energy, 0.0, 4.0, 0.0);
            if (!(lamp > 0.0) || !Enum.IsDefined(typeof(InteriorLightKind), light.Kind))
            {
                continue;
            }

            count++;
            energy += lamp;
            sum += light.Color.Sanitized().Clamped01() * lamp;
        }

        color = sum.MaxChannel > LightingMath.Epsilon ? sum.Normalized() : LightingRgb.Zero;
    }
}