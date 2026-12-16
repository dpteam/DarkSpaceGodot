using System;

namespace DarkSpace.Core.Disasters;

/// <summary>
/// Настройки подсистемы бедствий «Течи» Phase 0. Все диапазоны/пороги клампятся
/// в <see cref="Normalize"/>; нечисловые/NaN значения заменяются безопасными значениями по умолчанию.
/// </summary>
public sealed class DisasterConfig
{
    /// <summary>Максимальное число одновременно активных бедствий.</summary>
    public const int MaxActiveDisastersLimit = 4;

    /// <summary>Максимальная длительность таймеров/пауз, секунды.</summary>
    public const int MaxSecondsLimit = 3600;

    /// <summary>Максимальный вес редкости/тяжести.</summary>
    public const int MaxWeight = 100000;

    /// <summary>Максимальная температура отсека, °C.</summary>
    public const double MaxTemperature = 150.0;

    /// <summary>Минимальная температура отсека, °C.</summary>
    public const double MinTemperature = 0.0;

    /// <summary>Версия контента каталога (≥ 1).</summary>
    public int ContentVersion { get; init; } = 1;

    /// <summary>Версия правил/формул (≥ 1).</summary>
    public int RulesetVersion { get; init; } = 1;

    /// <summary>Лимит одновременно активных (включая телеграфируемые) бедствий; по умолчанию 2.</summary>
    public int MaxActiveDisasters { get; init; } = 2;

    /// <summary>Минимальный интервал между штатными бедствиями директора, секунды; по умолчанию 45.</summary>
    public double MinGapBetweenDisastersSeconds { get; init; } = 45.0;

    /// <summary>Вес редкости <see cref="DisasterRarity.Common"/>.</summary>
    public int RarityWeightCommon { get; init; } = 1000;

    /// <summary>Вес редкости <see cref="DisasterRarity.Uncommon"/>.</summary>
    public int RarityWeightUncommon { get; init; } = 420;

    /// <summary>Вес редкости <see cref="DisasterRarity.Rare"/>.</summary>
    public int RarityWeightRare { get; init; } = 140;

    /// <summary>Вес тяжести <see cref="DisasterSeverity.Minor"/>.</summary>
    public int SeverityWeightMinor { get; init; } = 500;

    /// <summary>Вес тяжести <see cref="DisasterSeverity.Moderate"/>.</summary>
    public int SeverityWeightModerate { get; init; } = 350;

    /// <summary>Вес тяжести <see cref="DisasterSeverity.Severe"/>.</summary>
    public int SeverityWeightSevere { get; init; } = 130;

    /// <summary>Вес тяжести <see cref="DisasterSeverity.Critical"/>.</summary>
    public int SeverityWeightCritical { get; init; } = 40;

    /// <summary>Базовая (амбиентная) температура отсеков, °C; по умолчанию 20.</summary>
    public double TemperatureAmbient { get; init; } = 20.0;

    /// <summary>Порог температуры «Внимание», °C.</summary>
    public double TemperatureAlarmCaution { get; init; } = 45.0;

    /// <summary>Порог температуры «Предупреждение», °C.</summary>
    public double TemperatureAlarmWarning { get; init; } = 70.0;

    /// <summary>Порог температуры «Критическая тревога», °C.</summary>
    public double TemperatureAlarmCritical { get; init; } = 100.0;

    /// <summary>Порог давления (нижний) «Внимание», %.</summary>
    public double PressureAlarmCaution { get; init; } = 70.0;

    /// <summary>Порог давления (нижний) «Предупреждение», %.</summary>
    public double PressureAlarmWarning { get; init; } = 45.0;

    /// <summary>Порог давления (нижний) «Критическая тревога», %.</summary>
    public double PressureAlarmCritical { get; init; } = 25.0;

    /// <summary>Порог кислорода (нижний) «Внимание», %.</summary>
    public double OxygenAlarmCaution { get; init; } = 70.0;

    /// <summary>Порог кислорода (нижний) «Предупреждение», %.</summary>
    public double OxygenAlarmWarning { get; init; } = 50.0;

    /// <summary>Порог кислорода (нижний) «Критическая тревога», %.</summary>
    public double OxygenAlarmCritical { get; init; } = 30.0;

    /// <summary>Порог радиации «Внимание».</summary>
    public double RadiationAlarmCaution { get; init; } = 20.0;

