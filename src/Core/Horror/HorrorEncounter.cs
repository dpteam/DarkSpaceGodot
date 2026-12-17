using System;

namespace DarkSpace.Core.Horror;

/// <summary>Снимок хоррорной встречи для UI/журнала (только данные).</summary>
public sealed class HorrorEncounterSnapshot
{
    /// <summary>Идентификатор встречи.</summary>
    public ulong Id { get; init; }

    /// <summary>Слаг расы.</summary>
    public required string RaceId { get; init; }

    /// <summary>Название расы.</summary>
    public required string RaceName { get; init; }

    /// <summary>Эпитет расы.</summary>
    public required string Epithet { get; init; }

    /// <summary>Вид существа.</summary>
    public HorrorRaceKind Kind { get; init; }

    /// <summary>Тип места.</summary>
    public HorrorSiteKind SiteKind { get; init; }

    /// <summary>Биом места.</summary>
    public HorrorBiome Biome { get; init; }

    /// <summary>Ключ места.</summary>
    public ulong SiteKey { get; init; }

    /// <summary>Текущая стадия.</summary>
    public HorrorEncounterStage Stage { get; init; }

    /// <summary>Игровая секунда появления.</summary>
    public long SpawnedAtSecond { get; init; }

    /// <summary>Игровая секунда входа в текущую стадию.</summary>
    public long StageEnteredAtSecond { get; init; }

    /// <summary>Игровая секунда следующей стадии.</summary>
    public long NextStageAtSecond { get; init; }

    /// <summary>Игровая секунда исчезновения встречи.</summary>
    public long ExpiresAtSecond { get; init; }

    /// <summary>Размер группы (детерминирован от сида).</summary>
    public int PackSize { get; init; }

    /// <summary>Сколько предупреждений уже показано.</summary>
    public int WarningsShown { get; init; }

    /// <summary>Текст текущего предупреждения.</summary>
    public string Warning { get; init; } = string.Empty;

    /// <summary>Истекла ли встреча к моменту снимка.</summary>
    public bool Expired { get; init; }

    /// <summary>Текущий шанс захвата при провале, промилле.</summary>
    public int CaptureChancePermille { get; init; }

    /// <summary>Возвращает культуронезависимое описание снимка.</summary>
    public string Describe()
        => $"{RaceName} [{Stage}] site={SiteKey} pack={PackSize} captures={CaptureChancePermille}/1000";
}

/// <summary>
/// Экземпляр хоррорной встречи: раса, место и детерминированная эскалация
/// «следы → шёпот → засада → погоня → плен».
/// </summary>
/// <remarks>
/// <para>
/// Стадии зависят только от игрового времени и настроек: <see cref="StageAt"/> — чистая функция,
/// <see cref="AdvanceTo"/> лишь фиксирует переход. Никаких системных часов и случайности.
/// </para>
/// <para>
/// Экземпляр не мутирует мир и не содержит движковых типов; последствия применяет интегратор.
/// </para>
/// </remarks>
public sealed class HorrorEncounter
{
    private readonly HorrorConfig _config;

    /// <summary>Создаёт встречу при появлении (используется планировщиком).</summary>
    /// <param name="id">Идентификатор встречи.</param>
    /// <param name="seed">Производный сид.</param>
    /// <param name="race">Раса.</param>
    /// <param name="site">Место.</param>
    /// <param name="spawnedAtSecond">Игровая секунда появления.</param>
    /// <param name="config">Нормализованные настройки.</param>
    internal HorrorEncounter(
        ulong id,
        ulong seed,
        HorrorRaceDefinition race,
        HorrorSiteDescriptor site,
        long spawnedAtSecond,
        HorrorConfig config)
    {
        Id = id;
        Seed = seed;
        Race = race;
        SiteKind = site.Kind;
        Biome = site.Biome;
        SiteKey = site.SiteKey;
        SpawnedAtSecond = Math.Max(0, spawnedAtSecond);
        Stage = HorrorEncounterStage.Tracks;
        StageEnteredAtSecond = SpawnedAtSecond;
        PackSize = ComputePackSize(seed, race);
        _config = config;

        long expires = SpawnedAtSecond;
        for (int stage = (int)HorrorEncounterStage.Tracks; stage < (int)HorrorEncounterStage.Captivity; stage++)
        {
            expires += StageDurationSeconds((HorrorEncounterStage)stage);
        }

        ExpiresAtSecond = expires + Math.Max(0, config.LingerSeconds);
    }

