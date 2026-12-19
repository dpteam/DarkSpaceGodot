using System;
using System.Collections.Generic;
using DarkSpace.Core.Chemistry;
using DarkSpace.Core.Surface;

namespace DarkSpace.Core.Inventory;

/// <summary>Радиационный фон одного стака предметов из рюкзака (данные для сканера/инвентаря).</summary>
/// <param name="SlotIndex">Индекс слота личного инвентаря.</param>
/// <param name="ItemId">Идентификатор предмета.</param>
/// <param name="Name">Русское название предмета.</param>
/// <param name="Count">Количество единиц в стаке.</param>
/// <param name="MassKg">Масса стака, кг.</param>
/// <param name="Profile">Оценка фона и требуемой защиты (игровой масштаб).</param>
public sealed record CarriedItemRadiation(
    int SlotIndex,
    int ItemId,
    string Name,
    int Count,
    double MassKg,
    ItemRadiationProfile Profile);

/// <summary>Итоговое экранирование скафандра, выведенное из каталога защиты и установленных модулей.</summary>
/// <param name="ProfileId">Идентификатор базового профиля защиты.</param>
/// <param name="DisplayName">Русское название профиля.</param>
/// <param name="RadiationResistance01">Активное сопротивление радиации 0..0.99.</param>
/// <param name="ToxicityResistance01">Активное сопротивление токсинам 0..0.99.</param>
/// <param name="RadiationEnergyPerSecond">Расход энергии активной радиационной защитой, единиц/с.</param>
/// <param name="ToxicityEnergyPerSecond">Расход энергии фильтром, единиц/с.</param>
/// <param name="ToxicityLeak01">Остаточная доля токсичной нагрузки после фильтра 0..1.</param>
public readonly record struct SuitProtection(
    string ProfileId,
    string DisplayName,
    double RadiationResistance01,
    double ToxicityResistance01,
    double RadiationEnergyPerSecond,
    double ToxicityEnergyPerSecond,
    double ToxicityLeak01)
{
    /// <summary>Доля внешней дозы, проходящая через защиту скафандра 0..1.</summary>
    public double RadiationShieldFactor01
        => 1.0 - (double.IsFinite(RadiationResistance01)
            ? Math.Clamp(RadiationResistance01, 0.0, 0.99)
            : 0.0);
}

/// <summary>
/// Детерминированный снимок химико-радиационной обстановки на тик выживания: фон места и предметов,
/// экранирование скафандра, скорости дозы/урона, заражённость и стадия лучевой болезни.
/// </summary>
/// <param name="BackgroundDoseRateSvPerHour">Фон места, Зв/ч (уровень 0..1 как в профиле среды).</param>
/// <param name="CarriedDoseRateSvPerHour">Суммарный фон надетых/несомых предметов, Зв/ч (игровой масштаб).</param>
/// <param name="ShieldedDoseRateSvPerHour">Доза после экранирования и активной защиты, Зв/ч.</param>
/// <param name="DoseRateMicroSvPerHour">Показание дозиметра, мкЗв/ч (шкала HUD поверхности).</param>
/// <param name="DoseGainPerSecond">Набор дозы в единицах <see cref="SurvivalState.RadiationDose"/> за секунду.</param>
/// <param name="ToxicityDamagePerSecond">Урон токсинами после фильтра, здоровье/с.</param>
/// <param name="CorrosionDamagePerSecond">Коррозионный урон скафандру/телу от кислоты, здоровье/с.</param>
/// <param name="EnergyCostPerSecond">Расход энергии активной защиты, единиц/с.</param>
/// <param name="ContaminationGainPerSecond">Набор заражённости, Бк/с.</param>
/// <param name="ContaminationDecayFractionPerSecond">Доля заражённости, снимаемая дезактивацией за секунду.</param>
/// <param name="Stage">Стадия острой лучевой болезни по накопленной дозе.</param>
/// <param name="StageLabel">Русская подпись стадии.</param>
/// <param name="IsAlarm">Тревога дозиметра (мощность дозы или клиническая доза).</param>
/// <param name="Protection">Экранирование и активная защита скафандра.</param>
/// <param name="Carried">Фон предметов в порядке слотов.</param>
public sealed record SurvivalChemistryState(
    double BackgroundDoseRateSvPerHour,
    double CarriedDoseRateSvPerHour,
    double ShieldedDoseRateSvPerHour,
    double DoseRateMicroSvPerHour,
    double DoseGainPerSecond,
    double ToxicityDamagePerSecond,
    double CorrosionDamagePerSecond,
    double EnergyCostPerSecond,
    double ContaminationGainPerSecond,
    double ContaminationDecayFractionPerSecond,
    RadiationSicknessStage Stage,
    string StageLabel,
    bool IsAlarm,
    SuitProtection Protection,
    IReadOnlyList<CarriedItemRadiation> Carried)
{
}