    /// <summary>Порог радиации «Предупреждение».</summary>
    public double RadiationAlarmWarning { get; init; } = 45.0;

    /// <summary>Порог радиации «Критическая тревога».</summary>
    public double RadiationAlarmCritical { get; init; } = 70.0;

    /// <summary>Порог пожара «Внимание».</summary>
    public double FireAlarmCaution { get; init; } = 10.0;

    /// <summary>Порог пожара «Предупреждение».</summary>
    public double FireAlarmWarning { get; init; } = 35.0;

    /// <summary>Порог пожара «Критическая тревога».</summary>
    public double FireAlarmCritical { get; init; } = 65.0;

    /// <summary>Порог потери корпуса «Внимание» (100 − средняя целостность).</summary>
    public double HullLossAlarmCaution { get; init; } = 30.0;

    /// <summary>Порог потери корпуса «Предупреждение».</summary>
    public double HullLossAlarmWarning { get; init; } = 55.0;

    /// <summary>Порог потери корпуса «Критическая тревога».</summary>
    public double HullLossAlarmCritical { get; init; } = 80.0;

    /// <summary>Порог тепла реактора «Внимание».</summary>
    public double ReactorHeatAlarmCaution { get; init; } = 50.0;

    /// <summary>Порог тепла реактора «Предупреждение».</summary>
    public double ReactorHeatAlarmWarning { get; init; } = 70.0;

    /// <summary>Порог тепла реактора «Критическая тревога».</summary>
    public double ReactorHeatAlarmCritical { get; init; } = 88.0;

    /// <summary>Порог потери гравитации «Предупреждение».</summary>
    public double GravityLossAlarmWarning { get; init; } = 50.0;

    /// <summary>Порог потери гравитации «Критическая тревога».</summary>
    public double GravityLossAlarmCritical { get; init; } = 90.0;

    /// <summary>Порог потери мощности «Предупреждение».</summary>
    public double PowerLossAlarmWarning { get; init; } = 50.0;

    /// <summary>Порог потери мощности «Критическая тревога».</summary>
    public double PowerLossAlarmCritical { get; init; } = 95.0;

    /// <summary>Средняя целостность корпуса, ниже которой статус «Повреждён».</summary>
    public double DamagedHullThreshold { get; init; } = 70.0;

    /// <summary>Средняя целостность корпуса, ниже которой статус «Критическое состояние».</summary>
    public double CriticalHullThreshold { get; init; } = 35.0;

    /// <summary>Средняя целостность корпуса, ниже которой отдаётся приказ об эвакуации.</summary>
    public double EvacuationHullThreshold { get; init; } = 15.0;

    /// <summary>Начальное тепло реактора, %.</summary>
    public double InitialReactorHeat { get; init; } = 20.0;

    /// <summary>Пассивное охлаждение работающего реактора, %/с.</summary>
    public double ReactorPassiveCoolingPerSecond { get; init; } = 1.5;

    /// <summary>Охлаждение заглушенного реактора, %/с.</summary>
    public double ReactorScramCoolingPerSecond { get; init; } = 4.0;

    /// <summary>Базовый нагрев работающего реактора, %/с.</summary>
    public double ReactorBaseHeatPerSecond { get; init; } = 0.25;

    /// <summary>Добавочный нагрев реактора при полной нагрузке двигателя, %/с.</summary>
    public double EngineHeatPerSecondAtFullLoad { get; init; } = 1.5;

    /// <summary>Порог автоматического глушения реактора (fail-forward), %.</summary>
    public double AutoScramThreshold { get; init; } = 100.0;

    /// <summary>Тепло реактора после автоматического глушения, %.</summary>
    public double AutoScramResetHeat { get; init; } = 60.0;

    /// <summary>Повреждение реакторного отсека при автоматическом глушении.</summary>
    public double AutoScramDamage { get; init; } = 5.0;

    /// <summary>Тепло реактора, при котором перегрев считается устранённым, %.</summary>
    public double OverheatSafeHeat { get; init; } = 45.0;

    /// <summary>Максимальное тепло реактора для запуска после глушения, %.</summary>
    public double ReactorRestartMaxHeat { get; init; } = 45.0;

    /// <summary>Коэффициент передачи тепла реактора в температуру реакторного отсека.</summary>
    public double ReactorHeatToTemperatureRate { get; init; } = 0.06;

    /// <summary>Количество тепла, сбрасываемое командой <see cref="DisasterActionKind.DumpHeat"/>.</summary>
    public double HeatDumpAmount { get; init; } = 25.0;

