using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Atmosphere.Storms;

/// <summary>Укрытие от грозы: открытая площадка, кабина корабля, навес, пещера или глубина базы.</summary>
/// <remarks>
/// Укрытие — это множитель риска для презентации/геймплея, а не состояние симуляции.
/// Значения стабильны: они входят в строки HUD и расчёты урона на поверхности.
/// </remarks>
public enum StormShelterKind
{
    /// <summary>Открытая площадка/скафандр: ветер, дождь и разряды достают полностью.</summary>
    Exposed = 0,

    /// <summary>Кабина корабля: корпус и остекление снимают часть электрического риска.</summary>
    Cockpit = 1,

    /// <summary>Навес/ангар посадочной площадки: защищает от прямого удара и осадков.</summary>
    Canopy = 2,

    /// <summary>Скальное укрытие/пещера: почти не пропускает ветер и разряды.</summary>
    Cave = 3,

    /// <summary>Глубина базы/станции: гроза снаружи, внутри безопасно.</summary>
    Deep = 4,
}

/// <summary>Уровень предупреждения о грозе для HUD/озвучки (по возрастанию).</summary>
public enum StormWarningLevel
{
    /// <summary>Грозы нет или она далеко и не влияет.</summary>
    None = 0,

    /// <summary>Есть гроза, но риск низкий: просто сведения о погоде.</summary>
    Advisory = 1,

    /// <summary>Погода заметно мешает: низкая видимость или болтанка.</summary>
    Caution = 2,

    /// <summary>Опасно: разряды у площадки, сильная турбулентность, отказ от посадки.</summary>
    Warning = 3,

    /// <summary>Критично: попадание разряда или риск выше предельного.</summary>
    Emergency = 4,
}

/// <summary>Условия, в которых считается воздействие грозы на корабль или пешехода.</summary>
/// <param name="AltitudeMeters">Высота над площадкой, метры сцены (0 — земля).</param>
/// <param name="AirspeedMps">Воздушная/путевая скорость, м/с (влияет на болтанку).</param>
/// <param name="HeadingRad">Курс, радианы (0 — вперёд по −Z): для бокового ветра при посадке.</param>
/// <param name="Landed">Корабль стоит на площадке (риск посадки почти не важен).</param>
/// <param name="Shelter">Укрытие (кабина/навес/пещера/глубина базы).</param>
/// <param name="HullShielding01">Электрическая защита корпуса [0, 1] (1 — полностью экранирован).</param>
/// <param name="VisibilityBaseline01">Базовая видимость без грозы [0, 1] (ночь/дымка биома).</param>
public readonly record struct StormHazardContext(
    double AltitudeMeters = 0.0,
    double AirspeedMps = 0.0,
    double HeadingRad = 0.0,
    bool Landed = false,
    StormShelterKind Shelter = StormShelterKind.Exposed,
    double HullShielding01 = 0.0,
    double VisibilityBaseline01 = 1.0);

/// <summary>Результат одного разряда для корабля: урон корпусу, ослепление и толчок.</summary>
/// <param name="Damage01">Потеря целостности корпуса за удар [0, 1].</param>
/// <param name="Dazzle01">Ослепление вспышкой [0, 1] (для затемнения экрана/прищура).</param>
/// <param name="Shock01">Толчок/встряска от удара [0, 1].</param>
/// <param name="HitsHull">Дошёл ли разряд до корабля (только удары в землю рядом).</param>
/// <param name="Danger01">Эффективная опасность с учётом укрытия и экранирования [0, 1].</param>
public readonly record struct StormStrikeImpact(
    double Damage01,
    double Dazzle01,
    double Shock01,
    bool HitsHull,
    double Danger01);

