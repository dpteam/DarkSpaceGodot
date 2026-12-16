using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Химический вид (газ, пар или аэрозоль) в составе атмосферы планеты.</summary>
public enum AtmosphereSpecies
{
    /// <summary>Молекулярный водород (H2).</summary>
    H2 = 0,

    /// <summary>Гелий (He).</summary>
    He = 1,

    /// <summary>Метан (CH4).</summary>
    CH4 = 2,

    /// <summary>Аммиак (NH3).</summary>
    NH3 = 3,

    /// <summary>Водяной пар (H2O).</summary>
    H2O = 4,

    /// <summary>Неон (Ne).</summary>
    Ne = 5,

    /// <summary>Фтороводород (HF).</summary>
    HF = 6,

    /// <summary>Оксид углерода / угарный газ (CO).</summary>
    CO = 7,

    /// <summary>Молекулярный азот (N2).</summary>
    N2 = 8,

    /// <summary>Молекулярный кислород (O2).</summary>
    O2 = 9,

    /// <summary>Сероводород (H2S).</summary>
    H2S = 10,

    /// <summary>Хлороводород (HCl).</summary>
    HCl = 11,

    /// <summary>Аргон (Ar).</summary>
    Ar = 12,

    /// <summary>Углекислый газ (CO2).</summary>
    CO2 = 13,

    /// <summary>Диоксид азота (NO2).</summary>
    NO2 = 14,

    /// <summary>Озон (O3).</summary>
    O3 = 15,

    /// <summary>Сернистый газ / диоксид серы (SO2).</summary>
    SO2 = 16,

    /// <summary>Молекулярный хлор (Cl2).</summary>
    Cl2 = 17,

    /// <summary>Пары силикатов (эффективный состав SiO2).</summary>
    SilicateVapor = 18,

    /// <summary>Пары металлов (эффективный состав Fe).</summary>
    MetalVapor = 19,

    /// <summary>Пары/капли серной кислоты (H2SO4).</summary>
    H2SO4 = 20,

    /// <summary>Криптон (Kr).</summary>
    Kr = 21,

    /// <summary>Ксенон (Xe).</summary>
    Xe = 22,

    /// <summary>Радон (Rn, радиоактивный тяжёлый газ).</summary>
    Rn = 23,

    /// <summary>Взвешенная пыль (аэрозоль; доля — эффективная оптическая доля взвеси).</summary>
    Dust = 24,

    /// <summary>Вулканический пепел (аэрозоль; доля — эффективная оптическая доля взвеси).</summary>
    Ash = 25,
}

/// <summary>Справочные физико-химические и санитарные свойства вида атмосферы.</summary>
/// <param name="Species">Вид.</param>
/// <param name="Formula">Химическая формула (латиница, ASCII).</param>
/// <param name="NameRu">Русское название.</param>
/// <param name="MolarMassGPerMol">Молярная масса, г/моль.</param>
/// <param name="AdiabaticIndex">Показатель адиабаты γ (для смеси усредняется по молям).</param>
/// <param name="RayleighWeight">Относительное рэлеевское рассеяние на молекулу (N2 = 1; у аэрозолей 0).</param>
/// <param name="HazeWeight">Относительная оптическая эффективность газовой дымки на единицу молярной доли.</param>
/// <param name="HazeTint">Оттенок дымки, даваемый этим видом.</param>
/// <param name="ToxicityLimitKPa">Предельное парциальное давление для дыхания, кПа (0 — токсического предела нет).</param>
/// <param name="ToxicityWeight">Вклад в индекс токсичности при многократном превышении предела (0..1).</param>
/// <param name="CorrosivityWeight">Вклад в коррозивность на единицу (доля × атмосфер).</param>
/// <param name="RespiratoryBurnWeight">Вклад в ожог дыхательных путей на единицу эффективной доли.</param>
/// <param name="GreenhouseWeight">Относительный парниковый вес на моль (калибровка по CO2, H2O, CH4, SO2).</param>
/// <param name="UltravioletWeight">Вклад в поглощение ультрафиолета на единицу доли.</param>
/// <param name="IsCondensable">Способен конденсироваться в облака/осадки в подходящих условиях.</param>
/// <param name="IsAerosol">Аэрозоль (пыль/пепел); учитывается по массе столба, а не как газ.</param>
public sealed record AtmosphereSpeciesInfo(
    AtmosphereSpecies Species,
    string Formula,
    string NameRu,
    double MolarMassGPerMol,
    double AdiabaticIndex,
    double RayleighWeight,
    double HazeWeight,
    AtmosphereColor HazeTint,
    double ToxicityLimitKPa,
    double ToxicityWeight,
    double CorrosivityWeight,
    double RespiratoryBurnWeight,
    double GreenhouseWeight,
    double UltravioletWeight,
    bool IsCondensable,
    bool IsAerosol);