/// <summary>
/// Мост между чистым ядром химии/радиации (<c>DarkSpace.Core.Chemistry</c>) и выживанием:
/// дозиметр, экранирование скафандра, фон предметов, коррозия и токсины.
/// </summary>
/// <remarks>
/// Все функции чистые и детерминированные: нет <c>System.Random</c>, времени, GUID и культуры.
/// Игровые константы калиброваны так, чтобы сохранить прежнюю шкалу <see cref="SurvivalState.RadiationDose"/>
/// (единица = 10 мЗв) и прежнее снижение дозы радиационным модулем (<see cref="SurvivalSystem.RadiationShieldGainFactor"/>):
/// ядро даёт физику и данные, мост переводит их в игровые единицы. Снимок мира и golden не затрагиваются —
/// новые величины живут в состоянии выживания и сейве инвентаря.
/// </remarks>
public static class SurvivalChemistry
{
    /// <summary>Рабочее расстояние сканера до предмета в рюкзаке, м.</summary>
    public const double ItemScanDistanceMeters = 0.5;

    /// <summary>Игровой масштаб активности предмета относительно чистой удельной активности ядра.</summary>
    public const double ItemCargoActivityScale = 1.0e-5;

    /// <summary>Перевод фона предмета из Зв/ч в эквивалент уровня места 0..1 (игровой масштаб).</summary>
    public const double CarriedSvPerHourToLevel01 = 50.0;

    /// <summary>Потолок вклада предметов в уровень радиации места, 0..1.</summary>
    public const double MaxCarriedLevel01 = 0.35;

    /// <summary>Активное сопротивление радиации противорадиационного модуля (даёт прежний ×0.35).</summary>
    public const double RadiationShieldResistance01 = 1.0 - SurvivalSystem.RadiationShieldGainFactor;

    /// <summary>Активное сопротивление токсинам фильтра скафандра.</summary>
    public const double FilterToxicityResistance01 = 0.92;

    /// <summary>Расход энергии противорадиационной защиты, единиц/с.</summary>
    public const double RadiationShieldEnergyPerSecond = 0.4;

    /// <summary>Расход энергии фильтра скафандра, единиц/с.</summary>
    public const double FilterEnergyPerSecond = 0.02;

    /// <summary>Порог токсичности, ниже которого кислотная коррозия не идёт.</summary>
    public const double CorrosionToxicityThreshold01 = 0.25;

    /// <summary>Коррозионный урон при токсичности 1.0 без фильтра, здоровье/с.</summary>
    public const double CorrosionDamageAtFullToxicity = 0.25;

    /// <summary>Снижение коррозии исправным фильтром.</summary>
    public const double CorrosionFilterFactor = 0.5;

    /// <summary>Набор заражённости при уровне радиации места 1.0, Бк/с.</summary>
    public const double ContaminationGainPerLevel01 = 25.0;

    /// <summary>Снижение набора заражённости противорадиационным модулем.</summary>
    public const double ContaminationShieldFactor = 0.1;

    /// <summary>Доля заражённости, снимаемая дезактивацией за секунду.</summary>
    public const double ContaminationDecayFractionPerSecond = 0.02;

    /// <summary>
    /// Возвращает профиль защиты скафандра из каталога ядра с поправкой на установленные модули.
    /// </summary>
    /// <param name="gear">Модули и приборы скафандра.</param>
    public static SuitProtection ProtectionFor(SuitHazardGear gear)
    {
        ProtectionProfile? baseProfile = ProtectionCatalog.Get(gear.RadiationShield ? "suit-radiation" : "suit-basic");
        string id = baseProfile?.Id ?? "suit-basic";
        string name = baseProfile?.DisplayName ?? "Базовый скафандр";
        double radiationResistance = gear.RadiationShield ? RadiationShieldResistance01 : 0.0;
        double toxicityResistance = gear.Filter ? FilterToxicityResistance01 : 0.0;
        return new SuitProtection(
            id,
            name,
            radiationResistance,
            toxicityResistance,
            gear.RadiationShield ? RadiationShieldEnergyPerSecond : 0.0,
            gear.Filter ? FilterEnergyPerSecond : 0.0,
            1.0 - toxicityResistance);
    }