    /// <summary>Кулдаун аварийного сброса тепла, секунды.</summary>
    public double HeatDumpCooldownSeconds { get; init; } = 3.0;

    /// <summary>Скорость тушения пожара, ед./с.</summary>
    public double ExtinguishRatePerSecond { get; init; } = 42.0;

    /// <summary>Скорость заваривания пробоины (прогресс 0..1 в секунду).</summary>
    public double WeldBreachRatePerSecond { get; init; } = 25.0;

    /// <summary>Скорость аварийной подачи кислорода, %/с.</summary>
    public double EmergencyOxygenRatePerSecond { get; init; } = 35.0;

    /// <summary>Скорость ремонта целостности отсека, ед./с.</summary>
    public double RepairIntegrityRatePerSecond { get; init; } = 8.0;

    /// <summary>Длительность экранирования после дозиметрии, секунды.</summary>
    public double DosimetryShieldingSeconds { get; init; } = 20.0;

    /// <summary>Время перезапуска гравитационного контура, секунды.</summary>
    public double GravityRestartSeconds { get; init; } = 4.0;

    /// <summary>Восстановление целостности после заваривания пробоины.</summary>
    public double BreachSealIntegrityRestore { get; init; } = 10.0;

    /// <summary>Скорость восстановления давления при работающем жизнеобеспечении, %/с.</summary>
    public double PressureRecoveryPerSecond { get; init; } = 3.0;

    /// <summary>Скорость восстановления кислорода при работающем жизнеобеспечении, %/с.</summary>
    public double OxygenRecoveryPerSecond { get; init; } = 2.0;

    /// <summary>Скорость пассивного охлаждения отсека к амбиентной температуре, °C/с.</summary>
    public double CompartmentCoolingPerSecond { get; init; } = 1.0;

    /// <summary>Скорость распада/выветривания радиации, ед./с.</summary>
    public double RadiationDecayPerSecond { get; init; } = 1.5;

    /// <summary>Множитель прироста радиации при активном экранировании после дозиметрии.</summary>
    public double RadiationShieldingFactor { get; init; } = 0.5;

    /// <summary>Множитель прироста радиации в перекрытом отсеке.</summary>
    public double SealedRadiationFactor { get; init; } = 0.4;

    /// <summary>Порог радиации, выше которого она повреждает отсек.</summary>
    public double RadiationDamageThreshold { get; init; } = 60.0;

    /// <summary>Максимальное повреждение целостности отсека радиацией, ед./с.</summary>
    public double RadiationIntegrityDamagePerSecond { get; init; } = 0.4;

    /// <summary>Расход кислорода пожаром (доля интенсивности в секунду).</summary>
    public double FireOxygenDrainPerSecond { get; init; } = 0.05;

    /// <summary>Повреждение целостности пожаром (доля интенсивности в секунду).</summary>
    public double FireIntegrityDamagePerSecond { get; init; } = 0.02;

    /// <summary>Нагрев отсека пожаром (°C/с на единицу интенсивности).</summary>
    public double FireHeatPerSecond { get; init; } = 0.30;

    /// <summary>Интенсивность пожара, с которой он распространяется на соседние отсеки.</summary>
    public double FireSpreadThreshold { get; init; } = 35.0;

    /// <summary>Нагрев реактора от пожара в реакторном/двигательном отсеке (%/с на единицу интенсивности).</summary>
    public double FireToReactorHeatFactor { get; init; } = 0.04;

    /// <summary>Время горения в реакторном/двигательном отсеке для цепочки «пожар → перегрев», секунды.</summary>
    public double FireToReactorChainSeconds { get; init; } = 6.0;

    /// <summary>Минимальная интенсивность пожара для цепочки «пожар → перегрев».</summary>
    public double FireToReactorChainIntensity { get; init; } = 30.0;

    /// <summary>Повреждение целостности отсека активной пробоиной, ед./с.</summary>
    public double BreachIntegrityDamagePerSecond { get; init; } = 0.4;

    /// <summary>Доля утечки пробоины, передаваемая соседним незагерметизированным отсекам.</summary>
    public double BreachSpreadFraction { get; init; } = 0.15;

    /// <summary>Порог кислорода, при котором срабатывает цепочка «пробоина → кислородное голодание».</summary>
    public double OxygenChainThreshold { get; init; } = 40.0;