/// <summary>
/// Полное воздействие грозы в конкретный момент: видимость, турбулентность, ослепление, урон,
/// риск посадки и уровень предупреждения. Только данные, без Godot и состояния мира.
/// </summary>
public readonly record struct StormHazardSample
{
    /// <summary>Пустое воздействие: грозы нет, видимость полная.</summary>
    public static StormHazardSample None { get; } = new()
    {
        IsActive = false,
        Visibility01 = 1.0,
        Warning = StormWarningLevel.None,
    };

    /// <summary>Есть ли активная гроза на участке.</summary>
    public bool IsActive { get; init; }

    /// <summary>Находится ли корабль внутри облачного слоя грозы.</summary>
    public bool InCloudLayer { get; init; }

    /// <summary>Доля открытого воздействия [0, 1] (1 — без укрытия).</summary>
    public double Exposure01 { get; init; }

    /// <summary>Эффективная защита укрытия [0, 1].</summary>
    public double Shelter01 { get; init; }

    /// <summary>Видимость [0, 1] (1 — ясно, 0 — полностью слепой полёт).</summary>
    public double Visibility01 { get; init; }

    /// <summary>Интенсивность турбулентности [0, 1].</summary>
    public double Turbulence01 { get; init; }

    /// <summary>Порыв по X, м/с² (детерминированный шум ветра сцены).</summary>
    public double GustX_Mps2 { get; init; }

    /// <summary>Порыв по Y, м/с².</summary>
    public double GustY_Mps2 { get; init; }

    /// <summary>Порыв по Z, м/с².</summary>
    public double GustZ_Mps2 { get; init; }

    /// <summary>Модуль порыва, м/с² (для HUD и риска).</summary>
    public double GustMps2 => Math.Sqrt((GustX_Mps2 * GustX_Mps2) + (GustY_Mps2 * GustY_Mps2) + (GustZ_Mps2 * GustZ_Mps2));

    /// <summary>Боковой ветер относительно курса, м/с.</summary>
    public double CrosswindMps { get; init; }

    /// <summary>Ослепление вспышкой [0, 1] (свежий разряд, затухание).</summary>
    public double Dazzle01 { get; init; }

    /// <summary>Толчок от близкого разряда [0, 1].</summary>
    public double Shock01 { get; init; }

    /// <summary>Электрический риск с учётом укрытия и экранирования [0, 1].</summary>
    public double ElectricalRisk01 { get; init; }

    /// <summary>Урон корпусу за последнюю секунду [0, 1] (0 — попаданий не было).</summary>
    public double DamagePerSecond01 { get; init; }

    /// <summary>Риск захода на посадку/полёта в грозе [0, 1].</summary>
    public double LandingRisk01 { get; init; }

    /// <summary>Рекомендуется ли уйти на второй круг (сильный боковой ветер/болтанка).</summary>
    public bool GoAroundRecommended { get; init; }

    /// <summary>Сколько разрядов в окне памяти попало в расчёт.</summary>
    public int RecentStrikeCount { get; init; }

    /// <summary>Секунды до следующего разряда (<see cref="double.PositiveInfinity"/> — не будет).</summary>
    public double SecondsToNextStrike { get; init; }

    /// <summary>Уровень предупреждения для HUD/озвучки.</summary>
    public StormWarningLevel Warning { get; init; }

    /// <summary>Последний разряд окна (или <see langword="null"/>).</summary>
    public LightningStrike? LastStrike { get; init; }

    /// <summary>Возраст последнего разряда, секунды.</summary>
    public double LastStrikeAgeSeconds { get; init; }

    /// <summary>Свежий близкий разряд (для строки «РАЗРЯД РЯДОМ»).</summary>
    public bool IsNearStrike => LastStrike is { Danger01: > 0.0 } strike
        && LastStrikeAgeSeconds <= StormHudState.NearWarningSeconds;
}

/// <summary>
/// Модель влияния грозы на полёт, посадку и пешехода: болтанка, видимость, ослепление,
/// электрические удары, риск посадки, предупреждения и укрытие.
/// </summary>
/// <remarks>
/// <para>
/// Все расчёты — чистые функции <see cref="StormProfile"/>, производного сида расписания, модельного
/// времени и контекста. ГПСЧ, часов и движка нет: порывы — детерминированный value-noise по времени,
/// разряды — <see cref="LightningTimeline"/> (то же расписание, что рисует <c>StormSkyDeck</c>).
/// </para>
/// <para>
/// Модуль presentation-only: урон выдаётся как доля целостности за удар, решение принимает
/// HUD/геймплей. Снимок мира, digest v9, golden, сеть и сохранения не затрагиваются; на LowSpec
/// болтанка считается одной октавой шума, а остальные величины те же (физика не упрощается).
/// </para>
/// </remarks>
public static class StormHazardModel
{
    /// <summary>Максимальное ускорение порыва в сверхбурю, м/с².</summary>
    public const double MaxGustMps2 = 6.5;

