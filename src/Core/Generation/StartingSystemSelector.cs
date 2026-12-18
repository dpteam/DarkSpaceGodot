using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Generation;

/// <summary>
/// Уровень развития стартового района: от племён до технологий Архитектора.
/// </summary>
public enum StartDevelopmentBand
{
    /// <summary>Каменный/бронзовый век: выживание, а не рынок.</summary>
    Primitive = 0,

    /// <summary>Промышленность и религия: базовая инфраструктура.</summary>
    Low = 1,

    /// <summary>Информация и межпланетные перелёты: обычный обжитый мир.</summary>
    Medium = 2,

    /// <summary>Звёздный уровень: развитая система с собственным флотом.</summary>
    High = 3,

    /// <summary>Уровень Архитектора: технологии, неотличимые от природы.</summary>
    Architect = 4,
}

/// <summary>
/// Краткая сводка старта: где игрок начинает, что за планета рядом и насколько там опасно.
/// </summary>
/// <param name="WorldSeed">Мировой сид, из которого получен профиль.</param>
/// <param name="GalaxyIndex">Индекс стартовой галактики (всегда 0).</param>
/// <param name="SystemIndex">Индекс стартовой системы в галактике.</param>
/// <param name="SystemName">Имя стартовой системы.</param>
/// <param name="PlanetIndex">Индекс лучшей планеты рядом со станцией.</param>
/// <param name="PlanetName">Имя этой планеты.</param>
/// <param name="Biome">Биом планеты.</param>
/// <param name="Hazard">Класс опасности планеты.</param>
/// <param name="Habitability">Оценка обитаемости 0..100.</param>
/// <param name="IsEarthLike">Океанический/джунглевый мир с жизнью в умеренном климате.</param>
/// <param name="Development">Полоса развития района.</param>
/// <param name="DevelopmentLevel">Точный технологический уровень (максимум поселений и экономики).</param>
public sealed record StartProfile(
    ulong WorldSeed,
    int GalaxyIndex,
    int SystemIndex,
    string SystemName,
    int PlanetIndex,
    string PlanetName,
    PlanetType Biome,
    PlanetHazardClass Hazard,
    int Habitability,
    bool IsEarthLike,
    StartDevelopmentBand Development,
    SettlementTechLevel DevelopmentLevel)
{
    /// <summary>
    /// Короткая строка для HUD: биом, развитие и опасность. Пример:
    /// «Биом: океанический · развитие: среднее · опасность: мягкая».
    /// </summary>
    public string Summary =>
        $"Биом: {PlanetHospitability.BiomeTitle(Biome)} · развитие: {StartingSystemSelector.DevelopmentTitle(Development)} · "
        + $"опасность: {PlanetHospitability.HazardTitle(Hazard)}";
}

/// <summary>
/// Детерминированный выбор стартовой системы с приоритетом обжитого умеренного мира.
/// </summary>
/// <remarks>
/// <para>
/// Кандидаты — системы стартового района (<see cref="StarterNeighborhood"/>) со станцией.
/// Станция стоит на орбите планеты 0 (<c>StarSystemModel</c>), поэтому именно она считается
/// «планетой у хаба»: по ней берётся биом, опасность и поселения. Системы, где рядом есть ещё
/// один живой умеренный мир, получают небольшой бонус как более интересные для исследования.
/// Базовая полоса развития берётся из экономики системы, точный уровень — из поселений на планете
/// хаба (<see cref="SettlementGenerator"/>), поэтому «среднее/высокое развитие» — это реальные
/// поселения мира, а не отдельный счётчик.
/// </para>
/// <para>
/// Выбор взвешенный: океанические/джунглевые миры с жизнью и умеренным климатом весят на порядок
/// больше смертельных; среднее и высокое развитие — больше примитивного; уровень Архитектора
/// встречается редко и весит минимально. Один детерминированный бросок
/// (<c>SeedHelper.Combine(worldSeed, "start-system", 0)</c>) выбирает систему, поэтому результат
/// воспроизводим по сиду и не зависит от порядка вызовов.
/// </para>
/// <para>
/// Если в стартовом районе нет станций (маловероятно), берётся первая система со станцией в
/// галактике 0; если станций нет вовсе — система 0. Исключения генерации не перехватываются:
/// их обрабатывает вызывающая сторона (например, <c>GameContext.FindFirstStationSystemIndex</c>).
/// </para>
/// </remarks>
public static class StartingSystemSelector
{
    private const string SelectionSeedTag = "start-system";

