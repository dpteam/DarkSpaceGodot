using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Rover.Planets;

/// <summary>
/// Детерминированный каталог профилей ровера для всех сажаемых биомов.
/// </summary>
/// <remarks>
/// <para>
/// Таблица покрывает все <see cref="PlanetType"/>, кроме <see cref="PlanetType.GasGiant"/>:
/// газовые гиганты не сажаются (<c>EnvironmentTable.IsLandable</c>), профиля ровера у них нет.
/// </para>
/// <para>
/// Значения подобраны так, чтобы базовая модель <see cref="RoverConfig"/> оставалась
/// работоспособной на любом биоме: итоговое сцепление ≥ 0.2, скорость вперёд 4–72 км/ч,
/// поворот 20–120 °/с, расходы батареи конечны и положительны.
/// </para>
/// <para>
/// Порядок <see cref="LandableTypes"/> фиксирован (а не зависит от порядка объявления enum),
/// поэтому HUD, сохранения и тесты видят один и тот же детерминированный список.
/// </para>
/// </remarks>
public static class RoverPlanetCatalog
{
    private static readonly PlanetType[] LandableOrder =
    {
        PlanetType.Rocky,
        PlanetType.Desert,
        PlanetType.Oceanic,
        PlanetType.Jungle,
        PlanetType.Ice,
        PlanetType.Volcanic,
        PlanetType.Toxic,
        PlanetType.Radioactive,
        PlanetType.Exotic,
    };

    private static readonly RoverPlanetProfile[] Profiles =
    {
        new()
        {
            Type = PlanetType.Rocky,
            DisplayName = "Каменистая",
            GripMultiplier = 1.0,
            HandlingMultiplier = 1.0,
            SpeedMultiplier = 1.0,
            BatteryDrainMultiplier = 1.0,
            RegenMultiplier = 0.9,
            CargoWeightMultiplier = 1.0,
            BurrowFactor = 0.85,
            BurrowMaxDepthMeters = 1.2,
            DustFactor = 0.6,
            RolloverSlopeMultiplier = 1.0,
            Hazards = RoverBiomeHazard.Dust,
            HazardHullPerSecond = 0.002,
            HazardBatteryPerSecond = 0.05,
            Note = "Эталонный камень: если тут не едет — проблема в прокладке между рулём и сиденьем.",
        },
        new()
        {
            Type = PlanetType.Desert,
            DisplayName = "Пустынная",
            GripMultiplier = 0.8,
            HandlingMultiplier = 0.85,
            SpeedMultiplier = 1.05,
            BatteryDrainMultiplier = 1.1,
            RegenMultiplier = 0.6,
            CargoWeightMultiplier = 1.05,
            CargoSlotBonus = 1,
            BurrowFactor = 1.0,
            BurrowMaxDepthMeters = 2.0,
            DustFactor = 1.6,
            RolloverSlopeMultiplier = 0.9,
            Hazards = RoverBiomeHazard.Dust | RoverBiomeHazard.Heat,
            HazardHullPerSecond = 0.004,
            HazardBatteryPerSecond = 0.08,
            Note = "Песок набивается везде, где есть щель, и обязательно находит новую.",
        },
        new()
        {
            Type = PlanetType.Oceanic,
            DisplayName = "Океаническая",
            GripMultiplier = 0.75,
            HandlingMultiplier = 0.9,
            SpeedMultiplier = 0.9,
            BatteryDrainMultiplier = 1.05,
            RegenMultiplier = 0.8,
            CargoWeightMultiplier = 1.0,
            CargoSlotBonus = 1,
            BurrowFactor = 0.15,
            BurrowMaxDepthMeters = 0.3,
            DustFactor = 0.25,
            RolloverSlopeMultiplier = 1.0,
            Hazards = RoverBiomeHazard.Silt,
            HazardHullPerSecond = 0.002,
            HazardBatteryPerSecond = 0.03,
            Note = "Ил цепляется за гусеницы с любовью, на которую никто не подписывался.",
        },
        new()
        {
            Type = PlanetType.Jungle,
            DisplayName = "Джунглевая",
            GripMultiplier = 0.7,
            HandlingMultiplier = 0.8,
            SpeedMultiplier = 0.85,
            BatteryDrainMultiplier = 1.15,
            RegenMultiplier = 0.5,
            CargoWeightMultiplier = 1.0,
            BurrowFactor = 0.6,
            BurrowMaxDepthMeters = 0.8,
            DustFactor = 0.35,
            RolloverSlopeMultiplier = 0.95,
            Hazards = RoverBiomeHazard.Spore | RoverBiomeHazard.Heat,
            HazardHullPerSecond = 0.005,
            HazardBatteryPerSecond = 0.07,
            Note = "Лианы считают ровер своей собственностью и не согласны на выкуп.",
        },
        new()
        {
            Type = PlanetType.Ice,
            DisplayName = "Ледяная",
            GripMultiplier = 0.45,
            HandlingMultiplier = 0.6,
            SpeedMultiplier = 0.85,
            BatteryDrainMultiplier = 1.2,
            RegenMultiplier = 0.7,
            CargoWeightMultiplier = 1.1,
            CargoSlotBonus = 1,
            BurrowFactor = 0.3,
            BurrowMaxDepthMeters = 0.5,
            DustFactor = 0.2,
            RolloverSlopeMultiplier = 0.8,
            Hazards = RoverBiomeHazard.Cold,
            HazardHullPerSecond = 0.003,
            HazardBatteryPerSecond = 0.12,
            Note = "Лёд не тормозит. Лёд ждёт, пока вы сами примете решение.",
        },
        new()
        {
            Type = PlanetType.Volcanic,
            DisplayName = "Вулканическая",
            GripMultiplier = 0.9,
            HandlingMultiplier = 0.9,
            SpeedMultiplier = 0.95,
            BatteryDrainMultiplier = 1.25,
            RegenMultiplier = 0.8,
            CargoWeightMultiplier = 1.0,
            BurrowFactor = 0.7,
            BurrowMaxDepthMeters = 1.0,
            DustFactor = 0.9,
            RolloverSlopeMultiplier = 0.85,
            Hazards = RoverBiomeHazard.Heat | RoverBiomeHazard.Ash,
            HazardHullPerSecond = 0.012,
            HazardBatteryPerSecond = 0.15,
            Note = "Пепел тёплый только первые три секунды, дальше он просто пепел.",
        },
        new()
        {
            Type = PlanetType.Toxic,
            DisplayName = "Токсичная",
            GripMultiplier = 0.8,
            HandlingMultiplier = 0.85,
            SpeedMultiplier = 0.9,
            BatteryDrainMultiplier = 1.3,
            RegenMultiplier = 0.55,
            CargoWeightMultiplier = 1.0,
            BurrowFactor = 0.5,
            BurrowMaxDepthMeters = 0.7,
            DustFactor = 0.4,
            RolloverSlopeMultiplier = 0.95,
            Hazards = RoverBiomeHazard.Acid | RoverBiomeHazard.Toxic,
            HazardHullPerSecond = 0.010,
            HazardBatteryPerSecond = 0.10,
            Note = "Кислота вежливо напоминает, что корпус — расходник.",
        },
        new()
        {
            Type = PlanetType.Radioactive,
            DisplayName = "Радиоактивная",
            GripMultiplier = 0.95,
            HandlingMultiplier = 0.95,
            SpeedMultiplier = 0.9,
            BatteryDrainMultiplier = 1.35,
            RegenMultiplier = 0.6,
            CargoWeightMultiplier = 1.0,
            BurrowFactor = 0.65,
            BurrowMaxDepthMeters = 1.1,
            DustFactor = 0.7,
            RolloverSlopeMultiplier = 1.0,
            Hazards = RoverBiomeHazard.Radiation,
            HazardHullPerSecond = 0.007,
            HazardBatteryPerSecond = 0.18,
            Note = "Дозиметр тикает в ритме, который не нравится ни одному механику.",
        },
        new()
        {
            Type = PlanetType.Exotic,
            DisplayName = "Экзотическая",
            GripMultiplier = 0.6,
            HandlingMultiplier = 0.7,
            SpeedMultiplier = 1.0,
            BatteryDrainMultiplier = 1.4,
            RegenMultiplier = 0.5,
            CargoWeightMultiplier = 1.0,
            BurrowFactor = 0.4,
            BurrowMaxDepthMeters = 0.6,
            DustFactor = 0.5,
            RolloverSlopeMultiplier = 0.9,
            Hazards = RoverBiomeHazard.Anomaly,
            HazardHullPerSecond = 0.009,
            HazardBatteryPerSecond = 0.20,
            Note = "Физика здесь вежливо уточняет условия задачи, обычно не в вашу пользу.",
        },
    };

