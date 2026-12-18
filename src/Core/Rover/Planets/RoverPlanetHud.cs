using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Rover.Planets;

/// <summary>
/// Готовые данные HUD ровера на планете (640×480): строки, полосы, флаги и опасности.
/// </summary>
/// <param name="Title">Заголовок панели.</param>
/// <param name="Subtitle">Строка состояния выгрузки.</param>
/// <param name="StatusLine">Короткий статус среды/готовности.</param>
/// <param name="PlanetName">Название биома.</param>
/// <param name="BiomeLine">Сцепление/руль/скорость биома.</param>
/// <param name="HazardLine">Список опасностей.</param>
/// <param name="KitLine">Список установленных навесок.</param>
/// <param name="CargoLine">Занятость грузового отсека.</param>
/// <param name="Note">Заметка биома (чёрный юмор).</param>
/// <param name="BatteryLine">Строка батареи.</param>
/// <param name="HullLine">Строка корпуса.</param>
/// <param name="DustLine">Строка пыли и потери сцепления.</param>
/// <param name="BurrowLine">Строка бурения и предела.</param>
/// <param name="SpeedLine">Строка текущего хода.</param>
/// <param name="BatteryPercent">Заряд батареи 0..100.</param>
/// <param name="HullPercent">Прочность корпуса 0..100.</param>
/// <param name="DustPercent">Запылённость 0..100.</param>
/// <param name="BurrowProgress01">Прогресс бурения до предела 0..1.</param>
/// <param name="SpeedKmH">Текущая скорость, км/ч.</param>
/// <param name="MaxSpeedKmH">Максимальная скорость биома, км/ч.</param>
/// <param name="GripPercent">Эффективное сцепление 0..100.</param>
/// <param name="Deployed">Выгружен ли ровер.</param>
/// <param name="HazardGust">Идёт ли порыв опасностей.</param>
/// <param name="BurrowLimitReached">Достигнут ли предел бурения в точке.</param>
/// <param name="ActiveHazards">Активные опасности биома.</param>
/// <param name="Kits">Установленные навески.</param>
/// <param name="PlanetType">Тип планеты.</param>
public sealed record RoverPlanetHudData(
    string Title,
    string Subtitle,
    string StatusLine,
    string PlanetName,
    string BiomeLine,
    string HazardLine,
    string KitLine,
    string CargoLine,
    string Note,
    string BatteryLine,
    string HullLine,
    string DustLine,
    string BurrowLine,
    string SpeedLine,
    double BatteryPercent,
    double HullPercent,
    double DustPercent,
    double BurrowProgress01,
    double SpeedKmH,
    double MaxSpeedKmH,
    double GripPercent,
    bool Deployed,
    bool HazardGust,
    bool BurrowLimitReached,
    RoverBiomeHazard ActiveHazards,
    RoverPlanetKit Kits,
    PlanetType PlanetType)
{
    /// <summary>Строки HUD по порядку отрисовки (для текстового HUD и тестов).</summary>
    /// <returns>Массив строк панели.</returns>
    public IReadOnlyList<string> ToLines()
    {
        return new[]
        {
            Title,
            Subtitle,
            StatusLine,
            PlanetName,
            BiomeLine,
            HazardLine,
            KitLine,
            CargoLine,
            BatteryLine,
            HullLine,
            DustLine,
            BurrowLine,
            SpeedLine,
            Note,
        };
    }
}