    /// <summary>Частота шума порывов на High/DPT, Гц.</summary>
    public const double GustFrequencyHz = 0.85;

    /// <summary>Частота шума порывов на LowSpec (реже, дешевле), Гц.</summary>
    public const double LowSpecGustFrequencyHz = 0.55;

    /// <summary>Число октав шума порывов на качественном тире.</summary>
    public const int GustOctavesHigh = 2;

    /// <summary>Число октав шума порывов на LowSpec.</summary>
    public const int GustOctavesLowSpec = 1;

    /// <summary>Высота, на которой затухает болтанка выше облачного слоя, метры.</summary>
    public const double AboveCloudFalloffMeters = 260.0;

    /// <summary>Скорость, дающая полную болтанку по воздушной скорости, м/с.</summary>
    public const double FullTurbulenceSpeedMps = 140.0;

    /// <summary>Нижняя доля болтанки на нулевой скорости (висение/стоянка в ветру).</summary>
    public const double BaseTurbulenceSpeedFactor = 0.35;

    /// <summary>Окно ослепления после разряда, секунды.</summary>
    public const double DazzleWindowSeconds = 1.5;

    /// <summary>Постоянная затухания ослепления, секунды.</summary>
    public const double DazzleDecaySeconds = 0.45;

    /// <summary>Окно накопления урона от разрядов, секунды.</summary>
    public const double DamageWindowSeconds = 1.0;

    /// <summary>Окно памяти недавних разрядов, секунды.</summary>
    public const double RecentStrikeMemorySeconds = 5.0;

    /// <summary>Максимум разрядов, учитываемых в окне (защита от длинных серий).</summary>
    public const int MaxStrikesInWindow = 8;

    /// <summary>Горизонт предупреждения «разряд через N с», секунды.</summary>
    public const double WarningLeadSeconds = 20.0;

    /// <summary>Горизонт «разряд вот-вот», секунды (уровень Caution).</summary>
    public const double ImminentStrikeSeconds = 5.0;

    /// <summary>Порог рекомендации уйти на второй круг.</summary>
    public const double GoAroundRiskThreshold = 0.62;

    /// <summary>Порог критического риска.</summary>
    public const double EmergencyRiskThreshold = 0.82;

    /// <summary>Порог предупреждения.</summary>
    public const double WarningRiskThreshold = 0.58;

    /// <summary>Порог осторожности.</summary>
    public const double CautionRiskThreshold = 0.32;

    /// <summary>Боковой ветер, дающий максимальный риск посадки, м/с.</summary>
    public const double CrosswindRiskMps = 38.0;

    /// <summary>Порыв, дающий максимальный риск болтанки, м/с².</summary>
    public const double GustRiskMps2 = 6.0;

    /// <summary>Порог низкой видимости для предупреждения.</summary>
    public const double LowVisibilityThreshold01 = 0.40;

    /// <summary>Урон корпусу от прямого близкого удара без защиты [0, 1].</summary>
    public const double GroundStrikeBaseDamage01 = 0.10;

    /// <summary>Снижение урона электрической защитой корпуса (доля).</summary>
    public const double HullShieldDamageReduction = 0.65;

    /// <summary>Снижение урона укрытием (доля).</summary>
    public const double ShelterDamageReduction = 0.85;

    /// <summary>Множитель риска посадки для стоящего на земле корабля.</summary>
    public const double LandedRiskFactor = 0.35;

    /// <summary>Высота, выше которой заход на посадку считается полётом, метры.</summary>
    public const double LandingApproachAltitudeMeters = 40.0;

    /// <summary>Снижение ослепления укрытием (доля).</summary>
    public const double ShelterDazzleReduction = 0.55;

    /// <summary>Снижение ослепления экранированием (доля).</summary>
    public const double ShieldDazzleReduction = 0.35;