/// <summary>
/// Детерминированная таблица свойств видов атмосферы (молярные массы, оптические, токсические и парниковые веса).
/// </summary>
/// <remarks>
/// Все значения — константные справочные данные (порядок величины: Земля, Венера, Марс, Титан).
/// Таблица не зависит от состояния, времени и платформы.
/// </remarks>
public static class AtmosphereSpeciesTable
{
    /// <summary>Массовый коэффициент экстинкции пыли, м²/кг (калибровка: марсианская пылевая дымка).</summary>
    public const double DustMassExtinctionM2PerKg = 0.8;

    /// <summary>Массовый коэффициент экстинкции вулканического пепла, м²/кг.</summary>
    public const double AshMassExtinctionM2PerKg = 0.045;

    private static readonly AtmosphereSpeciesInfo[] Table =
    {
        new(AtmosphereSpecies.H2, "H2", "молекулярный водород", 2.016, 1.41, 0.25, 0.12, new AtmosphereColor(0.85, 0.90, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.He, "He", "гелий", 4.0026, 1.667, 0.08, 0.12, new AtmosphereColor(0.85, 0.90, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.CH4, "CH4", "метан", 16.043, 1.31, 1.65, 8.0, new AtmosphereColor(0.95, 0.62, 0.25),
            50.0, 0.10, 0.0, 0.5, 8.0, 0.5, true, false),
        new(AtmosphereSpecies.NH3, "NH3", "аммиак", 17.031, 1.31, 1.55, 3.0, new AtmosphereColor(0.92, 0.90, 0.80),
            0.003, 0.60, 150.0, 300.0, 12.0, 500.0, true, false),
        new(AtmosphereSpecies.H2O, "H2O", "водяной пар", 18.015, 1.33, 1.25, 0.35, new AtmosphereColor(0.92, 0.96, 1.0),
            0.0, 0.0, 0.0, 0.0, 150.0, 0.5, true, false),
        new(AtmosphereSpecies.Ne, "Ne", "неон", 20.18, 1.667, 0.35, 0.12, new AtmosphereColor(0.85, 0.90, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.HF, "HF", "фтороводород", 20.006, 1.38, 0.8, 0.6, new AtmosphereColor(0.90, 0.94, 0.90),
            0.0003, 0.95, 3000.0, 8000.0, 15.0, 200.0, false, false),
        new(AtmosphereSpecies.CO, "CO", "угарный газ (CO)", 28.01, 1.4, 1.0, 0.2, new AtmosphereColor(0.85, 0.88, 0.92),
            0.02, 0.90, 0.0, 20.0, 2.0, 0.0, false, false),
        new(AtmosphereSpecies.N2, "N2", "азот", 28.014, 1.4, 1.0, 0.15, new AtmosphereColor(0.86, 0.92, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.O2, "O2", "кислород", 31.998, 1.4, 1.02, 0.15, new AtmosphereColor(0.86, 0.92, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 2.0, false, false),
        new(AtmosphereSpecies.H2S, "H2S", "сероводород", 34.08, 1.33, 2.1, 1.2, new AtmosphereColor(0.96, 0.88, 0.55),
            0.001, 0.90, 300.0, 3000.0, 25.0, 500.0, false, false),
        new(AtmosphereSpecies.HCl, "HCl", "хлороводород", 36.458, 1.4, 1.5, 0.8, new AtmosphereColor(0.92, 0.94, 0.86),
            0.0007, 0.80, 1500.0, 4000.0, 8.0, 200.0, false, false),
        new(AtmosphereSpecies.Ar, "Ar", "аргон", 39.948, 1.667, 0.92, 0.15, new AtmosphereColor(0.86, 0.92, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.CO2, "CO2", "углекислый газ", 44.009, 1.30, 1.5, 0.7, new AtmosphereColor(0.93, 0.82, 0.58),
            1.0, 0.95, 0.5, 1.0, 4.0, 0.05, false, false),
        new(AtmosphereSpecies.NO2, "NO2", "диоксид азота", 46.0055, 1.30, 2.6, 4.0, new AtmosphereColor(0.86, 0.55, 0.36),
            0.0002, 0.90, 300.0, 5000.0, 30.0, 10000.0, false, false),
        new(AtmosphereSpecies.O3, "O3", "озон", 47.998, 1.28, 2.2, 2.0, new AtmosphereColor(0.75, 0.86, 1.0),
            0.00002, 0.80, 0.0, 2000.0, 400.0, 75000000.0, false, false),
        new(AtmosphereSpecies.SO2, "SO2", "сернистый газ (SO2)", 64.066, 1.25, 2.6, 2.0, new AtmosphereColor(0.98, 0.86, 0.45),
            0.0005, 0.85, 600.0, 7000.0, 20.0, 20000.0, true, false),
        new(AtmosphereSpecies.Cl2, "Cl2", "хлор", 70.9, 1.36, 3.4, 6.0, new AtmosphereColor(0.62, 0.86, 0.28),
            0.0001, 0.95, 1200.0, 6000.0, 20.0, 5000.0, false, false),
        new(AtmosphereSpecies.SilicateVapor, "SiO2", "пары силикатов", 60.084, 1.2, 2.0, 12.0, new AtmosphereColor(0.62, 0.55, 0.50),
            0.0001, 0.85, 30.0, 300.0, 5.0, 0.0, true, false),
        new(AtmosphereSpecies.MetalVapor, "Fe", "пары металлов", 55.845, 1.667, 2.0, 10.0, new AtmosphereColor(0.52, 0.46, 0.44),
            0.0001, 0.90, 50.0, 400.0, 6.0, 0.0, true, false),
        new(AtmosphereSpecies.H2SO4, "H2SO4", "серная кислота (H2SO4)", 98.079, 1.2, 4.0, 40.0, new AtmosphereColor(0.99, 0.95, 0.76),
            0.0001, 0.95, 15000.0, 8000.0, 100.0, 50000.0, true, false),
        new(AtmosphereSpecies.Kr, "Kr", "криптон", 83.798, 1.667, 1.6, 0.15, new AtmosphereColor(0.86, 0.92, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.Xe, "Xe", "ксенон", 131.293, 1.667, 2.6, 0.15, new AtmosphereColor(0.86, 0.92, 1.0),
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.Rn, "Rn", "радон", 222.018, 1.667, 3.5, 0.2, new AtmosphereColor(0.86, 0.90, 0.95),
            0.00001, 0.60, 0.0, 2000.0, 0.0, 0.0, false, false),
        new(AtmosphereSpecies.Dust, "Dust", "пыль/взвеси", 60.084, 1.2, 0.0, 0.0, new AtmosphereColor(0.80, 0.60, 0.38),
            0.001, 0.45, 10.0, 60.0, 6.0, 2.0, false, true),
        new(AtmosphereSpecies.Ash, "Ash", "вулканический пепел", 60.084, 1.2, 0.0, 0.0, new AtmosphereColor(0.36, 0.32, 0.29),
            0.0005, 0.60, 20.0, 250.0, 3.0, 5.0, false, true),
    };

    private static readonly Dictionary<AtmosphereSpecies, AtmosphereSpeciesInfo> BySpecies = BuildIndex();

    /// <summary>Количество известных видов атмосферы.</summary>
    public static int Count => Table.Length;

    /// <summary>Все виды в порядке объявления перечисления.</summary>
    public static IReadOnlyList<AtmosphereSpecies> AllSpecies { get; } = BuildSpeciesList();

    /// <summary>
    /// Возвращает справочные свойства вида.
    /// </summary>
    /// <param name="species">Вид атмосферы.</param>
    /// <returns>Свойства вида.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если вид не определён в <see cref="AtmosphereSpecies"/>.</exception>
    public static AtmosphereSpeciesInfo Get(AtmosphereSpecies species)
    {
        if (!BySpecies.TryGetValue(species, out AtmosphereSpeciesInfo? info))
        {
            throw new ArgumentOutOfRangeException(nameof(species), species, "Неизвестный вид атмосферы.");
        }

        return info;
    }

    /// <summary>Проверяет, определено ли значение вида в таблице.</summary>
    /// <param name="species">Проверяемое значение.</param>
    /// <returns><see langword="true"/>, если вид известен.</returns>
    public static bool IsDefined(AtmosphereSpecies species) => BySpecies.ContainsKey(species);

    private static Dictionary<AtmosphereSpecies, AtmosphereSpeciesInfo> BuildIndex()
    {
        var map = new Dictionary<AtmosphereSpecies, AtmosphereSpeciesInfo>(Table.Length);
        foreach (AtmosphereSpeciesInfo info in Table)
        {
            if (!map.TryAdd(info.Species, info))
            {
                throw new InvalidOperationException($"Дубликат вида атмосферы: {info.Species}.");
            }
        }

        return map;
    }

    private static IReadOnlyList<AtmosphereSpecies> BuildSpeciesList()
    {
        var list = new AtmosphereSpecies[Table.Length];
        for (int i = 0; i < Table.Length; i++)
        {
            list[i] = Table[i].Species;
        }

        return list;
    }
}