    /// <summary>Интервал между ударами метеоритного обстрела, секунды (≥ 0.25).</summary>
    public double MeteorImpactIntervalSeconds { get; init; } = 2.5;

    /// <summary>Шанс пробоины от удара метеорита, permille (0..1000).</summary>
    public int MeteorBreachChancePermille { get; init; } = 250;

    /// <summary>Возвращает нормализованную копию настроек с безопасными значениями.</summary>
    public DisasterConfig Normalize()
    {
        double ambient = Finite(TemperatureAmbient, MinTemperature, MaxTemperature, 20.0);
        double tempCaution = Finite(TemperatureAlarmCaution, MinTemperature, MaxTemperature, 45.0);
        double tempWarning = Math.Max(tempCaution, Finite(TemperatureAlarmWarning, MinTemperature, MaxTemperature, 70.0));
        double tempCritical = Math.Max(tempWarning, Finite(TemperatureAlarmCritical, MinTemperature, MaxTemperature, 100.0));

        double pressureCritical = Finite(PressureAlarmCritical, 0.0, 100.0, 25.0);
        double pressureWarning = Math.Max(pressureCritical, Finite(PressureAlarmWarning, 0.0, 100.0, 45.0));
        double pressureCaution = Math.Max(pressureWarning, Finite(PressureAlarmCaution, 0.0, 100.0, 70.0));

        double oxygenCritical = Finite(OxygenAlarmCritical, 0.0, 100.0, 30.0);
        double oxygenWarning = Math.Max(oxygenCritical, Finite(OxygenAlarmWarning, 0.0, 100.0, 50.0));
        double oxygenCaution = Math.Max(oxygenWarning, Finite(OxygenAlarmCaution, 0.0, 100.0, 70.0));

        double radCaution = Finite(RadiationAlarmCaution, 0.0, 100.0, 20.0);
        double radWarning = Math.Max(radCaution, Finite(RadiationAlarmWarning, 0.0, 100.0, 45.0));
        double radCritical = Math.Max(radWarning, Finite(RadiationAlarmCritical, 0.0, 100.0, 70.0));

        double fireCaution = Finite(FireAlarmCaution, 0.0, 100.0, 10.0);
        double fireWarning = Math.Max(fireCaution, Finite(FireAlarmWarning, 0.0, 100.0, 35.0));
        double fireCritical = Math.Max(fireWarning, Finite(FireAlarmCritical, 0.0, 100.0, 65.0));

        double hullCaution = Finite(HullLossAlarmCaution, 0.0, 100.0, 30.0);
        double hullWarning = Math.Max(hullCaution, Finite(HullLossAlarmWarning, 0.0, 100.0, 55.0));
        double hullCritical = Math.Max(hullWarning, Finite(HullLossAlarmCritical, 0.0, 100.0, 80.0));

        double heatCaution = Finite(ReactorHeatAlarmCaution, 0.0, 100.0, 50.0);
        double heatWarning = Math.Max(heatCaution, Finite(ReactorHeatAlarmWarning, 0.0, 100.0, 70.0));
        double heatCritical = Math.Max(heatWarning, Finite(ReactorHeatAlarmCritical, 0.0, 100.0, 88.0));

        double gravityWarning = Finite(GravityLossAlarmWarning, 0.0, 100.0, 50.0);
        double gravityCritical = Math.Max(gravityWarning, Finite(GravityLossAlarmCritical, 0.0, 100.0, 90.0));

        double powerWarning = Finite(PowerLossAlarmWarning, 0.0, 100.0, 50.0);
        double powerCritical = Math.Max(powerWarning, Finite(PowerLossAlarmCritical, 0.0, 100.0, 95.0));

        double evac = Finite(EvacuationHullThreshold, 0.0, 100.0, 15.0);
        double criticalHull = Math.Max(evac, Finite(CriticalHullThreshold, 0.0, 100.0, 35.0));
        double damagedHull = Math.Max(criticalHull, Finite(DamagedHullThreshold, 0.0, 100.0, 70.0));

        double autoScramDamage = Finite(AutoScramDamage, 0.0, 100.0, 5.0);
        double heatDumpAmount = Finite(HeatDumpAmount, 1.0, 100.0, 25.0);
        double extinguish = Finite(ExtinguishRatePerSecond, 1.0, 100.0, 42.0);
        double weld = Finite(WeldBreachRatePerSecond, 1.0, 100.0, 25.0);
        double emergencyO2 = Finite(EmergencyOxygenRatePerSecond, 1.0, 100.0, 35.0);
        double repair = Finite(RepairIntegrityRatePerSecond, 0.5, 100.0, 8.0);
        double shieldingSeconds = Finite(DosimetryShieldingSeconds, 0.0, MaxSecondsLimit, 20.0);
        double gravityRestart = Finite(GravityRestartSeconds, 0.25, MaxSecondsLimit, 4.0);

        return new DisasterConfig
        {
            ContentVersion = ContentVersion < 1 ? 1 : ContentVersion,
            RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion,
            MaxActiveDisasters = Math.Clamp(MaxActiveDisasters, 1, MaxActiveDisastersLimit),
            MinGapBetweenDisastersSeconds = Finite(MinGapBetweenDisastersSeconds, 0.0, MaxSecondsLimit, 45.0),
            RarityWeightCommon = Math.Clamp(RarityWeightCommon, 1, MaxWeight),
            RarityWeightUncommon = Math.Clamp(RarityWeightUncommon, 1, MaxWeight),
            RarityWeightRare = Math.Clamp(RarityWeightRare, 1, MaxWeight),
            SeverityWeightMinor = Math.Clamp(SeverityWeightMinor, 1, MaxWeight),
            SeverityWeightModerate = Math.Clamp(SeverityWeightModerate, 1, MaxWeight),
            SeverityWeightSevere = Math.Clamp(SeverityWeightSevere, 1, MaxWeight),
            SeverityWeightCritical = Math.Clamp(SeverityWeightCritical, 1, MaxWeight),
            TemperatureAmbient = ambient,
            TemperatureAlarmCaution = tempCaution,
            TemperatureAlarmWarning = tempWarning,
            TemperatureAlarmCritical = tempCritical,
            PressureAlarmCaution = pressureCaution,
            PressureAlarmWarning = pressureWarning,
            PressureAlarmCritical = pressureCritical,
            OxygenAlarmCaution = oxygenCaution,
            OxygenAlarmWarning = oxygenWarning,
            OxygenAlarmCritical = oxygenCritical,
            RadiationAlarmCaution = radCaution,
            RadiationAlarmWarning = radWarning,
            RadiationAlarmCritical = radCritical,
            FireAlarmCaution = fireCaution,
            FireAlarmWarning = fireWarning,
            FireAlarmCritical = fireCritical,
            HullLossAlarmCaution = hullCaution,
            HullLossAlarmWarning = hullWarning,
            HullLossAlarmCritical = hullCritical,
            ReactorHeatAlarmCaution = heatCaution,
            ReactorHeatAlarmWarning = heatWarning,
            ReactorHeatAlarmCritical = heatCritical,
            GravityLossAlarmWarning = gravityWarning,
            GravityLossAlarmCritical = gravityCritical,
            PowerLossAlarmWarning = powerWarning,
            PowerLossAlarmCritical = powerCritical,
            DamagedHullThreshold = damagedHull,
            CriticalHullThreshold = criticalHull,
            EvacuationHullThreshold = evac,
            InitialReactorHeat = Finite(InitialReactorHeat, 0.0, 100.0, 20.0),
            ReactorPassiveCoolingPerSecond = Finite(ReactorPassiveCoolingPerSecond, 0.0, 100.0, 1.5),
            ReactorScramCoolingPerSecond = Finite(ReactorScramCoolingPerSecond, 0.0, 100.0, 4.0),
            ReactorBaseHeatPerSecond = Finite(ReactorBaseHeatPerSecond, 0.0, 100.0, 0.25),
            EngineHeatPerSecondAtFullLoad = Finite(EngineHeatPerSecondAtFullLoad, 0.0, 100.0, 1.5),
            AutoScramThreshold = Finite(AutoScramThreshold, 1.0, 100.0, 100.0),
            AutoScramResetHeat = Finite(AutoScramResetHeat, 0.0, 100.0, 60.0),
            AutoScramDamage = autoScramDamage,
            OverheatSafeHeat = Finite(OverheatSafeHeat, 0.0, 100.0, 45.0),
            ReactorRestartMaxHeat = Finite(ReactorRestartMaxHeat, 0.0, 100.0, 45.0),
            ReactorHeatToTemperatureRate = Finite(ReactorHeatToTemperatureRate, 0.0, 2.0, 0.06),
            HeatDumpAmount = heatDumpAmount,
            HeatDumpCooldownSeconds = Finite(HeatDumpCooldownSeconds, 0.0, MaxSecondsLimit, 3.0),
            ExtinguishRatePerSecond = extinguish,
            WeldBreachRatePerSecond = weld,
            EmergencyOxygenRatePerSecond = emergencyO2,
            RepairIntegrityRatePerSecond = repair,
            DosimetryShieldingSeconds = shieldingSeconds,
            GravityRestartSeconds = gravityRestart,
            BreachSealIntegrityRestore = Finite(BreachSealIntegrityRestore, 0.0, 100.0, 10.0),
            PressureRecoveryPerSecond = Finite(PressureRecoveryPerSecond, 0.0, 100.0, 3.0),
            OxygenRecoveryPerSecond = Finite(OxygenRecoveryPerSecond, 0.0, 100.0, 2.0),
            CompartmentCoolingPerSecond = Finite(CompartmentCoolingPerSecond, 0.0, 100.0, 1.0),
            RadiationDecayPerSecond = Finite(RadiationDecayPerSecond, 0.0, 100.0, 1.5),
            RadiationShieldingFactor = Finite(RadiationShieldingFactor, 0.0, 1.0, 0.5),
            SealedRadiationFactor = Finite(SealedRadiationFactor, 0.0, 1.0, 0.4),
            RadiationDamageThreshold = Finite(RadiationDamageThreshold, 0.0, 99.0, 60.0),
            RadiationIntegrityDamagePerSecond = Finite(RadiationIntegrityDamagePerSecond, 0.0, 100.0, 0.4),
            FireOxygenDrainPerSecond = Finite(FireOxygenDrainPerSecond, 0.0, 10.0, 0.05),
            FireIntegrityDamagePerSecond = Finite(FireIntegrityDamagePerSecond, 0.0, 10.0, 0.02),
            FireHeatPerSecond = Finite(FireHeatPerSecond, 0.0, 10.0, 0.30),
            FireSpreadThreshold = Finite(FireSpreadThreshold, 0.0, 100.0, 35.0),
            FireToReactorHeatFactor = Finite(FireToReactorHeatFactor, 0.0, 10.0, 0.04),
            FireToReactorChainSeconds = Finite(FireToReactorChainSeconds, 0.0, MaxSecondsLimit, 6.0),
            FireToReactorChainIntensity = Finite(FireToReactorChainIntensity, 0.0, 100.0, 30.0),
            BreachIntegrityDamagePerSecond = Finite(BreachIntegrityDamagePerSecond, 0.0, 100.0, 0.4),
            BreachSpreadFraction = Finite(BreachSpreadFraction, 0.0, 1.0, 0.15),
            OxygenChainThreshold = Finite(OxygenChainThreshold, 0.0, 100.0, 40.0),
            MeteorImpactIntervalSeconds = Finite(MeteorImpactIntervalSeconds, 0.25, MaxSecondsLimit, 2.5),
            MeteorBreachChancePermille = Math.Clamp(MeteorBreachChancePermille, 0, 1000),
        };
    }