    /// <summary>Строит профиль <see cref="ProtectionProfile"/> с откалиброванными сопротивлениями.</summary>
    /// <param name="protection">Экранирование скафандра.</param>
    public static ProtectionProfile BuildProfile(in SuitProtection protection)
    {
        // Слои пусты: физическое ослабление уже выражено сопротивлением, чтобы не считать его дважды
        // и сохранить прежнюю игровую шкалу дозы.
        return new ProtectionProfile(
            protection.ProfileId,
            protection.DisplayName,
            false,
            Array.Empty<ShieldingLayer>(),
            new HazardResistance(HazardKind.Radiation, protection.RadiationResistance01, 0.0,
                protection.RadiationEnergyPerSecond),
            new HazardResistance(HazardKind.Cold, 0.0, -10.0, 0.0),
            new HazardResistance(HazardKind.Heat, 0.0, 45.0, 0.0),
            new HazardResistance(HazardKind.Toxicity, protection.ToxicityResistance01, 0.0,
                protection.ToxicityEnergyPerSecond));
    }

    /// <summary>
    /// Оценивает радиационную и химическую обстановку для текущего состояния скафандра и рюкзака.
    /// </summary>
    /// <param name="environment">Локальный профиль среды (лава/кислота уже учтены).</param>
    /// <param name="suit">Состояние скафандра (доза, энергия).</param>
    /// <param name="gear">Модули и приборы скафандра.</param>
    /// <param name="carried">Слоты личного инвентаря (может быть <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Профиль среды или состояние скафандра равны <see langword="null"/>.</exception>
    public static SurvivalChemistryState Evaluate(
        EnvironmentProfile environment,
        SurvivalState suit,
        SuitHazardGear gear,
        IReadOnlyList<ItemStack?>? carried)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(suit);

        double backgroundLevel = Clamp01(environment.RadiationLevel);
        double backgroundSvPerHour = RadiationUnits.DoseRateFromLevel01(backgroundLevel);
        IReadOnlyList<CarriedItemRadiation> items = ScanContainer(carried, backgroundLevel);
        double carriedSvPerHour = 0.0;
        for (int i = 0; i < items.Count; i++)
        {
            carriedSvPerHour += items[i].Profile.DoseRateAtDistanceSvPerHour;
        }

        SuitProtection protection = ProtectionFor(gear);
        ProtectionProfile profile = BuildProfile(protection);
        bool energyAvailable = suit.SuitEnergy > 0.0;
        double rawSvPerHour = backgroundSvPerHour + carriedSvPerHour;
        ProtectionEffect radiation = profile.Evaluate(HazardKind.Radiation, rawSvPerHour, energyAvailable);
        double shieldRatio = rawSvPerHour > 0.0
            ? Math.Clamp(radiation.EffectiveLevel / rawSvPerHour, 0.0, 1.0)
            : 1.0;

        double carriedLevel = Clamp01(carriedSvPerHour * CarriedSvPerHourToLevel01);
        if (carriedLevel > MaxCarriedLevel01)
        {
            carriedLevel = MaxCarriedLevel01;
        }

        double doseGainPerSecond = (backgroundLevel + carriedLevel) * shieldRatio * SurvivalSystem.RadiationGainFactor;
        double toxicityDamage = ToxicityDamage(environment, profile, energyAvailable);
        double corrosion = CorrosionDamage(environment, gear);
        double doseSv = Math.Clamp(suit.RadiationDose, 0.0, 100.0) * SurfaceHazardModel.DoseUnitMilliSv / 1000.0;
        RadiationSicknessStage stage = RadiationDoseModel.ClassifyAcuteDose(doseSv);
        double screenDoseRate = rawSvPerHour * SurfaceHazardModel.DosimeterDisplayScale * shieldRatio;
        double doseRateMicroSv = RadiationUnits.ToMicroSvPerHour(screenDoseRate);
        bool alarm = doseRateMicroSv >= DosimeterModel.AlarmThresholdMicroSvPerHour
            || stage >= RadiationSicknessStage.Mild;

