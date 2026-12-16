using System;
using System.Collections.Generic;
using DarkSpace.Core.Chemistry;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Surface;

/// <summary>Итоговая опасность среды в точке прогулки (для HUD, предупреждений и урона).</summary>
public enum SurfaceHazardStatus
{
    /// <summary>Опасности нет: среда в пределах нормы.</summary>
    None = 0,

    /// <summary>Жарко: скафандр тратит энергию на охлаждение.</summary>
    Hot = 1,

    /// <summary>Перегрев: тело/скафандр выше безопасной температуры.</summary>
    Overheat = 2,

    /// <summary>Ожог: контакт с лавой или раскалённой породой.</summary>
    Burn = 3,

    /// <summary>Холод: скафандр тратит энергию на обогрев.</summary>
    Cold = 4,

    /// <summary>Переохлаждение: тело ниже безопасной температуры.</summary>
    Hypothermia = 5,

    /// <summary>Токсины/кислота: атмосфера или разлив разъедают скафандр.</summary>
    Toxicity = 6,

    /// <summary>Радиация: доза растёт или уже началась лучевая болезнь.</summary>
    Radiation = 7,
}

/// <summary>Флаги предупреждений среды для мигания и звука HUD.</summary>
[Flags]
public enum SurfaceHazardWarning
{
    /// <summary>Предупреждений нет.</summary>
    None = 0,

    /// <summary>Жарко (энергия уходит на охлаждение).</summary>
    Hot = 1 << 0,

    /// <summary>Перегрев тела/скафандра.</summary>
    Overheat = 1 << 1,

    /// <summary>Ожог от контакта с лавой.</summary>
    Burn = 1 << 2,

    /// <summary>Холод (энергия уходит на обогрев).</summary>
    Cold = 1 << 3,

    /// <summary>Переохлаждение тела.</summary>
    Hypothermia = 1 << 4,

    /// <summary>Токсичная/кислотная среда.</summary>
    Toxicity = 1 << 5,

    /// <summary>Радиационный фон выше порога дозиметра.</summary>
    Radiation = 1 << 6,

    /// <summary>Накопленная доза выше порога урона (лучевая болезнь).</summary>
    RadiationSickness = 1 << 7,

    /// <summary>Под ногами лава/расплав.</summary>
    LavaContact = 1 << 8,

    /// <summary>Под ногами кислотный разлив.</summary>
    AcidContact = 1 << 9,
}

/// <summary>Установленные в рюкзаке модули и приборы, влияющие на среду.</summary>
/// <param name="Cooler">Охладитель скафандра.</param>
/// <param name="Heater">Обогреватель скафандра.</param>
/// <param name="Filter">Фильтр скафандра.</param>
/// <param name="RadiationShield">Радиационная защита скафандра.</param>
/// <param name="Dosimeter">Дозиметр скафандра.</param>
public readonly record struct SuitHazardGear(
    bool Cooler,
    bool Heater,
    bool Filter,
    bool RadiationShield,
    bool Dosimeter)
{
    /// <summary>Скафандр без модулей защиты.</summary>
    public static SuitHazardGear None => default;

    /// <summary>Есть ли хотя бы один модуль защиты или прибор.</summary>
    public bool Any => Cooler || Heater || Filter || RadiationShield || Dosimeter;
}

