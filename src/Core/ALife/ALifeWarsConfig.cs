using System;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Конфигурация опционального слоя звёздных войн A-Life Phase 3a.
/// </summary>
/// <remarks>
/// <para>
/// Слой полностью выключен по умолчанию (<see cref="Enabled"/> = <see langword="false"/>).
/// При выключенном флаге <see cref="LivingUniverse"/> не объявляет войны, не создаёт блокады,
/// беженцев и военные заказы, не меняет цены/карту/новости и остаётся детерминированным no-op
/// относительно Phase 0. Это сохраняет существующий ALife golden-digest и не затрагивает
/// <c>darkspace-snapshot-v9</c>/<c>7dcd9848…</c>.
/// </para>
/// <para>
/// Все пороги заданы целыми числами: отношения — −1000..+1000, прочие скаляры — permille/секунды.
/// Шаг войн совпадает с шагом фракций (<see cref="ALifeConfig.FactionStepSeconds"/>), поэтому
/// отдельного бюджета/таймера не требуется.
/// </para>
/// </remarks>
public sealed class ALifeWarsConfig
{
    /// <summary>Включает слой войн. По умолчанию <see langword="false"/>.</summary>
    public bool Enabled { get; init; }

    /// <summary>Порог отношений, при котором возможно объявление войны (включительно).</summary>
    public int WarDeclarationRelation { get; init; } = -200;

    /// <summary>Порог отношений для заключения союза (включительно).</summary>
    public int AllianceRelation { get; init; } = 500;

    /// <summary>Порог отношений, ниже которого союз распадается.</summary>
    public int AllianceBreakRelation { get; init; } = 200;

    /// <summary>Минимальная агрессия хотя бы одной стороны для объявления войны.</summary>
    public int WarDeclarationAggression { get; init; } = 450;

    /// <summary>Минимальная военная сила хотя бы одной стороны для объявления войны.</summary>
    public int MinMilitaryForWar { get; init; } = 200;

    /// <summary>Максимум одновременных активных войн во вселенной.</summary>
    public int MaxActiveWars { get; init; } = 2;

    /// <summary>Максимум одновременных союзов.</summary>
    public int MaxAlliances { get; init; } = 2;

    /// <summary>Вероятность объявления войны подходящей парой за один шаг, permille.</summary>
    public int WarChancePermille { get; init; } = 120;

    /// <summary>Вероятность заключения союза подходящей парой за один шаг, permille.</summary>
    public int AllianceChancePermille { get; init; } = 60;

    /// <summary>Разница очков, достаточная для военной победы.</summary>
    public int WarVictoryScore { get; init; } = 900;

    /// <summary>Разница очков, считающаяся решающей при перемирии по таймеру.</summary>
    public int WarDecisiveScore { get; init; } = 250;

    /// <summary>Разница очков, при которой фронт захватывает систему.</summary>
    public int FrontCaptureLead { get; init; } = 220;

    /// <summary>Максимальная длительность войны в игровых секундах до принудительного перемирия.</summary>
    public long MaxWarDurationSeconds { get; init; } = 45L * 300;

    /// <summary>Кулдаун перед повторным объявлением войны той же паре, игровые секунды.</summary>
    public long WarCooldownSeconds { get; init; } = 10L * 300;

    /// <summary>Прирост усталости от войны каждой стороны за шаг, permille.</summary>
    public int WarWearinessPerStep { get; init; } = 12;

    /// <summary>Порог усталости, после которого война завершается перемирием, permille.</summary>
    public int PeaceWearinessPermille { get; init; } = 750;

    /// <summary>Минимальная стартовая интенсивность войны, permille.</summary>
    public int IntensityStartMin { get; init; } = 180;

    /// <summary>Максимальная стартовая интенсивность войны, permille.</summary>
    public int IntensityStartMax { get; init; } = 360;

    /// <summary>Прирост интенсивности за шаг войны, permille.</summary>
    public int IntensityGainPerStep { get; init; } = 35;

    /// <summary>Порог интенсивности для включения блокады фронтовой системы, permille.</summary>
    public int BlockadeIntensityThreshold { get; init; } = 500;

    /// <summary>Максимальный прирост очков за одно сражение.</summary>
    public int BattleScoreStep { get; init; } = 35;

    /// <summary>Делитель разницы сил при расчёте очков сражения.</summary>
    public int BattleScoreDivisor { get; init; } = 12;

    /// <summary>Симметричный шум силы стороны в сражении.</summary>
    public int BattleNoise { get; init; } = 60;

    /// <summary>Бонус к силе стороны за союзника, воюющего с тем же врагом.</summary>
    public int AllianceSupportPower { get; init; } = 80;

    /// <summary>Максимум активных потоков беженцев.</summary>
    public int MaxRefugeeFlows { get; init; } = 3;

