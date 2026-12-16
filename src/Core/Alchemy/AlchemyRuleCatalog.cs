using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Каталог базовых алхимических правил Phase 0 (20 правил, фиксированный порядок).
/// </summary>
/// <remarks>
/// <para>
/// Каждая неупорядоченная пара стихий встречается не более одного раза; поиск
/// <see cref="FindForPair"/> принимает аргументы в любом порядке. Порядок массива —
/// часть детерминизма: движок и тесты обходят правила именно в нём.
/// </para>
/// <para>
/// Правила покрывают снижение (редукцию), очистку, разложение, синтез и трансмутацию.
/// Рискованные правила (Пустота/Время/двойной Огонь) имеют ненулевой шанс взрыва и
/// набор побочных эффектов, который срабатывает при неудачном броске.
/// </para>
/// </remarks>
public static class AlchemyRuleCatalog
{
    private static readonly AlchemyRule[] Rules =
    [
        new AlchemyRule
        {
            Id = "air-fire-spark",
            DisplayName = "Искра в сухом воздухе",
            First = AlchemyElement.Air,
            Second = AlchemyElement.Fire,
            Output = AlchemyElement.Lightning,
            School = AlchemySchool.Synthesis,
            MinTemperatureK = 480.0,
            MaxTemperatureK = 2_400.0,
            MinPressureKPa = 90.0,
            CatalystId = "quartz-focus",
            MinEnergy01 = 0.35,
            MinPurity01 = 0.40,
            BaseSuccessChance01 = 0.72,
            Risk01 = 0.18,
            ExplosionRisk01 = 0.02,
            QualityBonus = 0.05,
            RarityShift = 0,
            SideEffectIds = ["sparks", "ozone"],
        },
        new AlchemyRule
        {
            Id = "air-water-frost",
            DisplayName = "Дыхание инея",
            First = AlchemyElement.Air,
            Second = AlchemyElement.Water,
            Output = AlchemyElement.Ice,
            School = AlchemySchool.Synthesis,
            MinTemperatureK = 60.0,
            MaxTemperatureK = 273.0,
            MinPressureKPa = 50.0,
            MinEnergy01 = 0.05,
            MinPurity01 = 0.30,
            BaseSuccessChance01 = 0.90,
            Risk01 = 0.05,
            ExplosionRisk01 = 0.0,
            QualityBonus = 0.0,
            RarityShift = 0,
            SideEffectIds = ["condensation"],
        },
        new AlchemyRule
        {
            Id = "air-earth-dust",
            DisplayName = "Пыль в пустоте",
            First = AlchemyElement.Air,
            Second = AlchemyElement.Earth,
            Output = AlchemyElement.Void,
            School = AlchemySchool.Decomposition,
            MinTemperatureK = 120.0,
            MaxTemperatureK = 900.0,
            MinPressureKPa = 30.0,
            MinEnergy01 = 0.25,
            MinPurity01 = 0.20,
            BaseSuccessChance01 = 0.55,
            Risk01 = 0.25,
            ExplosionRisk01 = 0.01,
            QualityBonus = -0.05,
            RarityShift = 0,
            SideEffectIds = ["dust-cloud", "static"],
        },
        new AlchemyRule
        {
            Id = "air-aether-halo",
            DisplayName = "Ореол разрежения",
            First = AlchemyElement.Air,
            Second = AlchemyElement.Aether,
            Output = AlchemyElement.Light,
            School = AlchemySchool.Purification,
            MinTemperatureK = 300.0,
            MaxTemperatureK = 1_600.0,
            MinPressureKPa = 101.325,
            CatalystId = "prism-array",
            MinEnergy01 = 0.40,
            MinPurity01 = 0.65,
            BaseSuccessChance01 = 0.60,
            Risk01 = 0.12,
            ExplosionRisk01 = 0.02,
            QualityBonus = 0.05,
            RarityShift = 1,
            SideEffectIds = ["blind-flash"],
        },
        new AlchemyRule
        {
            Id = "air-metal-conduction",
            DisplayName = "Песня проводов",
            First = AlchemyElement.Air,
            Second = AlchemyElement.Metal,
            Output = AlchemyElement.Lightning,
            School = AlchemySchool.Transmutation,
            MinTemperatureK = 700.0,
            MaxTemperatureK = 3_000.0,
            MinPressureKPa = 101.325,
            CatalystId = "copper-coil",
            MinEnergy01 = 0.50,
            MinPurity01 = 0.50,
            BaseSuccessChance01 = 0.58,
            Risk01 = 0.20,
            ExplosionRisk01 = 0.04,
            QualityBonus = 0.0,
            RarityShift = 0,
            SideEffectIds = ["arc-burn", "ozone"],
        },
        new AlchemyRule
        {
            Id = "earth-fire-forge",
            DisplayName = "Ковка руды",
            First = AlchemyElement.Earth,
            Second = AlchemyElement.Fire,
            Output = AlchemyElement.Metal,
            School = AlchemySchool.Transmutation,
            MinTemperatureK = 900.0,
            MaxTemperatureK = 2_600.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.45,
            MinPurity01 = 0.45,
            BaseSuccessChance01 = 0.70,
            Risk01 = 0.15,
            ExplosionRisk01 = 0.03,
            QualityBonus = 0.05,
            RarityShift = 0,
            SideEffectIds = ["slag", "smoke"],
        },
        new AlchemyRule
        {
            Id = "earth-water-sprout",
            DisplayName = "Росток в иле",
            First = AlchemyElement.Earth,
            Second = AlchemyElement.Water,
            Output = AlchemyElement.Wood,
            School = AlchemySchool.Synthesis,
            MinTemperatureK = 275.0,
            MaxTemperatureK = 340.0,
            MinPressureKPa = 80.0,
            MinEnergy01 = 0.10,
            MinPurity01 = 0.40,
            BaseSuccessChance01 = 0.85,
            Risk01 = 0.06,
            ExplosionRisk01 = 0.0,
            QualityBonus = 0.05,
            RarityShift = 0,
            SideEffectIds = ["mold"],
        },
        new AlchemyRule
        {
            Id = "earth-ice-thaw",
            DisplayName = "Оттаявшая память",
            First = AlchemyElement.Earth,
            Second = AlchemyElement.Ice,
            Output = AlchemyElement.Water,
            School = AlchemySchool.Reduction,
            MinTemperatureK = 273.0,
            MaxTemperatureK = 400.0,
            MinPressureKPa = 60.0,
            MinEnergy01 = 0.15,
            MinPurity01 = 0.30,
            BaseSuccessChance01 = 0.90,
            Risk01 = 0.04,
            ExplosionRisk01 = 0.0,
            QualityBonus = 0.0,
            RarityShift = 0,
            SideEffectIds = ["mud"],
        },
        new AlchemyRule
        {
            Id = "earth-aether-geode",
            DisplayName = "Жеода тонкого света",
            First = AlchemyElement.Earth,
            Second = AlchemyElement.Aether,
            Output = AlchemyElement.Light,
            School = AlchemySchool.Purification,
            MinTemperatureK = 500.0,
            MaxTemperatureK = 2_000.0,
            MinPressureKPa = 101.325,
            CatalystId = "prism-array",
            MinEnergy01 = 0.50,
            MinPurity01 = 0.70,
            BaseSuccessChance01 = 0.55,
            Risk01 = 0.15,
            ExplosionRisk01 = 0.02,
            QualityBonus = 0.10,
            RarityShift = 1,
            SideEffectIds = ["blind-flash", "crystal-shards"],
        },
        new AlchemyRule
        {
            Id = "fire-water-aether",
            DisplayName = "Пар за пределы вещества",
            First = AlchemyElement.Fire,
            Second = AlchemyElement.Water,
            Output = AlchemyElement.Aether,
            School = AlchemySchool.Reduction,
            MinTemperatureK = 350.0,
            MaxTemperatureK = 900.0,
            MinPressureKPa = 120.0,
            CatalystId = "silver-vessel",
            MinEnergy01 = 0.30,
            MinPurity01 = 0.55,
            BaseSuccessChance01 = 0.65,
            Risk01 = 0.10,
            ExplosionRisk01 = 0.02,
            QualityBonus = 0.05,
            RarityShift = 1,
            SideEffectIds = ["scald", "whistling-flask"],
        },
        new AlchemyRule
        {
            Id = "fire-metal-glare",
            DisplayName = "Слепящий расплав",
            First = AlchemyElement.Fire,
            Second = AlchemyElement.Metal,
            Output = AlchemyElement.Light,
            School = AlchemySchool.Transmutation,
            MinTemperatureK = 1_500.0,
            MaxTemperatureK = 4_000.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.70,
            MinPurity01 = 0.60,
            BaseSuccessChance01 = 0.50,
            Risk01 = 0.25,
            ExplosionRisk01 = 0.05,
            QualityBonus = 0.05,
            RarityShift = 1,
            SideEffectIds = ["glare", "slag"],
        },
        new AlchemyRule
        {
            Id = "fire-wood-ash",
            DisplayName = "Пепел и только пепел",
            First = AlchemyElement.Fire,
            Second = AlchemyElement.Wood,
            Output = AlchemyElement.Earth,
            School = AlchemySchool.Decomposition,
            MinTemperatureK = 400.0,
            MaxTemperatureK = 1_200.0,
            MinPressureKPa = 80.0,
            MinEnergy01 = 0.05,
            MinPurity01 = 0.20,
            BaseSuccessChance01 = 0.90,
            Risk01 = 0.08,
            ExplosionRisk01 = 0.0,
            QualityBonus = -0.05,
            RarityShift = 0,
            SideEffectIds = ["soot"],
        },
        new AlchemyRule
        {
            Id = "fire-ice-steam",
            DisplayName = "Сдача льда",
            First = AlchemyElement.Fire,
            Second = AlchemyElement.Ice,
            Output = AlchemyElement.Water,
            School = AlchemySchool.Reduction,
            MinTemperatureK = 273.0,
            MaxTemperatureK = 600.0,
            MinPressureKPa = 101.325,
            MinEnergy01 = 0.10,
            MinPurity01 = 0.30,
            BaseSuccessChance01 = 0.92,
            Risk01 = 0.03,
            ExplosionRisk01 = 0.0,
            QualityBonus = 0.0,
            RarityShift = 0,
            SideEffectIds = ["condensation"],
        },
        new AlchemyRule
        {
            Id = "fire-void-glimpse",
            DisplayName = "Взгляд сквозь пустоту",
            First = AlchemyElement.Fire,
            Second = AlchemyElement.Void,
            Output = AlchemyElement.Time,
            School = AlchemySchool.Resonance,
            MinTemperatureK = 2_000.0,
            MaxTemperatureK = 6_000.0,
            MinPressureKPa = 200.0,
            CatalystId = "void-lens",
            MinEnergy01 = 0.90,
            MinPurity01 = 0.80,
            BaseSuccessChance01 = 0.35,
            Risk01 = 0.40,
            ExplosionRisk01 = 0.10,
            QualityBonus = 0.15,
            RarityShift = 2,
            SideEffectIds = ["time-echo", "void-burn"],
        },
        new AlchemyRule
        {
            Id = "fire-fire-star",
            DisplayName = "Малый синтез звезды",
            First = AlchemyElement.Fire,
            Second = AlchemyElement.Fire,
            Output = AlchemyElement.Light,
            School = AlchemySchool.Purification,
            MinTemperatureK = 3_000.0,
            MaxTemperatureK = 8_000.0,
            MinPressureKPa = 150.0,
            MinEnergy01 = 0.80,
            MinPurity01 = 0.75,
            BaseSuccessChance01 = 0.45,
            Risk01 = 0.30,
            ExplosionRisk01 = 0.12,
            QualityBonus = 0.10,
            RarityShift = 1,
            SideEffectIds = ["flare", "scorch"],
        },
        new AlchemyRule
        {
            Id = "water-light-glow",
            DisplayName = "Блик на воде",
            First = AlchemyElement.Water,
            Second = AlchemyElement.Light,
            Output = AlchemyElement.Aether,
            School = AlchemySchool.Purification,
            MinTemperatureK = 280.0,
            MaxTemperatureK = 900.0,
            MinPressureKPa = 101.325,
            CatalystId = "prism-array",
            MinEnergy01 = 0.35,
            MinPurity01 = 0.60,
            BaseSuccessChance01 = 0.62,
            Risk01 = 0.10,
            ExplosionRisk01 = 0.01,
            QualityBonus = 0.05,
            RarityShift = 1,
            SideEffectIds = ["glare"],
        },
        new AlchemyRule
        {
            Id = "water-lightning-split",
            DisplayName = "Разложение вспышкой",
            First = AlchemyElement.Water,
            Second = AlchemyElement.Lightning,
            Output = AlchemyElement.Air,
            School = AlchemySchool.Decomposition,
            MinTemperatureK = 400.0,
            MaxTemperatureK = 1_500.0,
            MinPressureKPa = 101.325,
            CatalystId = "copper-coil",
            MinEnergy01 = 0.55,
            MinPurity01 = 0.40,
            BaseSuccessChance01 = 0.60,
            Risk01 = 0.22,
            ExplosionRisk01 = 0.06,
            QualityBonus = 0.0,
            RarityShift = 0,
            SideEffectIds = ["steam-burst", "shock"],
        },
        new AlchemyRule
        {
            Id = "light-void-echo",
            DisplayName = "Эхо в пустоте",
            First = AlchemyElement.Light,
            Second = AlchemyElement.Void,
            Output = AlchemyElement.Time,
            School = AlchemySchool.Resonance,
            MinTemperatureK = 1_200.0,
            MaxTemperatureK = 4_000.0,
            MinPressureKPa = 180.0,
            CatalystId = "void-lens",
            MinEnergy01 = 0.85,
            MinPurity01 = 0.70,
            BaseSuccessChance01 = 0.40,
            Risk01 = 0.35,
            ExplosionRisk01 = 0.08,
            QualityBonus = 0.10,
            RarityShift = 2,
            SideEffectIds = ["echo", "unravel"],
        },
        new AlchemyRule
        {
            Id = "metal-lightning-charge",
            DisplayName = "Заряд проводника",
            First = AlchemyElement.Metal,
            Second = AlchemyElement.Lightning,
            Output = AlchemyElement.Light,
            School = AlchemySchool.Transmutation,
            MinTemperatureK = 800.0,
            MaxTemperatureK = 3_500.0,
            MinPressureKPa = 101.325,
            CatalystId = "copper-coil",
            MinEnergy01 = 0.60,
            MinPurity01 = 0.50,
            BaseSuccessChance01 = 0.55,
            Risk01 = 0.20,
            ExplosionRisk01 = 0.05,
            QualityBonus = 0.05,
            RarityShift = 1,
            SideEffectIds = ["arc-flash", "melted-insulation"],
        },
        new AlchemyRule
        {
            Id = "time-metal-fossil",
            DisplayName = "Окаменение металла",
            First = AlchemyElement.Time,
            Second = AlchemyElement.Metal,
            Output = AlchemyElement.Earth,
            School = AlchemySchool.Decomposition,
            MinTemperatureK = 200.0,
            MaxTemperatureK = 1_200.0,
            MinPressureKPa = 150.0,
            CatalystId = "hourglass",
            MinEnergy01 = 0.80,
            MinPurity01 = 0.50,
            BaseSuccessChance01 = 0.40,
            Risk01 = 0.30,
            ExplosionRisk01 = 0.0,
            QualityBonus = 0.05,
            RarityShift = 1,
            SideEffectIds = ["dust-aging", "metal-fatigue"],
        },
    ];

