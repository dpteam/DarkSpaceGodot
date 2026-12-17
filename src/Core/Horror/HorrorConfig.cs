using System;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Настройки подсистемы хоррорных рас Phase 0: редкость, кулдауны, стадии, страх и плен.
/// </summary>
/// <remarks>
/// <para>
/// Все значения нормализуются в <see cref="Normalize"/>: отрицательные и запредельные числа
/// клампятся, неизвестные значения перечислений заменяются безопасными, шансы задаются
/// в промилле 0..1000, поэтому формулы остаются целочисленными и культуронезависимыми.
/// </para>
/// <para>
/// Интенсивность <see cref="HorrorIntensity.Off"/> полностью выключает появление и страх,
/// <see cref="HorrorIntensity.Soft"/> замедляет эскалацию и приглушает страх,
/// <see cref="HorrorIntensity.Full"/> использует значения как есть.
/// </para>
/// </remarks>
public sealed class HorrorConfig
{
    /// <summary>Максимальная длительность любого таймера стадии, секунды.</summary>
    public const int MaxSecondsLimit = 86400;

    /// <summary>Максимальный интервал кулдауна, секунды (неделя).</summary>
    public const int MaxCooldownSeconds = 604800;

    /// <summary>Максимальный шанс появления после всех множителей, промилле.</summary>
    public const int MaxSpawnChancePermilleLimit = 10000;

    /// <summary>Длительность слота расписания по умолчанию, секунды.</summary>
    public const int DefaultSpawnSlotSeconds = 600;

    /// <summary>Базовый шанс появления в слоте по умолчанию, промилле (0,8 %).</summary>
    public const int DefaultBaseSpawnChancePermille = 8;

    /// <summary>Версия контента каталога; по умолчанию 1.</summary>
    public int ContentVersion { get; init; } = HorrorSeeds.ContentVersion;

    /// <summary>Версия правил/формул; по умолчанию 1.</summary>
    public int RulesetVersion { get; init; } = HorrorSeeds.RulesetVersion;

    /// <summary>Интенсивность хоррора; по умолчанию полная.</summary>
    public HorrorIntensity Intensity { get; init; } = HorrorIntensity.Full;

    /// <summary>Длительность слота расписания, секунды (60..86400).</summary>
    public int SpawnSlotSeconds { get; init; } = DefaultSpawnSlotSeconds;

    /// <summary>Базовый шанс появления в слоте, промилле (0..1000).</summary>
    public int BaseSpawnChancePermille { get; init; } = DefaultBaseSpawnChancePermille;

    /// <summary>Максимальный шанс после множителей, промилле (0..10000).</summary>
    public int MaxSpawnChancePermille { get; init; } = 4000;

    /// <summary>Защитное время в начале игры, секунды: до него хоррор не появляется.</summary>
    public int GraceSeconds { get; init; } = 1200;

    /// <summary>Максимум одновременно активных хоррорных встреч (1..4).</summary>
    public int MaxActiveEncounters { get; init; } = 2;

    /// <summary>Минимальный интервал между появлениями, секунды.</summary>
    public int MinSpawnGapSeconds { get; init; } = 300;

    /// <summary>Кулдаун конкретного места после появления, секунды.</summary>
    public int SiteCooldownSeconds { get; init; } = 5400;

    /// <summary>Кулдаун расы после появления, секунды.</summary>
    public int RaceCooldownSeconds { get; init; } = 3600;

    /// <summary>Длительность стадии «следы», секунды.</summary>
    public int TracksSeconds { get; init; } = 180;

    /// <summary>Длительность стадии «шёпот», секунды.</summary>
    public int WhisperSeconds { get; init; } = 120;

    /// <summary>Длительность стадии «засада», секунды.</summary>
    public int AmbushSeconds { get; init; } = 90;

    /// <summary>Длительность стадии «погоня», секунды.</summary>
    public int ChaseSeconds { get; init; } = 120;

    /// <summary>Сколько встреча живёт после погони без контакта, секунды.</summary>
    public int LingerSeconds { get; init; } = 120;

    /// <summary>Общий множитель длительности стадий, промилле (250..4000).</summary>
    public int StageScalePermille { get; init; } = 1000;