    /// <summary>Возвращает вес редкости (неизвестное значение — вес <see cref="DisasterRarity.Common"/>).</summary>
    /// <param name="rarity">Редкость.</param>
    public int GetRarityWeight(DisasterRarity rarity)
    {
        DisasterConfig normalized = this;
        return rarity switch
        {
            DisasterRarity.Common => normalized.RarityWeightCommon,
            DisasterRarity.Uncommon => normalized.RarityWeightUncommon,
            DisasterRarity.Rare => normalized.RarityWeightRare,
            _ => normalized.RarityWeightCommon,
        };
    }

    /// <summary>Возвращает вес тяжести (неизвестное значение — вес <see cref="DisasterSeverity.Minor"/>).</summary>
    /// <param name="severity">Тяжесть.</param>
    public int GetSeverityWeight(DisasterSeverity severity)
    {
        DisasterConfig normalized = this;
        return severity switch
        {
            DisasterSeverity.Minor => normalized.SeverityWeightMinor,
            DisasterSeverity.Moderate => normalized.SeverityWeightModerate,
            DisasterSeverity.Severe => normalized.SeverityWeightSevere,
            DisasterSeverity.Critical => normalized.SeverityWeightCritical,
            _ => normalized.SeverityWeightMinor,
        };
    }

    private static double Finite(double value, double min, double max, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