    /// <summary>Снижение болтанки укрытием (доля).</summary>
    public const double ShelterTurbulenceReduction = 0.75;

    /// <summary>Снижение электрического риска укрытием (доля).</summary>
    public const double ShelterElectricReduction = 0.80;

    /// <summary>Снижение электрического риска экранированием (доля).</summary>
    public const double ShieldElectricReduction = 0.50;

    /// <summary>Соль производного сида шума порывов (аддитивный слой).</summary>
    private const string GustSeedSalt = "storm-hazard-gust-v1";

    private const ulong GustChannelX = 0x11UL;
    private const ulong GustChannelY = 0x22UL;
    private const ulong GustChannelZ = 0x33UL;
    private const ulong GustOctaveSalt = 0x47UL;
    private const double InvPow53 = 1.0 / 9007199254740992.0;

    /// <summary>Защита укрытия [0, 1] (0 — открытая площадка, 1 — глубина базы).</summary>
    /// <param name="shelter">Тип укрытия.</param>
    public static double ShelterProtection01(StormShelterKind shelter) => shelter switch
    {
        StormShelterKind.Cockpit => 0.35,
        StormShelterKind.Canopy => 0.60,
        StormShelterKind.Cave => 0.82,
        StormShelterKind.Deep => 0.95,
        _ => 0.0,
    };