        return new SurvivalChemistryState(
            backgroundSvPerHour,
            carriedSvPerHour,
            radiation.EffectiveLevel,
            doseRateMicroSv,
            doseGainPerSecond,
            toxicityDamage,
            corrosion,
            radiation.EnergyCostPerSecond + profile.Evaluate(HazardKind.Toxicity, environment.ToxicityLevel, energyAvailable)
                .EnergyCostPerSecond,
            (backgroundLevel * ContaminationGainPerLevel01) * (gear.RadiationShield ? ContaminationShieldFactor : 1.0),
            ContaminationDecayFractionPerSecond,
            stage,
            SurfaceHazardModel.RadiationStageLabel(doseSv * 1000.0),
            alarm,
            protection,
            items);
    }

    /// <summary>Сканирует один стак: возвращает фон или <see langword="null"/> для нерадиоактивных предметов.</summary>
    /// <param name="stack">Стак предметов.</param>
    /// <param name="placeRadiationLevel01">Фон места происхождения/нахождения 0..1.</param>
    /// <param name="slotIndex">Индекс слота для отчёта.</param>
    public static CarriedItemRadiation? ScanItem(ItemStack? stack, double placeRadiationLevel01, int slotIndex = 0)
    {
        if (stack is null || stack.IsEmpty || !ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null)
        {
            return null;
        }

        if (!TryGetRadiationOrigin(stack.ItemId, out string materialId, out string? isotopeId))
        {
            return null;
        }

        double level = Clamp01(placeRadiationLevel01);
        double mass = stack.TotalWeightKg;
        ItemRadiationProfile profile = ItemRadiationEstimator.Estimate(
            level, materialId, isotopeId, mass, ItemScanDistanceMeters);
        ItemRadiationProfile scaled = profile with
        {
            ActivityBq = profile.ActivityBq * ItemCargoActivityScale,
            DoseRateAtOneMeterSvPerHour = profile.DoseRateAtOneMeterSvPerHour * ItemCargoActivityScale,
            DoseRateAtDistanceSvPerHour = profile.DoseRateAtDistanceSvPerHour * ItemCargoActivityScale,
        };
        scaled = scaled with
        {
            RequiresShielding = scaled.DoseRateAtDistanceSvPerHour > ItemRadiationEstimator.RecommendedDoseRateLimitSvPerHour,
            RequiredResistance01 = ItemRadiationEstimator.RequiredResistanceForDoseRate(scaled.DoseRateAtDistanceSvPerHour),
        };

        return new CarriedItemRadiation(slotIndex, stack.ItemId, def.Name, stack.Count, mass, scaled);
    }

    /// <summary>Сканирует слоты личного инвентаря в детерминированном порядке (только радиоактивные).</summary>
    /// <param name="slots">Слоты личного инвентаря.</param>
    /// <param name="placeRadiationLevel01">Фон места 0..1.</param>
    public static IReadOnlyList<CarriedItemRadiation> ScanContainer(
        IReadOnlyList<ItemStack?>? slots,
        double placeRadiationLevel01)
    {
        if (slots is null || slots.Count == 0)
        {
            return Array.Empty<CarriedItemRadiation>();
        }

        var found = new List<CarriedItemRadiation>();
        for (int i = 0; i < slots.Count; i++)
        {
            CarriedItemRadiation? scan = ScanItem(slots[i], placeRadiationLevel01, i);
            if (scan is not null)
            {
                found.Add(scan);
            }
        }

        return found;
    }

    /// <summary>Русская строка сканера для предмета: фон, требуемая защита и рекомендация.</summary>
    /// <param name="stack">Стак предметов.</param>
    /// <param name="placeRadiationLevel01">Фон места 0..1.</param>
    /// <returns>Пустая строка, если предмет не радиоактивен.</returns>
    public static string ItemScanLine(ItemStack? stack, double placeRadiationLevel01)
    {
        CarriedItemRadiation? scan = ScanItem(stack, placeRadiationLevel01);
        if (scan is null)
        {
            return string.Empty;
        }

        string dose = DoseRateText(scan.Profile.DoseRateAtDistanceSvPerHour);
        return scan.Profile.RequiresShielding
            ? $"ФОН ПРЕДМЕТА: {dose} · нужна защита {Percent(scan.Profile.RequiredResistance01)}"
            : $"ФОН ПРЕДМЕТА: {dose} · защита не требуется";
    }

    /// <summary>
    /// Короткая строка фона несомых предметов для HUD/инвентаря: пустая, если радиоактивных предметов нет.
    /// </summary>
    /// <param name="slots">Слоты личного инвентаря (снимок или живой контейнер).</param>
    /// <param name="placeRadiationLevel01">Фон места 0..1.</param>
    public static string CargoScanLine(IReadOnlyList<ItemStack?>? slots, double placeRadiationLevel01)
    {
        IReadOnlyList<CarriedItemRadiation> scans = ScanContainer(slots, placeRadiationLevel01);
        if (scans.Count == 0)
        {
            return string.Empty;
        }

        double totalSvPerHour = 0.0;
        bool shielding = false;
        for (int i = 0; i < scans.Count; i++)
        {
            totalSvPerHour += scans[i].Profile.DoseRateAtDistanceSvPerHour;
            shielding |= scans[i].Profile.RequiresShielding;
        }

        string line = "ФОН ГРУЗА " + DoseRateText(totalSvPerHour);
        return shielding ? line + " · НУЖНА ЗАЩИТА" : line;
    }

    /// <summary>Возвращает true, если предмет может нести радиационный фон (руда/изотопы/кристаллы).</summary>
    /// <param name="itemId">Идентификатор предмета.</param>
    public static bool IsRadioactiveItem(int itemId) => itemId switch
    {
        ItemDefs.UraniumId => true,
        ItemDefs.IsotopesId => true,
        ItemDefs.CrystalsId => true,
        ItemDefs.ExoticElementsId => true,
        _ => false,
    };

    private static bool TryGetRadiationOrigin(int itemId, out string materialId, out string? isotopeId)
    {
        switch (itemId)
        {
            case ItemDefs.UraniumId:
                materialId = "uranium";
                isotopeId = "U-238";
                return true;
            case ItemDefs.IsotopesId:
                materialId = "exotic";
                isotopeId = "Cs-137";
                return true;
            case ItemDefs.CrystalsId:
                materialId = "crystal";
                isotopeId = null;
                return true;
            case ItemDefs.ExoticElementsId:
                materialId = "exotic";
                isotopeId = null;
                return true;
            default:
                materialId = string.Empty;
                isotopeId = null;
                return false;
        }
    }

    private static double ToxicityDamage(EnvironmentProfile environment, ProtectionProfile profile, bool energyAvailable)
    {
        double toxicity = Clamp01(environment.ToxicityLevel);
        if (toxicity <= 0.0)
        {
            return 0.0;
        }

        // Сопротивление выражено в долях нагрузки; урон считается по остаточной токсичности без
        // повторного множителя фильтра, чтобы ядро было единственным источником защиты.
        ProtectionEffect effect = profile.Evaluate(HazardKind.Toxicity, toxicity, energyAvailable);
        return SurvivalSystem.ToxicityDamageRate(effect.EffectiveLevel, false);
    }

    private static double CorrosionDamage(EnvironmentProfile environment, SuitHazardGear gear)
    {
        double toxicity = Clamp01(environment.ToxicityLevel);
        double acid = Math.Max(0.0, toxicity - CorrosionToxicityThreshold01);
        if (acid <= 0.0)
        {
            return 0.0;
        }

        return acid * CorrosionDamageAtFullToxicity * (gear.Filter ? CorrosionFilterFactor : 1.0);
    }

    private static string Percent(double fraction01)
        => ((double.IsFinite(fraction01) ? Math.Clamp(fraction01, 0.0, 1.0) : 0.0) * 100.0)
            .ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%";

    private static string FormatNumber(double value, string format)
        => (double.IsFinite(value) ? value : 0.0).ToString(format, System.Globalization.CultureInfo.InvariantCulture);

    private static string DoseRateText(double svPerHour)
    {
        double milliSv = (double.IsFinite(svPerHour) ? Math.Max(0.0, svPerHour) : 0.0) * RadiationUnits.MilliSvPerSv;
        return milliSv >= 1.0
            ? FormatNumber(milliSv, "0.#") + " мЗв/ч"
            : FormatNumber(milliSv * RadiationUnits.MilliSvPerSv, "0") + " мкЗв/ч";
    }

    private static double Clamp01(double value)
        => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}