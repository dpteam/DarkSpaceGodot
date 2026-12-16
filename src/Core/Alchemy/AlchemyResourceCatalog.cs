using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Профиль происхождения ресурса: редкость, предпочтительные стихии, школы и множитель ценности.
/// </summary>
/// <param name="Origin">Происхождение.</param>
/// <param name="DisplayName">Русское название происхождения.</param>
/// <param name="RarityWeights">Веса редкости в базисных пунктах (сумма 10 000).</param>
/// <param name="PreferredElements">Предпочтительные стихии.</param>
/// <param name="PreferredSchools">Предпочтительные школы.</param>
/// <param name="ValueMultiplier">Множитель ценности.</param>
/// <param name="OriginDetail">Лорная строка происхождения.</param>
public sealed record AlchemyOriginProfile(
    AlchemyOrigin Origin,
    string DisplayName,
    int[] RarityWeights,
    AlchemyElement[] PreferredElements,
    AlchemySchool[] PreferredSchools,
    double ValueMultiplier,
    string OriginDetail);

/// <summary>Определение эффекта ресурса: вид, название и диапазон силы.</summary>
/// <param name="Kind">Вид эффекта.</param>
/// <param name="Title">Русское название для UI.</param>
/// <param name="MinMagnitude01">Минимальная сила 0..1.</param>
/// <param name="MaxMagnitude01">Максимальная сила 0..1.</param>
public sealed record AlchemyEffectDefinition(
    AlchemyEffectKind Kind,
    string Title,
    double MinMagnitude01,
    double MaxMagnitude01);

/// <summary>
/// Справочные таблицы процедурных ресурсов: происхождение, биомы, редкость, эффекты и совместимость.
/// </summary>
/// <remarks>
/// Таблицы — статические readonly-данные, не зависящие от сида. Биомы используют существующий
/// <see cref="PlanetType"/>, а совместимость с инвентарём — существующие идентификаторы
/// <see cref="ItemDefs"/>; сам модуль ничего в инвентарь не добавляет.
/// </remarks>
public static class AlchemyResourceCatalog
{
    /// <summary>Сумма весов редкости в базисных пунктах.</summary>
    public const int RarityWeightTotal = 10_000;

    private const int MaxRarityIndex = 4;

    private static readonly AlchemyOriginProfile[] Profiles =
    [
        new(
            AlchemyOrigin.Planet,
            "Планета",
            [5_000, 2_800, 1_400, 600, 200],
            [AlchemyElement.Earth, AlchemyElement.Water, AlchemyElement.Metal, AlchemyElement.Air],
            [AlchemySchool.Synthesis, AlchemySchool.Reduction, AlchemySchool.Transmutation],
            1.0,
            "Планетарная кора и атмосфера"),
        new(
            AlchemyOrigin.Biome,
            "Биом",
            [4_600, 2_900, 1_600, 700, 200],
            [AlchemyElement.Wood, AlchemyElement.Water, AlchemyElement.Earth],
            [AlchemySchool.Synthesis, AlchemySchool.Purification],
            1.15,
            "Живой или агрессивный биом планеты"),
        new(
            AlchemyOrigin.Ruins,
            "Руины",
            [3_200, 3_000, 2_100, 1_200, 500],
            [AlchemyElement.Time, AlchemyElement.Void, AlchemyElement.Metal, AlchemyElement.Earth],
            [AlchemySchool.Decomposition, AlchemySchool.Reduction, AlchemySchool.Resonance],
            1.5,
            "Руины и заброшенные постройки"),
        new(
            AlchemyOrigin.Artifact,
            "Артефакт",
            [1_800, 2_700, 2_800, 1_700, 1_000],
            [AlchemyElement.Aether, AlchemyElement.Light, AlchemyElement.Time, AlchemyElement.Void],
            [AlchemySchool.Resonance, AlchemySchool.Purification],
            2.0,
            "Артефакт или аномалия"),
        new(
            AlchemyOrigin.DeepSpace,
            "Глубокий космос",
            [3_800, 3_000, 1_900, 900, 400],
            [AlchemyElement.Air, AlchemyElement.Aether, AlchemyElement.Void, AlchemyElement.Light],
            [AlchemySchool.Resonance, AlchemySchool.Decomposition],
            1.35,
            "Дрейф в глубоком космосе"),
        new(
            AlchemyOrigin.Laboratory,
            "Лаборатория",
            [4_200, 3_000, 1_600, 800, 400],
            [AlchemyElement.Fire, AlchemyElement.Water, AlchemyElement.Air, AlchemyElement.Metal],
            [AlchemySchool.Transmutation, AlchemySchool.Purification, AlchemySchool.Synthesis],
            1.25,
            "Лаборатория или алхимическая мастерская"),
    ];