    /// <summary>Полное воздействие грозы в момент времени (чистая функция всех входов).</summary>
    /// <param name="profile">Профиль грозы участка.</param>
    /// <param name="scheduleSeed">Сид расписания разрядов (см. <see cref="LightningTimeline.ScheduleSeed"/>).</param>
    /// <param name="timeSeconds">Модельное время, секунды.</param>
    /// <param name="context">Высота/скорость/курс/укрытие/защита.</param>
    /// <param name="recentStrikes">Недавние разряды (окно памяти), может быть <see langword="null"/>.</param>
    /// <param name="secondsToNextStrike">Секунды до следующего разряда (∞ — не будет).</param>
    /// <param name="lowSpec">Щадящий режим: одна октава шума порывов.</param>
    public static StormHazardSample Sample(
        in StormProfile profile,
        ulong scheduleSeed,
        double timeSeconds,
        in StormHazardContext context,
        IReadOnlyList<LightningStrike>? recentStrikes,
        double secondsToNextStrike,
        bool lowSpec)
    {
        double baseline = Clamp01(context.VisibilityBaseline01);
        if (!profile.IsActive)
        {
            return StormHazardSample.None with
            {
                Visibility01 = baseline,
                SecondsToNextStrike = double.PositiveInfinity,
            };
        }

        double time = double.IsFinite(timeSeconds) && timeSeconds > 0.0 ? timeSeconds : 0.0;
        double altitude = double.IsFinite(context.AltitudeMeters) ? Math.Max(context.AltitudeMeters, 0.0) : 0.0;
        double airspeed = double.IsFinite(context.AirspeedMps) ? Math.Max(context.AirspeedMps, 0.0) : 0.0;
        double shelter = ShelterProtection01(context.Shelter);
        double shielding = Clamp01(context.HullShielding01);
        double direction = double.IsFinite(context.HeadingRad) ? context.HeadingRad : 0.0;

        bool inCloud = altitude <= profile.CloudTopMeters;
        double altFactor = AltitudeTurbulenceFactor(profile, altitude);
        double speedFactor = BaseTurbulenceSpeedFactor
            + ((1.0 - BaseTurbulenceSpeedFactor) * Clamp01(airspeed / FullTurbulenceSpeedMps));
        double turbulence = Clamp01(
            profile.Intensity01
            * (0.35 + (0.65 * profile.Coverage01))
            * altFactor
            * speedFactor
            * (1.0 - (ShelterTurbulenceReduction * shelter)));
        (double gustX, double gustY, double gustZ) = SampleGust(scheduleSeed, time, turbulence, lowSpec);

        double visibility = Visibility01(profile, baseline);
        double crosswind = CrosswindMps(profile, direction);
        double electrical = profile.HasLightning
            ? Clamp01(profile.Lightning01 * (0.35 + (0.65 * profile.GroundStrikeChance01)))
                * (1.0 - (ShelterElectricReduction * shelter))
                * (1.0 - (ShieldElectricReduction * shielding))
            : 0.0;

        double damageSum = 0.0;
        double dazzle = 0.0;
        double shock = 0.0;
        double lastAge = 0.0;
        LightningStrike? last = null;
        int counted = 0;
        if (recentStrikes is not null)
        {
            for (int i = 0; i < recentStrikes.Count && counted < MaxStrikesInWindow; i++)
            {
                LightningStrike strike = recentStrikes[i];
                double age = time - strike.TimeSeconds;
                if (age < 0.0 || age > RecentStrikeMemorySeconds)
                {
                    continue;
                }

                counted++;
                if (last is null || strike.TimeSeconds > last.Value.TimeSeconds)
                {
                    last = strike;
                    lastAge = age;
                }

                StormStrikeImpact impact = Impact(strike, context);
                if (age <= DamageWindowSeconds)
                {
                    damageSum += impact.Damage01;
                }

                if (age <= DazzleWindowSeconds && impact.Dazzle01 > 0.0)
                {
                    dazzle = Math.Max(dazzle, impact.Dazzle01 * Math.Exp(-age / DazzleDecaySeconds));
                }

                if (age <= DazzleWindowSeconds && impact.Shock01 > 0.0)
                {
                    shock = Math.Max(shock, impact.Shock01 * Math.Exp(-age / 0.25));
                }
            }
        }

        double gustMagnitude = Math.Sqrt((gustX * gustX) + (gustY * gustY) + (gustZ * gustZ));
        double landingRisk = LandingRisk(
            profile,
            visibility,
            crosswind,
            gustMagnitude,
            electrical,
            shock,
            context.Landed);
        bool goAround = !context.Landed
            && altitude > LandingApproachAltitudeMeters
            && landingRisk >= GoAroundRiskThreshold;
        double nextSeconds = double.IsFinite(secondsToNextStrike)
            ? Math.Max(secondsToNextStrike, 0.0)
            : double.PositiveInfinity;
        StormWarningLevel warning = WarningFor(profile, landingRisk, visibility, damageSum, shock, nextSeconds);

        return new StormHazardSample
        {
            IsActive = true,
            InCloudLayer = inCloud,
            Exposure01 = Clamp01(1.0 - shelter),
            Shelter01 = shelter,
            Visibility01 = visibility,
            Turbulence01 = turbulence,
            GustX_Mps2 = gustX,
            GustY_Mps2 = gustY,
            GustZ_Mps2 = gustZ,
            CrosswindMps = crosswind,
            Dazzle01 = Clamp01(dazzle),
            Shock01 = Clamp01(shock),
            ElectricalRisk01 = Clamp01(electrical),
            DamagePerSecond01 = Clamp01(damageSum / DamageWindowSeconds),
            LandingRisk01 = landingRisk,
            GoAroundRecommended = goAround,
            RecentStrikeCount = counted,
            SecondsToNextStrike = nextSeconds,
            Warning = warning,
            LastStrike = last,
            LastStrikeAgeSeconds = last is null ? 0.0 : Math.Max(lastAge, 0.0),
        };
    }

    /// <summary>Воздействие одного разряда с учётом укрытия, экранирования и близости к площадке.</summary>
    /// <param name="strike">Разряд из <see cref="LightningTimeline"/>.</param>
    /// <param name="context">Контекст (укрытие/защита/высота).</param>
    public static StormStrikeImpact Impact(in LightningStrike strike, in StormHazardContext context)
    {
        double shelter = ShelterProtection01(context.Shelter);
        double shielding = Clamp01(context.HullShielding01);
        double proximity = strike.HitsGround ? Clamp01(strike.Danger01) : 0.0;
        double intensity = Clamp01(strike.Intensity01);
        double damage = strike.HitsGround
            ? GroundStrikeBaseDamage01
                * intensity
                * (0.35 + (0.65 * proximity))
                * (1.0 - (ShelterDamageReduction * shelter))
                * (1.0 - (HullShieldDamageReduction * shielding))
            : 0.0;
        double dazzle = intensity
            * (0.25 + (0.75 * proximity))
            * (1.0 - (ShelterDazzleReduction * shelter))
            * (1.0 - (ShieldDazzleReduction * shielding));
        double shock = strike.HitsGround
            ? proximity * (1.0 - (ShelterTurbulenceReduction * shelter))
            : 0.0;
        double danger = strike.HitsGround
            ? Clamp01(proximity * (1.0 - (ShelterElectricReduction * shelter)) * (1.0 - (ShieldElectricReduction * shielding)))
            : 0.0;
        return new StormStrikeImpact(Clamp01(damage), Clamp01(dazzle), Clamp01(shock), strike.HitsGround, danger);
    }