/// <summary>
/// Расчёт локальной опасности поверхности в точке: жара у лавы, токсины/радиация у разливов,
/// скорости урона, показания дозиметра и предупреждения HUD.
/// </summary>
/// <remarks>
/// Чистая детерминированная функция от профиля среды, раскладки участка, координат и модулей
/// скафандра. Не использует <see cref="System.Random"/>, время и Godot-типы. Для одной и той же
/// точки и модулей результат совпадает; <see cref="Environment"/> — тот же профиль, что применяет
/// <see cref="DarkSpace.Core.Inventory.SurvivalSystem"/>, поэтому HUD и урон не расходятся.
/// </remarks>
public readonly record struct SurfaceHazardState(
    PlanetType PlanetType,
    SurfaceLiquid Liquid,
    int WarningFlags,
    SurfaceHazardStatus Status,
    EnvironmentProfile Environment,
    double AmbientTemperatureC,
    double TemperatureC,
    double LavaDistanceMeters,
    double LavaContact01,
    double AcidProximity01,
    double ToxicityLevel,
    double RadiationLevel,
    double Dose,
    double DoseMilliSv,
    double DoseRateMicroSvPerHour,
    double BurnDamagePerSecond,
    double HeatSoakDamagePerSecond,
    double HeatDamagePerSecond,
    double ColdDamagePerSecond,
    double ToxicityDamagePerSecond,
    double RadiationDamagePerSecond,
    SuitHazardGear Gear)
{
    /// <summary>Флаги предупреждений (мигание/звук HUD).</summary>
    public SurfaceHazardWarning Warnings => (SurfaceHazardWarning)WarningFlags;

    /// <summary>Итоговая скорость урона здоровью от среды, единиц/с.</summary>
    public double TotalDamagePerSecond
        => BurnDamagePerSecond + HeatSoakDamagePerSecond + HeatDamagePerSecond
            + ColdDamagePerSecond + ToxicityDamagePerSecond + RadiationDamagePerSecond;

    /// <summary>Опасность требует мигающего красного индикатора (ожог/перегрев/радиация).</summary>
    public bool IsAlarm
        => Status is SurfaceHazardStatus.Burn or SurfaceHazardStatus.Overheat
            or SurfaceHazardStatus.Hypothermia or SurfaceHazardStatus.Radiation
            || TotalDamagePerSecond > 0.0;

    /// <summary>Есть ли предупреждение заданного вида.</summary>
    /// <param name="warning">Проверяемый флаг.</param>
    public bool Has(SurfaceHazardWarning warning) => (Warnings & warning) != 0;
}

/// <summary>
/// Детерминированная модель опасностей поверхности: лава и кислотные разливы, жара/холод,
/// токсины, радиационный фон и дозиметр. HUD и выживание берут числа из одного источника.
/// </summary>
public static class SurfaceHazardModel
{
    /// <summary>Максимальная эффективная температура у лавы, °C.</summary>
    public const double MaxSurfaceTemperatureC = 1200.0;

    /// <summary>Радиус, в котором лава ощутимо греет воздух, метры по высоте над уровнем лавы.</summary>
    public const double LavaHeatRangeMeters = 6.0;

    /// <summary>Зазор над лавой, ниже которого контакт считается полным, метры.</summary>
    public const double LavaContactRangeMeters = 0.35;

    /// <summary>Добавка температуры при полном контакте с лавой, °C.</summary>
    public const double LavaContactBoostC = 750.0;

    /// <summary>Добавка температуры у кромки лавы (на границе радиуса), °C.</summary>
    public const double LavaShoreBoostC = 280.0;

    /// <summary>Радиус влияния кислотного разлива, метры по высоте над уровнем.</summary>
    public const double AcidRangeMeters = 5.0;

    /// <summary>Добавка токсичности у кислотного разлива.</summary>
    public const double AcidToxicityBoost = 0.35;

    /// <summary>Добавка радиационного уровня у разлива на радиоактивном мире.</summary>
    public const double AcidRadiationBoost = 0.2;

    /// <summary>Порог температуры тела для предупреждения о перегреве, °C.</summary>
    public const double OverheatBodyTemperatureC = 39.5;

    /// <summary>Порог температуры тела для предупреждения о переохлаждении, °C.</summary>
    public const double HypothermiaBodyTemperatureC = 35.0;

    /// <summary>Порог токсичности для предупреждения HUD.</summary>
    public const double ToxicityWarningThreshold01 = 0.25;

    /// <summary>Множитель «игрового» показания дозиметра: уровень 1.0 → 600 мкЗв/ч.</summary>
    public const double DosimeterDisplayScale = 6.0e-4;

    /// <summary>Сколько миллизивертов соответствует одной единице накопленной дозы.</summary>
    public const double DoseUnitMilliSv = 10.0;