    private static readonly double[] RarityBaseValues = [14.0, 45.0, 120.0, 340.0, 950.0];

    private static readonly AlchemyEffectDefinition[] EffectDefinitions =
    [
        new(AlchemyEffectKind.EnergyRestore, "Восстанавливает энергию", 0.15, 0.55),
        new(AlchemyEffectKind.RadiationShield, "Снижает дозу радиации", 0.10, 0.50),
        new(AlchemyEffectKind.Healing, "Лечит", 0.10, 0.45),
        new(AlchemyEffectKind.Toxicity, "Токсичен", 0.20, 0.80),
        new(AlchemyEffectKind.HeatResist, "Защищает от жары", 0.10, 0.50),
        new(AlchemyEffectKind.ColdResist, "Защищает от холода", 0.10, 0.50),
        new(AlchemyEffectKind.CraftBonus, "Помогает крафту", 0.10, 0.40),
        new(AlchemyEffectKind.ValueBonus, "Повышает цену", 0.05, 0.30),
        new(AlchemyEffectKind.Instability, "Нестабилен", 0.20, 0.90),
        new(AlchemyEffectKind.Glow, "Светится", 0.10, 0.60),
        new(AlchemyEffectKind.TimeDilation, "Искажает время", 0.10, 0.40),
        new(AlchemyEffectKind.Luck, "Приносит удачу", 0.05, 0.35),
    ];

    /// <summary>Все профили происхождения в порядке перечисления.</summary>
    public static IReadOnlyList<AlchemyOriginProfile> AllProfiles => Profiles;

    /// <summary>Все определения эффектов.</summary>
    public static IReadOnlyList<AlchemyEffectDefinition> AllEffectDefinitions => EffectDefinitions;