    /// <summary>Сколько условных беженцев перемещается за шаг войны.</summary>
    public int RefugeePerStep { get; init; } = 200;

    /// <summary>Снижение счастья источника беженцев за шаг, permille.</summary>
    public int RefugeeHappinessPenalty { get; init; } = 60;

    /// <summary>Максимум хранимых завершённых войн (история новостей/снимков).</summary>
    public int MaxWarHistory { get; init; } = 8;

    /// <summary>Важность новости об объявлении войны, 0..1000.</summary>
    public int WarNewsImportance { get; init; } = 850;

    /// <summary>Важность новости о мире/перемирии, 0..1000.</summary>
    public int PeaceNewsImportance { get; init; } = 800;

    /// <summary>Важность новости о блокаде, 0..1000.</summary>
    public int BlockadeNewsImportance { get; init; } = 700;

    /// <summary>Важность новости о беженцах, 0..1000.</summary>
    public int RefugeeNewsImportance { get; init; } = 650;

    /// <summary>Важность новости о военном заказе, 0..1000.</summary>
    public int MilitaryOrderNewsImportance { get; init; } = 600;

    /// <summary>Давление на отношения воюющих сторон за шаг (в сторону минуса).</summary>
    public int WarRelationPressurePerStep { get; init; } = 6;

    /// <summary>Давление на отношения союзников за шаг (в сторону плюса).</summary>
    public int AllianceRelationPressurePerStep { get; init; } = 2;

    /// <summary>Штраф к репутации агрессора для внешних систем (например, игрока).</summary>
    public int AggressorReputationPenalty { get; init; } = 80;

    /// <summary>Бонус к репутации обороняющейся стороны.</summary>
    public int DefenderReputationBonus { get; init; } = 40;

    /// <summary>Максимальная военная добавка к равновесному спросу, permille.</summary>
    public int WarDemandBiasPermille { get; init; } = 300;

    /// <summary>Добавка к спросу от потока беженцев, permille.</summary>
    public int RefugeeDemandBiasPermille { get; init; } = 250;

    /// <summary>Добавка к цене при блокаде, permille.</summary>
    public int BlockadePriceBiasPermille { get; init; } = 200;

    /// <summary>Максимальная военная добавка к цене, permille.</summary>
    public int WarPriceBiasPermille { get; init; } = 250;

    /// <summary>Базовый объём военного заказа, единицы товара.</summary>
    public int MilitaryOrderBaseVolume { get; init; } = 20;

    /// <summary>Дополнительный объём заказа на единицу интенсивности, единицы.</summary>
    public int MilitaryOrderVolumePerIntensity { get; init; } = 30;

    /// <summary>Маржа награды за военный заказ относительно базовой цены, permille.</summary>
    public int MilitaryOrderRewardMarginPermille { get; init; } = 1400;

    /// <summary>Время жизни военного заказа, игровые секунды.</summary>
    public long MilitaryOrderLifetimeSeconds { get; init; } = 900;

    /// <summary>Максимум военных заказов в снимке.</summary>
    public int MaxMilitaryOrders { get; init; } = 12;

    /// <summary>Выключенная конфигурация (no-op).</summary>
    public static ALifeWarsConfig Disabled { get; } = new();

    /// <summary>Готовая включённая конфигурация для тестов/отладочного harness.</summary>
    public static ALifeWarsConfig Phase3Enabled { get; } = new() { Enabled = true };