    /// <summary>Все правила в фиксированном порядке каталога.</summary>
    public static IReadOnlyList<AlchemyRule> All => Rules;

    /// <summary>Ищет правило по идентификатору (точное совпадение).</summary>
    /// <param name="id">Идентификатор правила.</param>
    /// <returns>Правило или <see langword="null"/>.</returns>
    public static AlchemyRule? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Rules.Length; i++)
        {
            if (string.Equals(Rules[i].Id, id, StringComparison.Ordinal))
            {
                return Rules[i];
            }
        }

        return null;
    }

    /// <summary>Ищет правило для пары стихий (порядок аргументов не важен).</summary>
    /// <param name="first">Первая стихия.</param>
    /// <param name="second">Вторая стихия.</param>
    /// <returns>Правило или <see langword="null"/>, если пара не описана.</returns>
    public static AlchemyRule? FindForPair(AlchemyElement first, AlchemyElement second)
    {
        for (int i = 0; i < Rules.Length; i++)
        {
            if (Rules[i].MatchesPair(first, second))
            {
                return Rules[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает правила выбранной школы в порядке каталога.</summary>
    /// <param name="school">Алхимическая школа.</param>
    public static IReadOnlyList<AlchemyRule> BySchool(AlchemySchool school)
    {
        var result = new List<AlchemyRule>();
        for (int i = 0; i < Rules.Length; i++)
        {
            if (Rules[i].School == school)
            {
                result.Add(Rules[i]);
            }
        }

        return result;
    }
}