    /// <summary>Возвращает профиль происхождения.</summary>
    /// <param name="origin">Происхождение.</param>
    /// <exception cref="AlchemyException">Происхождение отсутствует в каталоге.</exception>
    public static AlchemyOriginProfile GetProfile(AlchemyOrigin origin)
    {
        int index = (int)origin;
        if (index < 0 || index >= Profiles.Length)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                $"Происхождение {(int)origin} отсутствует в каталоге.");
        }

        return Profiles[index];
    }

    /// <summary>Возвращает базовую ценность редкости, кредиты.</summary>
    /// <param name="rarity">Редкость.</param>
    public static double BaseValue(AlchemyRarity rarity)
    {
        int index = Math.Clamp((int)rarity, 0, RarityBaseValues.Length - 1);
        return RarityBaseValues[index];
    }

    /// <summary>Возвращает предпочтительные стихии биома.</summary>
    /// <param name="biome">Тип планеты.</param>
    public static IReadOnlyList<AlchemyElement> BiomeElements(PlanetType biome) => biome switch
    {
        PlanetType.Rocky => [AlchemyElement.Earth, AlchemyElement.Metal, AlchemyElement.Air],
        PlanetType.GasGiant => [AlchemyElement.Air, AlchemyElement.Aether, AlchemyElement.Lightning],
        PlanetType.Ice => [AlchemyElement.Ice, AlchemyElement.Water, AlchemyElement.Air],
        PlanetType.Oceanic => [AlchemyElement.Water, AlchemyElement.Wood, AlchemyElement.Earth],
        PlanetType.Volcanic => [AlchemyElement.Fire, AlchemyElement.Earth, AlchemyElement.Metal],
        PlanetType.Toxic => [AlchemyElement.Void, AlchemyElement.Wood, AlchemyElement.Water],
        PlanetType.Radioactive => [AlchemyElement.Metal, AlchemyElement.Fire, AlchemyElement.Void],
        PlanetType.Desert => [AlchemyElement.Earth, AlchemyElement.Air, AlchemyElement.Fire],
        PlanetType.Jungle => [AlchemyElement.Wood, AlchemyElement.Water, AlchemyElement.Light],
        PlanetType.Exotic => [AlchemyElement.Aether, AlchemyElement.Light, AlchemyElement.Void],
        _ => [AlchemyElement.Earth, AlchemyElement.Water, AlchemyElement.Air],
    };

    /// <summary>Возвращает русское название биома.</summary>
    /// <param name="biome">Тип планеты.</param>
    public static string BiomeDisplayName(PlanetType biome) => biome switch
    {
        PlanetType.Rocky => "Каменистый мир",
        PlanetType.GasGiant => "Газовый гигант",
        PlanetType.Ice => "Ледяной мир",
        PlanetType.Oceanic => "Океанический мир",
        PlanetType.Volcanic => "Вулканический мир",
        PlanetType.Toxic => "Токсичный мир",
        PlanetType.Radioactive => "Радиоактивный мир",
        PlanetType.Desert => "Пустынный мир",
        PlanetType.Jungle => "Джунглевый мир",
        PlanetType.Exotic => "Экзотический мир",
        _ => "Неизвестный мир",
    };

    /// <summary>Возвращает совместимый предмет инвентаря для стихии (0 — прямого предмета нет).</summary>
    /// <param name="element">Стихия.</param>
    public static int ElementItemId(AlchemyElement element) => element switch
    {
        AlchemyElement.Air => ItemDefs.RareGasesId,
        AlchemyElement.Earth => ItemDefs.StoneId,
        AlchemyElement.Fire => ItemDefs.SulfurId,
        AlchemyElement.Water => ItemDefs.WaterId,
        AlchemyElement.Aether => ItemDefs.ExoticElementsId,
        AlchemyElement.Metal => ItemDefs.IronOreId,
        AlchemyElement.Wood => ItemDefs.WoodId,
        AlchemyElement.Ice => ItemDefs.IceId,
        AlchemyElement.Light => ItemDefs.CrystalsId,
        AlchemyElement.Void => ItemDefs.IsotopesId,
        AlchemyElement.Time => ItemDefs.ExoticElementsId,
        AlchemyElement.Lightning => ItemDefs.QuartzId,
        _ => 0,
    };

    /// <summary>Возвращает подходящие агрегатные состояния для школы.</summary>
    /// <param name="school">Алхимическая школа.</param>
    public static IReadOnlyList<AlchemyForm> FormsForSchool(AlchemySchool school) => school switch
    {
        AlchemySchool.Transmutation => [AlchemyForm.Ingot, AlchemyForm.Crystal, AlchemyForm.Essence],
        AlchemySchool.Reduction => [AlchemyForm.Liquid, AlchemyForm.Powder, AlchemyForm.Essence],
        AlchemySchool.Purification => [AlchemyForm.Essence, AlchemyForm.Crystal, AlchemyForm.Liquid],
        AlchemySchool.Decomposition => [AlchemyForm.Powder, AlchemyForm.Gas, AlchemyForm.Resin],
        AlchemySchool.Synthesis => [AlchemyForm.Resin, AlchemyForm.Crystal, AlchemyForm.Powder],
        AlchemySchool.Resonance => [AlchemyForm.Plasma, AlchemyForm.Essence, AlchemyForm.Gas],
        _ => [AlchemyForm.Powder, AlchemyForm.Crystal, AlchemyForm.Liquid],
    };

    /// <summary>
    /// Возвращает пул эффектов школы и стихии в фиксированном порядке (без дублей).
    /// </summary>
    /// <param name="school">Школа.</param>
    /// <param name="element">Стихия-результат.</param>
    public static IReadOnlyList<AlchemyEffectDefinition> EffectsFor(AlchemySchool school, AlchemyElement element)
    {
        var result = new List<AlchemyEffectDefinition>(4);
        AddSchoolEffects(result, school);
        AlchemyEffectKind elementKind = ElementEffect(element);
        if (elementKind != AlchemyEffectKind.None)
        {
            AddEffect(result, elementKind);
        }

        return result;
    }

    /// <summary>Возвращает вес редкости из профиля в базисных пунктах.</summary>
    /// <param name="profile">Профиль происхождения.</param>
    /// <param name="rarity">Редкость.</param>
    public static int RarityWeight(AlchemyOriginProfile profile, AlchemyRarity rarity)
    {
        ArgumentNullException.ThrowIfNull(profile);
        int index = Math.Clamp((int)rarity, 0, profile.RarityWeights.Length - 1);
        return profile.RarityWeights[index];
    }

    /// <summary>Выбирает редкость по броску 0..9999 и профилю происхождения.</summary>
    /// <param name="profile">Профиль происхождения.</param>
    /// <param name="basisPoints">Бросок 0..9999.</param>
    public static AlchemyRarity PickRarity(AlchemyOriginProfile profile, int basisPoints)
    {
        ArgumentNullException.ThrowIfNull(profile);
        int roll = Math.Clamp(basisPoints, 0, RarityWeightTotal - 1);
        int accumulated = 0;
        for (int i = 0; i < profile.RarityWeights.Length; i++)
        {
            accumulated += profile.RarityWeights[i];
            if (roll < accumulated)
            {
                return (AlchemyRarity)i;
            }
        }

        return AlchemyRarity.Common;
    }

    /// <summary>Повышает редкость на указанное число ступеней с ограничением каталога.</summary>
    /// <param name="rarity">Исходная редкость.</param>
    /// <param name="steps">Сдвиг (может быть отрицательным).</param>
    public static AlchemyRarity ShiftRarity(AlchemyRarity rarity, int steps)
        => (AlchemyRarity)Math.Clamp((int)rarity + steps, 0, MaxRarityIndex);

    /// <summary>Возвращает определение эффекта по виду.</summary>
    /// <param name="kind">Вид эффекта.</param>
    public static AlchemyEffectDefinition? FindEffect(AlchemyEffectKind kind)
    {
        for (int i = 0; i < EffectDefinitions.Length; i++)
        {
            if (EffectDefinitions[i].Kind == kind)
            {
                return EffectDefinitions[i];
            }
        }

        return null;
    }

    private static AlchemyEffectKind ElementEffect(AlchemyElement element) => element switch
    {
        AlchemyElement.Earth => AlchemyEffectKind.CraftBonus,
        AlchemyElement.Fire => AlchemyEffectKind.HeatResist,
        AlchemyElement.Water => AlchemyEffectKind.Healing,
        AlchemyElement.Air => AlchemyEffectKind.Luck,
        AlchemyElement.Aether => AlchemyEffectKind.Glow,
        AlchemyElement.Metal => AlchemyEffectKind.CraftBonus,
        AlchemyElement.Wood => AlchemyEffectKind.Healing,
        AlchemyElement.Ice => AlchemyEffectKind.ColdResist,
        AlchemyElement.Light => AlchemyEffectKind.RadiationShield,
        AlchemyElement.Void => AlchemyEffectKind.Instability,
        AlchemyElement.Time => AlchemyEffectKind.TimeDilation,
        AlchemyElement.Lightning => AlchemyEffectKind.EnergyRestore,
        _ => AlchemyEffectKind.None,
    };

    private static void AddSchoolEffects(List<AlchemyEffectDefinition> result, AlchemySchool school)
    {
        switch (school)
        {
            case AlchemySchool.Transmutation:
                AddEffect(result, AlchemyEffectKind.CraftBonus);
                AddEffect(result, AlchemyEffectKind.ValueBonus);
                AddEffect(result, AlchemyEffectKind.Instability);
                break;
            case AlchemySchool.Reduction:
                AddEffect(result, AlchemyEffectKind.EnergyRestore);
                AddEffect(result, AlchemyEffectKind.Toxicity);
                break;
            case AlchemySchool.Purification:
                AddEffect(result, AlchemyEffectKind.Healing);
                AddEffect(result, AlchemyEffectKind.RadiationShield);
                AddEffect(result, AlchemyEffectKind.Glow);
                break;
            case AlchemySchool.Decomposition:
                AddEffect(result, AlchemyEffectKind.Toxicity);
                AddEffect(result, AlchemyEffectKind.Instability);
                break;
            case AlchemySchool.Synthesis:
                AddEffect(result, AlchemyEffectKind.HeatResist);
                AddEffect(result, AlchemyEffectKind.ColdResist);
                AddEffect(result, AlchemyEffectKind.CraftBonus);
                break;
            case AlchemySchool.Resonance:
                AddEffect(result, AlchemyEffectKind.Luck);
                AddEffect(result, AlchemyEffectKind.TimeDilation);
                AddEffect(result, AlchemyEffectKind.Glow);
                break;
        }
    }

    private static void AddEffect(List<AlchemyEffectDefinition> result, AlchemyEffectKind kind)
    {
        for (int i = 0; i < result.Count; i++)
        {
            if (result[i].Kind == kind)
            {
                return;
            }
        }

        AlchemyEffectDefinition? definition = FindEffect(kind);
        if (definition is not null)
        {
            result.Add(definition);
        }
    }
}