    // Веса пригодности: живой умеренный мир — главный приоритет, смертельные миры — исключение.
    private const int EarthLikeHabitatWeight = 20_000;
    private const int MildHabitatWeight = 500;
    private const int HostileHabitatWeight = 40;
    private const int LethalHabitatWeight = 6;

    // Веса развития: среднее/высокое чаще, примитивное и Архитектор — редко.
    private const int PrimitiveDevelopmentWeight = 15;
    private const int LowDevelopmentWeight = 30;
    private const int MediumDevelopmentWeight = 120;
    private const int HighDevelopmentWeight = 100;
    private const int ArchitectDevelopmentWeight = 3;

    private const int WeightScale = 100;
    private const int BonusScale = 100;
    private const int OtherEarthLikeBonusPercent = 150;
    private const int OtherMildBonusPercent = 125;

    /// <summary>
    /// Выбирает стартовую систему и строит сводку старта.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Детерминированный профиль старта; никогда не <see langword="null"/>.</returns>
    public static StartProfile Select(ulong worldSeed)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, StarterNeighborhood.NeighborhoodGalaxyIndex);
        var candidates = new List<Candidate>();
        int firstStationSystem = -1;

        for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
            if (!system.HasStation)
            {
                continue;
            }

            if (firstStationSystem < 0)
            {
                firstStationSystem = systemIndex;
            }

            if (!StarterNeighborhood.Contains(system))
            {
                continue;
            }

            candidates.Add(Evaluate(worldSeed, system));
        }

        if (candidates.Count == 0)
        {
            int fallbackIndex = firstStationSystem >= 0 ? firstStationSystem : 0;
            StarSystemData fallback = StarSystemGenerator.GenerateSystem(galaxy, fallbackIndex);
            candidates.Add(Evaluate(worldSeed, fallback));
        }

        int totalWeight = 0;
        foreach (Candidate candidate in candidates)
        {
            totalWeight += candidate.Weight;
        }

        var random = new DeterministicRandom(SeedHelper.Combine(
            worldSeed,
            SelectionSeedTag,
            (ulong)StarterNeighborhood.NeighborhoodGalaxyIndex));
        int roll = random.NextInt(totalWeight);
        Candidate selected = candidates[candidates.Count - 1];
        foreach (Candidate candidate in candidates)
        {
            roll -= candidate.Weight;
            if (roll < 0)
            {
                selected = candidate;
                break;
            }
        }

        return new StartProfile(
            worldSeed,
            StarterNeighborhood.NeighborhoodGalaxyIndex,
            selected.SystemIndex,
            selected.SystemName,
            selected.PlanetIndex,
            selected.PlanetName,
            selected.Biome,
            selected.Hazard,
            selected.Habitability,
            selected.IsEarthLike,
            selected.Development,
            selected.DevelopmentLevel);
    }

    /// <summary>Возвращает русское название полосы развития для сводки HUD.</summary>
    /// <param name="band">Полоса развития.</param>
    public static string DevelopmentTitle(StartDevelopmentBand band) => band switch
    {
        StartDevelopmentBand.Primitive => "примитивное",
        StartDevelopmentBand.Low => "низкое",
        StartDevelopmentBand.Medium => "среднее",
        StartDevelopmentBand.High => "высокое",
        _ => "Архитектор",
    };

    /// <summary>Сопоставляет технологический уровень поселения полосе развития.</summary>
    /// <param name="level">Технологический уровень.</param>
    public static StartDevelopmentBand DevelopmentBandFor(SettlementTechLevel level) => level switch
    {
        SettlementTechLevel.Stone or SettlementTechLevel.Bronze => StartDevelopmentBand.Primitive,
        SettlementTechLevel.Industrial => StartDevelopmentBand.Low,
        SettlementTechLevel.Information or SettlementTechLevel.Interplanetary => StartDevelopmentBand.Medium,
        SettlementTechLevel.Stellar => StartDevelopmentBand.High,
        _ => StartDevelopmentBand.Architect,
    };

    private static Candidate Evaluate(ulong worldSeed, StarSystemData system)
    {
        // Станция хаба обращается вокруг планеты 0, поэтому профиль старта — её условия.
        PlanetData hubPlanet = PlanetGenerator.GeneratePlanet(system, 0);
        PlanetHospitabilityProfile hubProfile = PlanetHospitability.Evaluate(hubPlanet);

        bool otherEarthLike = false;
        bool otherMild = false;
        for (int planetIndex = 1; planetIndex < system.PlanetCount; planetIndex++)
        {
            PlanetHospitabilityProfile profile =
                PlanetHospitability.Evaluate(PlanetGenerator.GeneratePlanet(system, planetIndex));
            if (profile.IsEarthLike)
            {
                otherEarthLike = true;
            }
            else if (profile.Hazard == PlanetHazardClass.Mild)
            {
                otherMild = true;
            }
        }

        int bonusPercent = otherEarthLike
            ? OtherEarthLikeBonusPercent
            : otherMild ? OtherMildBonusPercent : BonusScale;

        SettlementTechLevel level = MaxSettlementTech(worldSeed, system, planetIndex: 0);
        StartDevelopmentBand band = DevelopmentBandFor(level);
        int weight = Math.Max(
            1,
            (HabitatWeight(hubProfile) * DevelopmentWeight(band) * bonusPercent)
                / (WeightScale * BonusScale));

        return new Candidate(
            system.Index,
            system.Name,
            0,
            hubPlanet.Name,
            hubPlanet.Type,
            hubProfile.Hazard,
            hubProfile.Habitability,
            hubProfile.IsEarthLike,
            band,
            level,
            weight);
    }

    private static int HabitatWeight(PlanetHospitabilityProfile profile)
    {
        if (profile.IsEarthLike)
        {
            return EarthLikeHabitatWeight;
        }

        return profile.Hazard switch
        {
            PlanetHazardClass.Mild => MildHabitatWeight,
            PlanetHazardClass.Hostile => HostileHabitatWeight,
            _ => LethalHabitatWeight,
        };
    }

    private static int DevelopmentWeight(StartDevelopmentBand band) => band switch
    {
        StartDevelopmentBand.Primitive => PrimitiveDevelopmentWeight,
        StartDevelopmentBand.Low => LowDevelopmentWeight,
        StartDevelopmentBand.Medium => MediumDevelopmentWeight,
        StartDevelopmentBand.High => HighDevelopmentWeight,
        _ => ArchitectDevelopmentWeight,
    };

    private static SettlementTechLevel MaxSettlementTech(ulong worldSeed, StarSystemData system, int planetIndex)
    {
        SettlementTechLevel level = EconomyBaselineTech(system.Economy);
        IReadOnlyList<SettlementInstance> settlements = SettlementGenerator.GenerateForPlanet(
            worldSeed,
            system.GalaxyIndex,
            system.Index,
            planetIndex);
        foreach (SettlementInstance settlement in settlements)
        {
            if ((int)settlement.TechLevel > (int)level)
            {
                level = settlement.TechLevel;
            }
        }

        return level;
    }

    private static SettlementTechLevel EconomyBaselineTech(EconomyType economy) => economy switch
    {
        // Технократия — самый развитый уклад; пиратство — самый примитивный.
        EconomyType.Technocratic => SettlementTechLevel.Stellar,
        EconomyType.Industrial => SettlementTechLevel.Interplanetary,
        EconomyType.Military => SettlementTechLevel.Information,
        EconomyType.Agricultural => SettlementTechLevel.Industrial,
        EconomyType.Religious => SettlementTechLevel.Industrial,
        _ => SettlementTechLevel.Bronze,
    };

    private sealed record Candidate(
        int SystemIndex,
        string SystemName,
        int PlanetIndex,
        string PlanetName,
        PlanetType Biome,
        PlanetHazardClass Hazard,
        int Habitability,
        bool IsEarthLike,
        StartDevelopmentBand Development,
        SettlementTechLevel DevelopmentLevel,
        int Weight);
}