    /// <summary>Проверяет корректность значений конфигурации.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если порог, период или лимит некорректен.</exception>
    public void Validate()
    {
        RequireRelation(WarDeclarationRelation, nameof(WarDeclarationRelation));
        RequireRelation(AllianceRelation, nameof(AllianceRelation));
        RequireRelation(AllianceBreakRelation, nameof(AllianceBreakRelation));

        if (AllianceRelation < WarDeclarationRelation)
        {
            throw new ArgumentOutOfRangeException(
                nameof(AllianceRelation),
                AllianceRelation,
                "Порог союза не может быть ниже порога войны.");
        }

        RequireNonNegative(WarDeclarationAggression, nameof(WarDeclarationAggression));
        RequireNonNegative(MinMilitaryForWar, nameof(MinMilitaryForWar));
        RequirePositive(MaxActiveWars, nameof(MaxActiveWars));
        RequirePositive(MaxAlliances, nameof(MaxAlliances));
        RequireChance(WarChancePermille, nameof(WarChancePermille));
        RequireChance(AllianceChancePermille, nameof(AllianceChancePermille));
        RequirePositive(WarVictoryScore, nameof(WarVictoryScore));
        RequireNonNegative(WarDecisiveScore, nameof(WarDecisiveScore));
        RequirePositive(FrontCaptureLead, nameof(FrontCaptureLead));
        RequirePositive(MaxWarDurationSeconds, nameof(MaxWarDurationSeconds));
        RequirePositive(WarCooldownSeconds, nameof(WarCooldownSeconds));
        RequireNonNegative(WarWearinessPerStep, nameof(WarWearinessPerStep));
        RequireChance(PeaceWearinessPermille, nameof(PeaceWearinessPermille));
        RequireIntensity(IntensityStartMin, nameof(IntensityStartMin));
        RequireIntensity(IntensityStartMax, nameof(IntensityStartMax));
        if (IntensityStartMax < IntensityStartMin)
        {
            throw new ArgumentOutOfRangeException(
                nameof(IntensityStartMax),
                IntensityStartMax,
                "Верхняя стартовая интенсивность ниже нижней.");
        }

        RequireIntensity(IntensityGainPerStep, nameof(IntensityGainPerStep));
        RequireIntensity(BlockadeIntensityThreshold, nameof(BlockadeIntensityThreshold));
        RequirePositive(BattleScoreStep, nameof(BattleScoreStep));
        RequirePositive(BattleScoreDivisor, nameof(BattleScoreDivisor));
        RequireNonNegative(BattleNoise, nameof(BattleNoise));
        RequireNonNegative(AllianceSupportPower, nameof(AllianceSupportPower));
        RequirePositive(MaxRefugeeFlows, nameof(MaxRefugeeFlows));
        RequirePositive(RefugeePerStep, nameof(RefugeePerStep));
        RequireNonNegative(RefugeeHappinessPenalty, nameof(RefugeeHappinessPenalty));
        RequirePositive(MaxWarHistory, nameof(MaxWarHistory));
        RequireImportance(WarNewsImportance, nameof(WarNewsImportance));
        RequireImportance(PeaceNewsImportance, nameof(PeaceNewsImportance));
        RequireImportance(BlockadeNewsImportance, nameof(BlockadeNewsImportance));
        RequireImportance(RefugeeNewsImportance, nameof(RefugeeNewsImportance));
        RequireImportance(MilitaryOrderNewsImportance, nameof(MilitaryOrderNewsImportance));
        RequireNonNegative(WarRelationPressurePerStep, nameof(WarRelationPressurePerStep));
        RequireNonNegative(AllianceRelationPressurePerStep, nameof(AllianceRelationPressurePerStep));
        RequireNonNegative(AggressorReputationPenalty, nameof(AggressorReputationPenalty));
        RequireNonNegative(DefenderReputationBonus, nameof(DefenderReputationBonus));
        RequireNonNegative(WarDemandBiasPermille, nameof(WarDemandBiasPermille));
        RequireNonNegative(RefugeeDemandBiasPermille, nameof(RefugeeDemandBiasPermille));
        RequireNonNegative(BlockadePriceBiasPermille, nameof(BlockadePriceBiasPermille));
        RequireNonNegative(WarPriceBiasPermille, nameof(WarPriceBiasPermille));
        RequirePositive(MilitaryOrderBaseVolume, nameof(MilitaryOrderBaseVolume));
        RequireNonNegative(MilitaryOrderVolumePerIntensity, nameof(MilitaryOrderVolumePerIntensity));
        RequirePositive(MilitaryOrderRewardMarginPermille, nameof(MilitaryOrderRewardMarginPermille));
        RequirePositive(MilitaryOrderLifetimeSeconds, nameof(MilitaryOrderLifetimeSeconds));
        RequirePositive(MaxMilitaryOrders, nameof(MaxMilitaryOrders));
    }

    private static void RequireRelation(int value, string name)
    {
        if (value < FactionState.MinRelation || value > FactionState.MaxRelation)
        {
            throw new ArgumentOutOfRangeException(name, value, "Отношение должно быть в диапазоне −1000..+1000.");
        }
    }

    private static void RequireChance(int value, string name)
    {
        if (value < 0 || value > 1000)
        {
            throw new ArgumentOutOfRangeException(name, value, "Значение permille должно быть в диапазоне 0..1000.");
        }
    }

    private static void RequireIntensity(int value, string name)
    {
        if (value < 0 || value > 1000)
        {
            throw new ArgumentOutOfRangeException(name, value, "Интенсивность должна быть в диапазоне 0..1000.");
        }
    }

    private static void RequireImportance(int value, string name)
    {
        if (value < 0 || value > 1000)
        {
            throw new ArgumentOutOfRangeException(name, value, "Важность должна быть в диапазоне 0..1000.");
        }
    }

    private static void RequirePositive(int value, string name)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Значение должно быть положительным.");
        }
    }

    private static void RequirePositive(long value, string name)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Значение должно быть положительным.");
        }
    }

    private static void RequireNonNegative(int value, string name)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(name, value, "Значение не может быть отрицательным.");
        }
    }
}