/// <summary>
/// Строит данные HUD ровера на планете из чистого состояния (без Godot и без побочных эффектов).
/// </summary>
public static class RoverPlanetHud
{
    /// <summary>Строки HUD для текущего состояния ровера на планете.</summary>
    /// <param name="state">Состояние ровера на планете.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <param name="speedKmH">Текущая скорость для индикатора, км/ч.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RoverPlanetHudData Build(
        RoverPlanetState state,
        RoverConfig? config = null,
        double speedKmH = 0.0)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverPlanetProfile profile = state.Profile;
        RoverConfig effective = RoverPlanetRules.GetEffectiveConfig(state, config);
        double intensity = RoverPlanetRules.GetHazardIntensity(state.SiteSeed, state.ElapsedSeconds);
        double limit = RoverPlanetRules.GetBurrowLimitMeters(state);
        double burrowProgress = limit > 0.0 ? Math.Clamp(state.BurrowDepthMeters / limit, 0.0, 1.0) : 0.0;
        bool gust = state.Deployed && intensity >= RoverPlanetRules.HazardGustThreshold;
        return Create(
            profile,
            state.Rover,
            state.Kits,
            state.DustLoad01,
            state.BurrowDepthMeters,
            burrowProgress,
            limit,
            state.Deployed,
            gust,
            intensity,
            effective,
            speedKmH,
            deployedSubtitle: true);
    }

    /// <summary>Строки HUD профиля биома без выгрузки (просмотр каталога на панели).</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="rover">Состояние ровера (для батареи/корпуса/груза); <see langword="null"/> — новое.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <param name="dustLoad01">Запылённость для предпросмотра 0..1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип планеты не сажается.</exception>
    public static RoverPlanetHudData BuildPreview(
        PlanetType planetType,
        RoverState? rover = null,
        RoverConfig? config = null,
        double dustLoad01 = 0.0)
    {
        RoverPlanetProfile profile = RoverPlanetCatalog.Get(planetType);
        RoverState state = rover ?? new RoverState(config);
        RoverPlanetKit kits = RoverPlanetKit.None;
        double dust = double.IsFinite(dustLoad01) ? Math.Clamp(dustLoad01, 0.0, 1.0) : 0.0;
        RoverConfig effective = RoverPlanetRules.GetEffectiveConfig(profile, dust, config);
        return Create(
            profile,
            state,
            kits,
            dust,
            0.0,
            0.0,
            profile.BurrowMaxDepthMeters,
            false,
            false,
            RoverPlanetRules.MinHazardIntensity,
            effective,
            0.0,
            deployedSubtitle: false);
    }

    /// <summary>Русские названия флагов опасностей в фиксированном порядке.</summary>
    /// <param name="hazards">Маска опасностей.</param>
    /// <returns>Список названий (пустой, если опасностей нет).</returns>
    public static IReadOnlyList<string> HazardNames(RoverBiomeHazard hazards)
    {
        var names = new List<string>(4);
        foreach (RoverBiomeHazard channel in RoverPlanetRules.HazardChannels)
        {
            if ((hazards & channel) == channel)
            {
                names.Add(HazardLabel(channel));
            }
        }

        return names;
    }

    /// <summary>Русские названия установленных навесок в фиксированном порядке.</summary>
    /// <param name="kits">Маска навесок.</param>
    /// <returns>Список названий (пустой, если навесок нет).</returns>
    public static IReadOnlyList<string> KitNames(RoverPlanetKit kits)
    {
        var names = new List<string>(5);
        if ((kits & RoverPlanetKit.DustFilter) != 0)
        {
            names.Add("ПЫЛЕФИЛЬТР");
        }

        if ((kits & RoverPlanetKit.ThermalShell) != 0)
        {
            names.Add("ТЕРМОКОЖУХ");
        }

        if ((kits & RoverPlanetKit.RadiationLiner) != 0)
        {
            names.Add("РАД-ОБЛИЦОВКА");
        }

        if ((kits & RoverPlanetKit.AcidCoating) != 0)
        {
            names.Add("КИСЛОТОСТОЙКОСТЬ");
        }

        if ((kits & RoverPlanetKit.DeepAuger) != 0)
        {
            names.Add("УСИЛЕННЫЙ БУР");
        }

        return names;
    }

    private static RoverPlanetHudData Create(
        RoverPlanetProfile profile,
        RoverState rover,
        RoverPlanetKit kits,
        double dustLoad01,
        double burrowDepthMeters,
        double burrowProgress01,
        double burrowLimitMeters,
        bool deployed,
        bool gust,
        double intensity,
        RoverConfig effective,
        double speedKmH,
        bool deployedSubtitle)
    {
        double dust = Math.Clamp(dustLoad01, 0.0, 1.0);
        double speed = double.IsFinite(speedKmH) ? Math.Max(0.0, speedKmH) : 0.0;
        string hazardList = JoinOrDash(HazardNames(profile.Hazards));
        string kitList = JoinOrDash(KitNames(kits));
        string subtitle = deployedSubtitle
            ? (deployed ? "НА ПОВЕРХНОСТИ · ЯКОРЬ ПЛОЩАДКИ" : "В АНГАРЕ У КОРАБЛЯ")
            : "ПРОСМОТР ПРОФИЛЯ БИОМА";
        string status = deployed
            ? rover.Condition switch
            {
                RoverCondition.Wrecked => "КОРПУС РАЗРУШЕН: НУЖЕН РЕМОНТ",
                RoverCondition.RolledOver => "ОПРОКИНУТ: НУЖНО ВОССТАНОВЛЕНИЕ",
                RoverCondition.Unpowered => "БАТАРЕЯ ПУСТА: НУЖНА ЗАРЯДКА",
                RoverCondition.Stuck => "ЗАСТРЯЛ: НАЗАД ИЛИ ЭВАКУАЦИЯ",
                _ => gust
                    ? string.Create(
                        CultureInfo.InvariantCulture,
                        $"ПОРЫВ СРЕДЫ {intensity:0.00}: ДЕРЖАТЬСЯ УКРЫТИЙ")
                    : string.Create(
                        CultureInfo.InvariantCulture,
                        $"СРЕДА {intensity:0.00}: ШТАТНЫЙ РЕЖИМ"),
            }
            : "ГОТОВ К ВЫГРУЗКЕ";
        string burrow = burrowLimitMeters <= 0.0
            ? "БУРЕНИЕ: ГРУНТ НЕ ПОДДАЁТСЯ"
            : string.Create(
                CultureInfo.InvariantCulture,
                $"БУРЕНИЕ {burrowDepthMeters * 100.0:0} / {burrowLimitMeters * 100.0:0} см ({(burrowProgress01 * 100.0):0}%)");

        return new RoverPlanetHudData(
            Title: "РОВЕР · " + profile.DisplayName,
            Subtitle: subtitle,
            StatusLine: status,
            PlanetName: "БИОМ: " + profile.DisplayName.ToUpperInvariant(),
            BiomeLine: string.Create(
                CultureInfo.InvariantCulture,
                $"СЦЕПЛЕНИЕ {effective.BaseGrip * 100.0:0}% · РУЛЬ {effective.MaxSteerRateDegPerSecond:0}°/с · МАКС {effective.MaxForwardSpeedKmH:0} КМ/Ч"),
            HazardLine: "ОПАСНОСТИ: " + hazardList,
            KitLine: "НАВЕСКИ: " + kitList,
            CargoLine: string.Create(
                CultureInfo.InvariantCulture,
                $"ГРУЗ {rover.Cargo.UsedSlots}/{rover.Cargo.CapacitySlots} СЛОТОВ · {rover.Cargo.WeightKg:0.#}/{rover.Cargo.MaxWeightKg:0.#} КГ"),
            Note: profile.Note,
            BatteryLine: string.Create(
                CultureInfo.InvariantCulture,
                $"БАТАРЕЯ {rover.BatteryPercent:0}% · {rover.BatteryCharge:0.#}/{rover.BatteryCapacity:0.#}"),
            HullLine: string.Create(CultureInfo.InvariantCulture, $"КОРПУС {rover.HullPercent:0}%"),
            DustLine: string.Create(
                CultureInfo.InvariantCulture,
                $"ПЫЛЬ {dust * 100.0:0}% · СЦЕПЛЕНИЕ −{RoverPlanetRules.DustGripPenalty * dust * 100.0:0}%"),
            BurrowLine: burrow,
            SpeedLine: string.Create(
                CultureInfo.InvariantCulture,
                $"ХОД {speed:0.#} / {effective.MaxForwardSpeedKmH:0.#} КМ/Ч"),
            BatteryPercent: rover.BatteryPercent,
            HullPercent: rover.HullPercent,
            DustPercent: dust * 100.0,
            BurrowProgress01: Math.Clamp(burrowProgress01, 0.0, 1.0),
            SpeedKmH: speed,
            MaxSpeedKmH: effective.MaxForwardSpeedKmH,
            GripPercent: effective.BaseGrip * 100.0,
            Deployed: deployed,
            HazardGust: gust,
            BurrowLimitReached: burrowLimitMeters > 0.0 && burrowDepthMeters + 1e-9 >= burrowLimitMeters,
            ActiveHazards: profile.Hazards,
            Kits: kits,
            PlanetType: profile.Type);
    }

    private static string JoinOrDash(IReadOnlyList<string> values)
        => values.Count == 0 ? "НЕТ" : string.Join(" · ", values);

    private static string HazardLabel(RoverBiomeHazard hazard) => hazard switch
    {
        RoverBiomeHazard.Dust => "ПЫЛЬ",
        RoverBiomeHazard.Heat => "ЖАРА",
        RoverBiomeHazard.Cold => "ХОЛОД",
        RoverBiomeHazard.Silt => "ИЛ",
        RoverBiomeHazard.Spore => "СПОРЫ",
        RoverBiomeHazard.Ash => "ПЕПЕЛ",
        RoverBiomeHazard.Acid => "КИСЛОТА",
        RoverBiomeHazard.Toxic => "ТОКСИНЫ",
        RoverBiomeHazard.Radiation => "РАДИАЦИЯ",
        RoverBiomeHazard.Anomaly => "АНОМАЛИЯ",
        _ => "НЕИЗВЕСТНО",
    };
}