    /// <summary>Видимость в грозе [0, 1] с учётом химии облаков и базовой видимости биома.</summary>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="baseline01">Базовая видимость без грозы [0, 1].</param>
    public static double Visibility01(in StormProfile profile, double baseline01 = 1.0)
    {
        double baseline = Clamp01(baseline01);
        if (!profile.IsActive)
        {
            return baseline;
        }

        double chemistry = KindVisibilityFactor(profile.Kind);
        double density = profile.Density01 * (0.5 + (0.5 * profile.Coverage01));
        double loss = Clamp01((0.15 + (0.90 * profile.Intensity01)) * density * chemistry);
        return Clamp01(baseline * (1.0 - (0.88 * loss)));
    }

    /// <summary>Боковой ветер относительно курса, м/с (0 — ветер вдоль полёта).</summary>
    /// <param name="profile">Профиль грозы (ветер сцены).</param>
    /// <param name="headingRad">Курс, радианы (0 — вперёд по −Z).</param>
    public static double CrosswindMps(in StormProfile profile, double headingRad)
    {
        double heading = double.IsFinite(headingRad) ? headingRad : 0.0;
        double cross = (profile.WindX * Math.Cos(heading)) - (profile.WindZ * Math.Sin(heading));
        return Math.Abs(cross);
    }

    /// <summary>Детерминированные порывы ветра, м/с² (value-noise по модельному времени).</summary>
    /// <param name="seed">Сид расписания/участка.</param>
    /// <param name="timeSeconds">Модельное время, секунды.</param>
    /// <param name="turbulence01">Интенсивность болтанки [0, 1].</param>
    /// <param name="lowSpec">Щадящий режим: одна октава.</param>
    public static (double X, double Y, double Z) SampleGust(
        ulong seed,
        double timeSeconds,
        double turbulence01,
        bool lowSpec)
    {
        double level = Clamp01(turbulence01);
        if (level <= 0.0)
        {
            return (0.0, 0.0, 0.0);
        }

        double time = double.IsFinite(timeSeconds) ? Math.Max(timeSeconds, 0.0) : 0.0;
        double frequency = lowSpec ? LowSpecGustFrequencyHz : GustFrequencyHz;
        int octaves = lowSpec ? GustOctavesLowSpec : GustOctavesHigh;
        double amplitude = MaxGustMps2 * level;
        double x = Noise(seed, GustChannelX, time * frequency, octaves);
        double y = Noise(seed, GustChannelY, time * frequency * 1.37, octaves);
        double z = Noise(seed, GustChannelZ, time * frequency * 0.83, octaves);
        return (amplitude * x, amplitude * 0.55 * y, amplitude * z);
    }

    /// <summary>Множитель затухания болтанки по высоте: в слое — 1, выше — плавно вниз.</summary>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="altitudeMeters">Высота над площадкой, метры.</param>
    public static double AltitudeTurbulenceFactor(in StormProfile profile, double altitudeMeters)
    {
        double altitude = double.IsFinite(altitudeMeters) ? Math.Max(altitudeMeters, 0.0) : 0.0;
        if (altitude <= profile.CloudTopMeters)
        {
            return 1.0;
        }

        return Math.Exp(-(altitude - profile.CloudTopMeters) / AboveCloudFalloffMeters);
    }