    /// <summary>Множитель шанса ночью, промилле (100..5000).</summary>
    public int NightChancePermille { get; init; } = 1800;

    /// <summary>Множитель шанса в бурю, промилле (100..5000).</summary>
    public int StormChancePermille { get; init; } = 1500;

    /// <summary>Дополнительный множитель шанса в руинах, промилле (100..5000).</summary>
    public int RuinsChancePermille { get; init; } = 1600;

    /// <summary>Множитель шанса на открытой поверхности, промилле.</summary>
    public int SurfaceChancePermille { get; init; } = 1000;

    /// <summary>Множитель шанса в пещерах, промилле.</summary>
    public int CaveChancePermille { get; init; } = 1300;

    /// <summary>Множитель шанса на месте типа «руины», промилле.</summary>
    public int RuinsSiteChancePermille { get; init; } = 1600;

    /// <summary>Множитель шанса на дрейфующем корабле, промилле.</summary>
    public int DriftShipChancePermille { get; init; } = 1200;

    /// <summary>Множитель шанса на аномальном сигнале, промилле.</summary>
    public int AnomalyChancePermille { get; init; } = 1400;

    /// <summary>Разрешить появление в безопасных зонах (по умолчанию нет).</summary>
    public bool AllowSafeZones { get; init; }

    /// <summary>Включён ли страх/рассудок.</summary>
    public bool FearEnabled { get; init; } = true;

    /// <summary>Множитель силы страха, промилле (0..2000).</summary>
    public int FearScalePermille { get; init; } = 1000;

    /// <summary>Разрешены ли летальные исходы (по умолчанию нет: fail-forward).</summary>
    public bool AllowLethalOutcomes { get; init; }

    /// <summary>Сколько провалов подряд в плену допускается до возможной гибели (1..10).</summary>
    public int MaxFailedAttemptsBeforeDeath { get; init; } = 3;

    /// <summary>Максимальное время в плену до принудительной эвакуации, секунды.</summary>
    public int CaptivityMaxSeconds { get; init; } = 7200;

    /// <summary>Интервал между «играми» пленителей, секунды (для UI/лога).</summary>
    public int CaptivityTormentIntervalSeconds { get; init; } = 300;

    /// <summary>Бонус к шансу побега, промилле (0..500).</summary>
    public int EscapeBonusPermille { get; init; }

    /// <summary>Базовый шанс вмешательства союзников, промилле.</summary>
    public int RescueBaseChancePermille { get; init; } = 250;

    /// <summary>Бонус к шансу спасения за каждого доступного союзника, промилле.</summary>
    public int AllyRescueBonusPermille { get; init; } = 150;

    /// <summary>Шанс, что выкуп примут, но всё равно обманут, промилле.</summary>
    public int RansomBetrayalPermille { get; init; } = 350;

    /// <summary>Конфигурация по умолчанию.</summary>
    public static HorrorConfig Default { get; } = new();

    /// <summary>Появляется ли хоррор при текущей интенсивности.</summary>
    public bool SpawnsEnabled => Intensity != HorrorIntensity.Off;

    /// <summary>Эффективный множитель длительности стадий (мягкий режим замедляет эскалацию).</summary>
    public int EffectiveStageScalePermille
        => Intensity == HorrorIntensity.Soft ? Math.Max(StageScalePermille, 1500) : StageScalePermille;

    /// <summary>Эффективный множитель страха (мягкий режим приглушает, выключенный — обнуляет).</summary>
    public int EffectiveFearScalePermille => Intensity switch
    {
        HorrorIntensity.Off => 0,
        HorrorIntensity.Soft => Math.Min(FearScalePermille, 500),
        HorrorIntensity.Full => FearScalePermille,
        _ => FearScalePermille,
    };

    /// <summary>Возвращает множитель шанса для типа места, промилле.</summary>
    /// <param name="siteKind">Тип места.</param>
    public int ChanceMultiplierFor(HorrorSiteKind siteKind) => siteKind switch
    {
        HorrorSiteKind.PlanetSurface => SurfaceChancePermille,
        HorrorSiteKind.Cave => CaveChancePermille,
        HorrorSiteKind.Ruins => RuinsSiteChancePermille,
        HorrorSiteKind.DriftingShip => DriftShipChancePermille,
        HorrorSiteKind.AnomalousSignal => AnomalyChancePermille,
        _ => SurfaceChancePermille,
    };