    /// <summary>Ищет модули и приборы скафандра в личном контейнере.</summary>
    /// <param name="container">Личный инвентарь (может быть <see langword="null"/>).</param>
    public static SuitHazardGear DetectGear(ItemContainer? container)
    {
        if (container is null)
        {
            return SuitHazardGear.None;
        }

        bool cooler = false;
        bool heater = false;
        bool filter = false;
        bool shield = false;
        bool dosimeter = false;
        int slots = container.CapacitySlots;
        for (int i = 0; i < slots; i++)
        {
            ItemStack? stack = container.GetSlot(i);
            if (stack is null)
            {
                continue;
            }

            switch (stack.ItemId)
            {
                case ItemDefs.CoolerId:
                    cooler = true;
                    break;
                case ItemDefs.HeaterId:
                    heater = true;
                    break;
                case ItemDefs.FilterId:
                    filter = true;
                    break;
                case ItemDefs.RadiationShieldId:
                    shield = true;
                    break;
                case ItemDefs.DosimeterId:
                    dosimeter = true;
                    break;
            }
        }

        return new SuitHazardGear(cooler, heater, filter, shield, dosimeter);
    }

    /// <summary>Ищет модули и приборы скафандра в слоях снимка личного инвентаря.</summary>
    /// <param name="slots">Слоты рюкзака из снимка (может быть <see langword="null"/>).</param>
    public static SuitHazardGear DetectGear(IReadOnlyList<ItemStack?>? slots)
    {
        if (slots is null)
        {
            return SuitHazardGear.None;
        }

        bool cooler = false;
        bool heater = false;
        bool filter = false;
        bool shield = false;
        bool dosimeter = false;
        for (int i = 0; i < slots.Count; i++)
        {
            ItemStack? stack = slots[i];
            if (stack is null)
            {
                continue;
            }

            switch (stack.ItemId)
            {
                case ItemDefs.CoolerId:
                    cooler = true;
                    break;
                case ItemDefs.HeaterId:
                    heater = true;
                    break;
                case ItemDefs.FilterId:
                    filter = true;
                    break;
                case ItemDefs.RadiationShieldId:
                    shield = true;
                    break;
                case ItemDefs.DosimeterId:
                    dosimeter = true;
                    break;
            }
        }

        return new SuitHazardGear(cooler, heater, filter, shield, dosimeter);
    }

    /// <summary>Оценивает опасность в точке участка и возвращает профиль среды для тика выживания.</summary>
    /// <param name="environment">Базовый профиль среды без локальных добавок.</param>
    /// <param name="layout">Участок поверхности (лава/кислота, рельеф, площадка).</param>
    /// <param name="x">Локальная координата X, метры.</param>
    /// <param name="z">Локальная координата Z, метры.</param>
    /// <param name="suit">Состояние скафандра (доза, энергия, температура тела).</param>
    /// <param name="gear">Модули и приборы скафандра.</param>
    /// <exception cref="ArgumentNullException">Профиль или участок равен <see langword="null"/>.</exception>
    public static SurfaceHazardState Evaluate(
        EnvironmentProfile environment,
        SurfaceLayout layout,
        double x,
        double z,
        SurvivalState suit,
        SuitHazardGear gear)
    {
        ArgumentNullException.ThrowIfNull(suit);
        return Evaluate(
            environment,
            layout,
            x,
            z,
            suit.SuitEnergy,
            suit.BodyTemperatureC,
            suit.RadiationDose,
            gear);
    }

    /// <summary>Оценивает опасность в точке участка по числам снимка (без изменения состояния).</summary>
    /// <param name="environment">Базовый профиль среды без локальных добавок.</param>
    /// <param name="layout">Участок поверхности (лава/кислота, рельеф, площадка).</param>
    /// <param name="x">Локальная координата X, метры.</param>
    /// <param name="z">Локальная координата Z, метры.</param>
    /// <param name="suitEnergy">Энергия скафандра 0..max.</param>
    /// <param name="bodyTemperatureC">Температура тела, °C.</param>
    /// <param name="radiationDose">Накопленная доза 0..100.</param>
    /// <param name="gear">Модули и приборы скафандра.</param>
    /// <exception cref="ArgumentNullException">Профиль или участок равен <see langword="null"/>.</exception>
    public static SurfaceHazardState Evaluate(
        EnvironmentProfile environment,
        SurfaceLayout layout,
        double x,
        double z,
        double suitEnergy,
        double bodyTemperatureC,
        double radiationDose,
        SuitHazardGear gear)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(layout);