    /// <summary>Риск захода на посадку/полёта [0, 1] из ветра, болтанки, видимости и электричества.</summary>
    /// <param name="profile">Профиль грозы.</param>
    /// <param name="visibility01">Видимость [0, 1].</param>
    /// <param name="crosswindMps">Боковой ветер, м/с.</param>
    /// <param name="gustMps2">Модуль порыва, м/с².</param>
    /// <param name="electricalRisk01">Электрический риск [0, 1].</param>
    /// <param name="shock01">Толчок от разряда [0, 1].</param>
    /// <param name="landed">Корабль на земле.</param>
    public static double LandingRisk(
        in StormProfile profile,
        double visibility01,
        double crosswindMps,
        double gustMps2,
        double electricalRisk01,
        double shock01,
        bool landed)
    {
        if (!profile.IsActive)
        {
            return 0.0;
        }

        double windRisk = Clamp01(crosswindMps / CrosswindRiskMps);
        double gustRisk = Clamp01(gustMps2 / GustRiskMps2);
        double visibilityRisk = Clamp01((1.0 - Clamp01(visibility01)) / (1.0 - LowVisibilityThreshold01));
        double electricRisk = Clamp01((0.6 * Clamp01(electricalRisk01)) + (0.4 * Clamp01(shock01)));
        double risk = Math.Max(Math.Max(windRisk, gustRisk), Math.Max(visibilityRisk, electricRisk));
        return Clamp01(landed ? risk * LandedRiskFactor : risk);
    }

    private static StormWarningLevel WarningFor(
        in StormProfile profile,
        double landingRisk,
        double visibility,
        double damagePerSecond,
        double shock,
        double secondsToNextStrike)
    {
        if (!profile.IsActive)
        {
            return StormWarningLevel.None;
        }

        if (damagePerSecond > 0.0 || landingRisk >= EmergencyRiskThreshold)
        {
            return StormWarningLevel.Emergency;
        }

        if (landingRisk >= WarningRiskThreshold || shock >= 0.5)
        {
            return StormWarningLevel.Warning;
        }

        bool imminent = profile.HasLightning && secondsToNextStrike <= ImminentStrikeSeconds;
        if (landingRisk >= CautionRiskThreshold || visibility < LowVisibilityThreshold01 || imminent)
        {
            return StormWarningLevel.Caution;
        }

        return StormWarningLevel.Advisory;
    }

    private static double KindVisibilityFactor(StormKind kind) => kind switch
    {
        // Пыль/пепел/метель — непрозрачная взвесь: видимость падает сильнее дождливой грозы.
        StormKind.DustStorm => 1.30,
        StormKind.AshStorm => 1.20,
        StormKind.Blizzard => 1.10,
        StormKind.HazeStorm => 1.15,
        StormKind.Thunderstorm => 0.85,
        StormKind.MethaneStorm => 0.90,
        StormKind.AcidStorm => 1.00,
        _ => 0.0,
    };

    private static double Noise(ulong seed, ulong channel, double t, int octaves)
    {
        double sum = 0.0;
        double amplitude = 1.0;
        double norm = 0.0;
        double time = t;
        int count = Math.Clamp(octaves, 1, GustOctavesHigh);
        for (int i = 0; i < count; i++)
        {
            sum += amplitude * SmoothNoise(seed, channel + ((ulong)i * GustOctaveSalt), time);
            norm += amplitude;
            amplitude *= 0.5;
            time *= 2.0;
        }

        return norm > 0.0 ? sum / norm : 0.0;
    }

    private static double SmoothNoise(ulong seed, ulong channel, double t)
    {
        double value = double.IsFinite(t) ? t : 0.0;
        long step = (long)Math.Floor(value);
        double frac = value - step;
        double a = Hash01(seed, channel, step);
        double b = Hash01(seed, channel, step + 1);
        double smooth = frac * frac * (3.0 - (2.0 * frac));
        return ((a + ((b - a) * smooth)) * 2.0) - 1.0;
    }

    private static double Hash01(ulong seed, ulong channel, long index)
    {
        ulong mixed = SeedHelper.Combine(seed, GustSeedSalt, channel);
        ulong hashed = OrbitalStormModel.Mix(mixed, (ulong)index);
        return (hashed >> 11) * InvPow53;
    }

    private static double Clamp01(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}