    /// <summary>Возвращает нормализованную копию настроек с безопасными значениями.</summary>
    public HorrorConfig Normalize()
    {
        HorrorIntensity intensity = Enum.IsDefined(typeof(HorrorIntensity), Intensity)
            ? Intensity
            : HorrorIntensity.Full;

        return new HorrorConfig
        {
            ContentVersion = ContentVersion < 1 ? 1 : ContentVersion,
            RulesetVersion = RulesetVersion < 1 ? 1 : RulesetVersion,
            Intensity = intensity,
            SpawnSlotSeconds = Math.Clamp(SpawnSlotSeconds, 60, MaxSecondsLimit),
            BaseSpawnChancePermille = Math.Clamp(BaseSpawnChancePermille, 0, 1000),
            MaxSpawnChancePermille = Math.Clamp(MaxSpawnChancePermille, 0, MaxSpawnChancePermilleLimit),
            GraceSeconds = Math.Clamp(GraceSeconds, 0, MaxCooldownSeconds),
            MaxActiveEncounters = Math.Clamp(MaxActiveEncounters, 1, 4),
            MinSpawnGapSeconds = Math.Clamp(MinSpawnGapSeconds, 0, MaxSecondsLimit),
            SiteCooldownSeconds = Math.Clamp(SiteCooldownSeconds, 0, MaxCooldownSeconds),
            RaceCooldownSeconds = Math.Clamp(RaceCooldownSeconds, 0, MaxCooldownSeconds),
            TracksSeconds = Math.Clamp(TracksSeconds, 10, MaxSecondsLimit),
            WhisperSeconds = Math.Clamp(WhisperSeconds, 10, MaxSecondsLimit),
            AmbushSeconds = Math.Clamp(AmbushSeconds, 10, MaxSecondsLimit),
            ChaseSeconds = Math.Clamp(ChaseSeconds, 10, MaxSecondsLimit),
            LingerSeconds = Math.Clamp(LingerSeconds, 0, MaxSecondsLimit),
            StageScalePermille = Math.Clamp(StageScalePermille, 250, 4000),
            NightChancePermille = Math.Clamp(NightChancePermille, 100, 5000),
            StormChancePermille = Math.Clamp(StormChancePermille, 100, 5000),
            RuinsChancePermille = Math.Clamp(RuinsChancePermille, 100, 5000),
            SurfaceChancePermille = Math.Clamp(SurfaceChancePermille, 100, 5000),
            CaveChancePermille = Math.Clamp(CaveChancePermille, 100, 5000),
            RuinsSiteChancePermille = Math.Clamp(RuinsSiteChancePermille, 100, 5000),
            DriftShipChancePermille = Math.Clamp(DriftShipChancePermille, 100, 5000),
            AnomalyChancePermille = Math.Clamp(AnomalyChancePermille, 100, 5000),
            AllowSafeZones = AllowSafeZones,
            FearEnabled = FearEnabled,
            FearScalePermille = Math.Clamp(FearScalePermille, 0, 2000),
            AllowLethalOutcomes = AllowLethalOutcomes,
            MaxFailedAttemptsBeforeDeath = Math.Clamp(MaxFailedAttemptsBeforeDeath, 1, 10),
            CaptivityMaxSeconds = Math.Clamp(CaptivityMaxSeconds, 300, MaxCooldownSeconds),
            CaptivityTormentIntervalSeconds = Math.Clamp(CaptivityTormentIntervalSeconds, 60, 3600),
            EscapeBonusPermille = Math.Clamp(EscapeBonusPermille, 0, 500),
            RescueBaseChancePermille = Math.Clamp(RescueBaseChancePermille, 0, 1000),
            AllyRescueBonusPermille = Math.Clamp(AllyRescueBonusPermille, 0, 500),
            RansomBetrayalPermille = Math.Clamp(RansomBetrayalPermille, 0, 1000),
        };
    }
}