        double finiteX = double.IsFinite(x) ? x : 0.0;
        double finiteZ = double.IsFinite(z) ? z : 0.0;
        double ambient = environment.TemperatureC;
        double toxicity = environment.ToxicityLevel;
        double radiation = environment.RadiationLevel;
        double temperature = ambient;
        double lavaDistance = 0.0;
        double lavaContact = 0.0;
        double acidProximity = 0.0;
        SurfaceGroundKind ground = SurfaceGroundModel.KindAt(layout, finiteX, finiteZ);

        if (layout.Liquid == SurfaceLiquid.Lava)
        {
            double clearance = layout.HeightAt(finiteX, finiteZ) - layout.LiquidLevelMeters;
            lavaDistance = Math.Max(0.0, clearance);
            double proximity = Clamp01(1.0 - (lavaDistance / LavaHeatRangeMeters));
            if (ground == SurfaceGroundKind.Lava)
            {
                lavaContact = Clamp01(1.0 - (lavaDistance / LavaContactRangeMeters));
            }

            temperature += (lavaContact * LavaContactBoostC) + (proximity * proximity * LavaShoreBoostC);
        }
        else if (layout.Liquid == SurfaceLiquid.Acid)
        {
            double clearance = layout.HeightAt(finiteX, finiteZ) - layout.LiquidLevelMeters;
            acidProximity = Clamp01(1.0 - (Math.Max(0.0, clearance) / AcidRangeMeters));
            if (ground == SurfaceGroundKind.Acid)
            {
                acidProximity = Math.Max(acidProximity, 1.0);
            }

            toxicity += acidProximity * AcidToxicityBoost;
            if (environment.PlanetType == PlanetType.Radioactive)
            {
                radiation += acidProximity * AcidRadiationBoost;
            }
        }

        temperature = double.IsFinite(temperature)
            ? Math.Clamp(temperature, -273.0, MaxSurfaceTemperatureC)
            : ambient;
        toxicity = Clamp01(toxicity);
        radiation = Clamp01(radiation);

        EnvironmentProfile local = environment with
        {
            TemperatureC = temperature,
            ToxicityLevel = toxicity,
            RadiationLevel = radiation,
        };

        bool coolingActive = suitEnergy > 0.0 && environment.CoolingEnergyPerSecond > 0.0;
        bool heatingActive = suitEnergy > 0.0 && environment.HeatingEnergyPerSecond > 0.0;
        double burn = SurvivalSystem.BurnDamageRate(lavaContact, gear.Cooler);
        double heatSoak = coolingActive && temperature > EnvironmentTable.HotThresholdC
            ? SurvivalSystem.HeatSoakDamageRate(temperature, gear.Cooler)
            : 0.0;
        double heat = SurvivalSystem.HeatDamageRate(temperature, coolingActive);
        double cold = SurvivalSystem.ColdDamageRate(temperature, heatingActive);
        double toxic = SurvivalSystem.ToxicityDamageRate(toxicity, gear.Filter);
        double dose = double.IsFinite(radiationDose) ? Math.Clamp(radiationDose, 0.0, 100.0) : 0.0;
        double radiationDamage = SurvivalSystem.RadiationDamageRate(dose);
        double doseRateMicroSv = RadiationUnits.ToMicroSvPerHour(
            RadiationUnits.DoseRateFromLevel01(radiation) * DosimeterDisplayScale);
        double doseMilliSv = dose * DoseUnitMilliSv;
        double bodyTemperature = double.IsFinite(bodyTemperatureC)
            ? Math.Clamp(bodyTemperatureC, -50.0, 80.0)
            : SurvivalState.NormalBodyTemperatureC;

        var warnings = SurfaceHazardWarning.None;
        if (temperature > EnvironmentTable.HotThresholdC)
        {
            warnings |= SurfaceHazardWarning.Hot;
        }