    /// <summary>Восстанавливает встречу из сохранения.</summary>
    /// <param name="id">Идентификатор встречи.</param>
    /// <param name="seed">Производный сид.</param>
    /// <param name="race">Раса.</param>
    /// <param name="siteKind">Тип места.</param>
    /// <param name="biome">Биом.</param>
    /// <param name="siteKey">Ключ места.</param>
    /// <param name="spawnedAtSecond">Игровая секунда появления.</param>
    /// <param name="expiresAtSecond">Игровая секунда исчезновения.</param>
    /// <param name="stage">Текущая стадия.</param>
    /// <param name="stageEnteredAtSecond">Секунда входа в стадию.</param>
    /// <param name="warningsShown">Число показанных предупреждений.</param>
    /// <param name="config">Нормализованные настройки.</param>
    internal HorrorEncounter(
        ulong id,
        ulong seed,
        HorrorRaceDefinition race,
        HorrorSiteKind siteKind,
        HorrorBiome biome,
        ulong siteKey,
        long spawnedAtSecond,
        long expiresAtSecond,
        HorrorEncounterStage stage,
        long stageEnteredAtSecond,
        int warningsShown,
        HorrorConfig config)
    {
        Id = id;
        Seed = seed;
        Race = race;
        SiteKind = siteKind;
        Biome = biome;
        SiteKey = siteKey;
        SpawnedAtSecond = spawnedAtSecond;
        ExpiresAtSecond = expiresAtSecond;
        Stage = stage;
        StageEnteredAtSecond = stageEnteredAtSecond;
        WarningsShown = warningsShown;
        PackSize = ComputePackSize(seed, race);
        _config = config;
    }

    /// <summary>Идентификатор встречи.</summary>
    public ulong Id { get; }

    /// <summary>Производный сид встречи (определяет размер группы и исходы).</summary>
    public ulong Seed { get; }

    /// <summary>Раса встречи.</summary>
    public HorrorRaceDefinition Race { get; }

    /// <summary>Слаг расы.</summary>
    public string RaceId => Race.Id;

    /// <summary>Тип места.</summary>
    public HorrorSiteKind SiteKind { get; }

    /// <summary>Биом места.</summary>
    public HorrorBiome Biome { get; }

    /// <summary>Ключ места.</summary>
    public ulong SiteKey { get; }

    /// <summary>Игровая секунда появления.</summary>
    public long SpawnedAtSecond { get; }

    /// <summary>Игровая секунда исчезновения встречи.</summary>
    public long ExpiresAtSecond { get; }

    /// <summary>Текущая зафиксированная стадия.</summary>
    public HorrorEncounterStage Stage { get; private set; }

    /// <summary>Игровая секунда входа в текущую стадию.</summary>
    public long StageEnteredAtSecond { get; private set; }

    /// <summary>Сколько предупреждений уже показано.</summary>
    public int WarningsShown { get; private set; }

    /// <summary>Размер группы.</summary>
    public int PackSize { get; }

    /// <summary>Настройки, с которыми создана встреча.</summary>
    public HorrorConfig Config => _config;

    /// <summary>Игровая секунда перехода на следующую стадию; для плена — текущая секунда.</summary>
    public long NextStageAtSecond
        => Stage >= HorrorEncounterStage.Captivity
            ? StageEnteredAtSecond
            : StageEnteredAtSecond + StageDurationSeconds(Stage);

    /// <summary>Текст предупреждения для текущей стадии.</summary>
    public string Warning => Race.WarningFor(Stage);

    /// <summary>Истекла ли встреча к указанной секунде.</summary>
    /// <param name="nowSeconds">Игровая секунда.</param>
    public bool IsExpiredAt(long nowSeconds) => nowSeconds > ExpiresAtSecond;