    private static readonly Dictionary<PlanetType, RoverPlanetProfile> ByType = BuildIndex();

    static RoverPlanetCatalog()
    {
        foreach (RoverPlanetProfile profile in Profiles)
        {
            profile.Validate();
        }
    }

    /// <summary>Все профили в фиксированном порядке (9 сажаемых биомов).</summary>
    public static IReadOnlyList<RoverPlanetProfile> All => Profiles;

    /// <summary>Типы сажаемых планет в фиксированном порядке.</summary>
    public static IReadOnlyList<PlanetType> LandableTypes => LandableOrder;

    /// <summary>Количество профилей в каталоге.</summary>
    public static int Count => Profiles.Length;

    /// <summary>Возвращает профиль по типу планеты.</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <exception cref="ArgumentOutOfRangeException">Для газового гиганта и неизвестного типа.</exception>
    public static RoverPlanetProfile Get(PlanetType planetType)
    {
        if (TryGet(planetType, out RoverPlanetProfile? profile) && profile is not null)
        {
            return profile;
        }

        throw new ArgumentOutOfRangeException(
            nameof(planetType),
            planetType,
            "Для этого типа планеты профиль ровера не определён (газовые гиганты не сажаются).");
    }

    /// <summary>Пытается получить профиль без исключения.</summary>
    /// <param name="planetType">Тип планеты.</param>
    /// <param name="profile">Найденный профиль или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если профиль существует.</returns>
    public static bool TryGet(PlanetType planetType, out RoverPlanetProfile? profile)
    {
        if (Enum.IsDefined(planetType) && ByType.TryGetValue(planetType, out RoverPlanetProfile? found))
        {
            profile = found;
            return true;
        }

        profile = null;
        return false;
    }

    /// <summary>Можно ли выгрузить ровер на этот тип планеты.</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static bool IsLandable(PlanetType planetType) => TryGet(planetType, out _);

    private static Dictionary<PlanetType, RoverPlanetProfile> BuildIndex()
    {
        var index = new Dictionary<PlanetType, RoverPlanetProfile>(Profiles.Length);
        foreach (RoverPlanetProfile profile in Profiles)
        {
            index.Add(profile.Type, profile);
        }

        return index;
    }
}