        if (bodyTemperature >= OverheatBodyTemperatureC)
        {
            warnings |= SurfaceHazardWarning.Overheat;
        }

        if (lavaContact > 0.0 || burn > 0.0)
        {
            warnings |= SurfaceHazardWarning.Burn | SurfaceHazardWarning.LavaContact;
        }

        if (temperature < EnvironmentTable.ColdThresholdC)
        {
            warnings |= SurfaceHazardWarning.Cold;
        }

        if (bodyTemperature <= HypothermiaBodyTemperatureC)
        {
            warnings |= SurfaceHazardWarning.Hypothermia;
        }

        if (toxicity >= ToxicityWarningThreshold01)
        {
            warnings |= SurfaceHazardWarning.Toxicity;
        }

        if (ground == SurfaceGroundKind.Acid || acidProximity >= 0.5)
        {
            warnings |= SurfaceHazardWarning.AcidContact;
        }

        if (doseRateMicroSv >= DosimeterModel.AlarmThresholdMicroSvPerHour)
        {
            warnings |= SurfaceHazardWarning.Radiation;
        }

        if (dose >= SurvivalSystem.RadiationDoseDamageThreshold)
        {
            warnings |= SurfaceHazardWarning.RadiationSickness;
        }

        SurfaceHazardStatus status = ResolveStatus(warnings, lavaContact, temperature, dose, toxicity, radiation);

        return new SurfaceHazardState(
            environment.PlanetType,
            layout.Liquid,
            (int)warnings,
            status,
            local,
            ambient,
            temperature,
            lavaDistance,
            lavaContact,
            acidProximity,
            toxicity,
            radiation,
            dose,
            doseMilliSv,
            doseRateMicroSv,
            burn,
            heatSoak,
            heat,
            cold,
            toxic,
            radiationDamage,
            gear);
    }

    /// <summary>Короткое русское название стадии лучевой болезни для дозиметра.</summary>
    /// <param name="doseMilliSv">Накопленная доза, мЗв.</param>
    public static string RadiationStageLabel(double doseMilliSv)
    {
        RadiationSicknessStage stage = RadiationDoseModel.ClassifyAcuteDose(doseMilliSv / 1000.0);
        return stage switch
        {
            RadiationSicknessStage.Prodromal => "продромальная",
            RadiationSicknessStage.Mild => "лёгкая",
            RadiationSicknessStage.Moderate => "средняя",
            RadiationSicknessStage.Severe => "тяжёлая",
            RadiationSicknessStage.VerySevere => "крайне тяжёлая",
            RadiationSicknessStage.Lethal => "летальная",
            _ => "норма",
        };
    }

    private static SurfaceHazardStatus ResolveStatus(
        SurfaceHazardWarning warnings,
        double lavaContact,
        double temperature,
        double dose,
        double toxicity,
        double radiationLevel)
    {
        if (lavaContact > 0.0)
        {
            return SurfaceHazardStatus.Burn;
        }

        if ((warnings & SurfaceHazardWarning.Overheat) != 0)
        {
            return SurfaceHazardStatus.Overheat;
        }

        if ((warnings & SurfaceHazardWarning.Hypothermia) != 0)
        {
            return SurfaceHazardStatus.Hypothermia;
        }

        if (dose >= SurvivalSystem.RadiationDoseDamageThreshold || radiationLevel >= 0.5)
        {
            return SurfaceHazardStatus.Radiation;
        }

        if (toxicity >= 0.5)
        {
            return SurfaceHazardStatus.Toxicity;
        }

        if (temperature > EnvironmentTable.HotThresholdC)
        {
            return SurfaceHazardStatus.Hot;
        }

        if (temperature < EnvironmentTable.ColdThresholdC)
        {
            return SurfaceHazardStatus.Cold;
        }

        if ((warnings & SurfaceHazardWarning.Toxicity) != 0)
        {
            return SurfaceHazardStatus.Toxicity;
        }

        if ((warnings & SurfaceHazardWarning.Radiation) != 0)
        {
            return SurfaceHazardStatus.Radiation;
        }

        return SurfaceHazardStatus.None;
    }

    private static double Clamp01(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}