    /// <summary>Длительность стадии с учётом расы и интенсивности, секунды (не меньше 1).</summary>
    /// <param name="stage">Стадия.</param>
    public int StageDurationSeconds(HorrorEncounterStage stage)
    {
        int baseSeconds = stage switch
        {
            HorrorEncounterStage.Tracks => _config.TracksSeconds,
            HorrorEncounterStage.Whisper => _config.WhisperSeconds,
            HorrorEncounterStage.Ambush => _config.AmbushSeconds,
            HorrorEncounterStage.Chase => _config.ChaseSeconds,
            _ => 0,
        };

        if (baseSeconds <= 0)
        {
            return 1;
        }

        long scaled = baseSeconds * 1000L / Math.Max(200, Race.EscalationPermille);
        scaled = scaled * _config.EffectiveStageScalePermille / 1000L;
        return (int)Math.Clamp(scaled, 1, HorrorConfig.MaxSecondsLimit);
    }

    /// <summary>
    /// Возвращает стадию на указанную секунду без изменения состояния.
    /// </summary>
    /// <param name="nowSeconds">Игровая секунда.</param>
    public HorrorEncounterStage StageAt(long nowSeconds)
    {
        HorrorEncounterStage stage = Stage;
        long entered = StageEnteredAtSecond;
        if (nowSeconds <= entered)
        {
            return stage;
        }

        while (stage < HorrorEncounterStage.Captivity)
        {
            long next = entered + StageDurationSeconds(stage);
            if (nowSeconds < next)
            {
                break;
            }

            entered = next;
            stage++;
        }

        return stage;
    }

    /// <summary>
    /// Фиксирует переходы стадий к указанной секунде.
    /// </summary>
    /// <param name="nowSeconds">Игровая секунда.</param>
    /// <returns>Число пройденных переходов (0 — стадия не изменилась).</returns>
    public int AdvanceTo(long nowSeconds)
    {
        int transitions = 0;
        while (Stage < HorrorEncounterStage.Captivity)
        {
            long next = StageEnteredAtSecond + StageDurationSeconds(Stage);
            if (nowSeconds < next)
            {
                break;
            }

            Stage++;
            StageEnteredAtSecond = next;
            WarningsShown++;
            transitions++;
        }

        return transitions;
    }

    /// <summary>Текущий шанс захвата при провале, промилле (0 — захват невозможен).</summary>
    /// <param name="nowSeconds">Игровая секунда.</param>
    public int CaptureChancePermille(long nowSeconds)
    {
        HorrorEncounterStage stage = StageAt(nowSeconds);
        return stage switch
        {
            HorrorEncounterStage.Tracks => 0,
            HorrorEncounterStage.Whisper => 0,
            HorrorEncounterStage.Ambush => Math.Clamp(Race.CaptureChancePermille / 2, 0, 1000),
            HorrorEncounterStage.Chase => Math.Clamp(Race.CaptureChancePermille, 0, 1000),
            _ => 1000,
        };
    }

    /// <summary>Создаёт снимок встречи на указанную секунду.</summary>
    /// <param name="nowSeconds">Игровая секунда.</param>
    public HorrorEncounterSnapshot ToSnapshot(long nowSeconds)
    {
        HorrorEncounterStage stage = StageAt(nowSeconds);
        return new HorrorEncounterSnapshot
        {
            Id = Id,
            RaceId = Race.Id,
            RaceName = Race.Name,
            Epithet = Race.Epithet,
            Kind = Race.Kind,
            SiteKind = SiteKind,
            Biome = Biome,
            SiteKey = SiteKey,
            Stage = stage,
            SpawnedAtSecond = SpawnedAtSecond,
            StageEnteredAtSecond = StageEnteredAtSecond,
            NextStageAtSecond = NextStageAtSecond,
            ExpiresAtSecond = ExpiresAtSecond,
            PackSize = PackSize,
            WarningsShown = WarningsShown,
            Warning = Race.WarningFor(stage),
            Expired = IsExpiredAt(nowSeconds),
            CaptureChancePermille = CaptureChancePermille(nowSeconds),
        };
    }

    /// <summary>Возвращает культуронезависимое описание встречи.</summary>
    public string Describe()
        => $"{Race.Name} [{Stage}] site={SiteKey} spawned={SpawnedAtSecond} expires={ExpiresAtSecond}";

    private static int ComputePackSize(ulong seed, HorrorRaceDefinition race)
    {
        int range = race.PackMax - race.PackMin + 1;
        if (range <= 1)
        {
            return race.PackMin;
        }

        return race.PackMin + (int)(seed % (ulong)range);
    }
}