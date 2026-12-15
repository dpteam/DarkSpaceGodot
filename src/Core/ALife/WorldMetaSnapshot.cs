using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.ALife;

/// <summary>Наблюдаемая сводка фракции для меты мира.</summary>
public sealed class FactionMeta
{
    /// <summary>Идентификатор фракции.</summary>
    public FactionType Faction { get; init; }

    /// <summary>Условная казна.</summary>
    public int Treasury { get; init; }

    /// <summary>Военная сила 0..1000.</summary>
    public int MilitaryStrength { get; init; }

    /// <summary>Стабильность, permille.</summary>
    public int StabilityPermille { get; init; }

    /// <summary>Агрессия, permille.</summary>
    public int AggressionPermille { get; init; }

    /// <summary>Усталость от войны, permille.</summary>
    public int WarWearinessPermille { get; init; }

    /// <summary>Текущая цель.</summary>
    public FactionGoal Goal { get; init; }

    /// <summary>Симметричные отношения 4×4 (индекс — значение <see cref="FactionType"/>).</summary>
    public int[] Relations { get; init; } = Array.Empty<int>();

    /// <summary>Секунда последнего шага фракции.</summary>
    public long LastStepSecond { get; init; }
}

/// <summary>Наблюдаемая сводка клетки системы для меты мира.</summary>
public sealed class SystemCellMeta
{
    /// <summary>Ключ системы.</summary>
    public SystemKey Key { get; init; }

    /// <summary>Имя системы.</summary>
    public string SystemName { get; init; } = string.Empty;

    /// <summary>Есть ли станция.</summary>
    public bool HasStation { get; init; }

    /// <summary>Тип экономики.</summary>
    public EconomyType Economy { get; init; }

    /// <summary>Контролирующая фракция.</summary>
    public FactionType ControllingFaction { get; init; }

    /// <summary>Флаги станции.</summary>
    public StationFlags Flags { get; init; }

    /// <summary>Безопасность, permille.</summary>
    public int SecurityPermille { get; init; }

    /// <summary>Пиратская активность, permille.</summary>
    public int PirateHeatPermille { get; init; }

    /// <summary>Настроение, permille.</summary>
    public int HappinessPermille { get; init; }

    /// <summary>Процветание, permille.</summary>
    public int ProsperityPermille { get; init; }

    /// <summary>Население, условные единицы.</summary>
    public int Population { get; init; }

    /// <summary>Просчитанная секунда клетки.</summary>
    public long LastEvaluatedSecond { get; init; }

    /// <summary>Якорная ли клетка.</summary>
    public bool Anchored { get; init; }

    /// <summary>Активна ли клетка.</summary>
    public bool Active { get; init; }

    /// <summary>Счётчик шагов с последнего социального обновления.</summary>
    public int SocialStepCounter { get; init; }

    /// <summary>Номер локальных суток (эпоха событий).</summary>
    public int LocalDay { get; init; }

    /// <summary>Счётчик новостей клетки.</summary>
    public int NewsCount { get; init; }

    /// <summary>Снимок станции или <see langword="null"/>, если станции нет.</summary>
    public StationSnapshot? Station { get; init; }
}

/// <summary>
/// Мета-снимок мира A-Life (отдельный от <c>SimulationSnapshot</c>).
/// </summary>
/// <remarks>
/// Phase 0 placeholder для UI/сети/тестов: упорядочен детерминированно (фракции — по enum,
/// клетки — по <see cref="SystemKey.Pack"/>, новости — по (CreatedSecond, SourceSystem, NewsId)).
/// </remarks>
public sealed class WorldMetaSnapshot
{
    /// <summary>Версия формата меты.</summary>
    public string FormatVersion { get; init; } = WorldMetaDigest.FormatVersion;

    /// <summary>Игровые секунды часов A-Life.</summary>
    public long ClockSeconds { get; init; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; init; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; init; }

    /// <summary>Сводки фракций в порядке enum.</summary>
    public FactionMeta[] Factions { get; init; } = Array.Empty<FactionMeta>();

    /// <summary>Сводки клеток в порядке возрастания упакованного ключа.</summary>
    public SystemCellMeta[] Cells { get; init; } = Array.Empty<SystemCellMeta>();

    /// <summary>Новости в детерминированном порядке.</summary>
    public WorldNewsItem[] News { get; init; } = Array.Empty<WorldNewsItem>();

    /// <summary>Необязательный снимок текущей станции (заполняется через CaptureMeta(current)).</summary>
    public StationSnapshot? CurrentStation { get; init; }
}

/// <summary>
/// Дельта меты мира (Phase 0 placeholder для будущего 2-Гц канала WorldMeta).
/// </summary>
/// <remarks>В Phase 0 содержит только списки изменившихся клеток и новых новостей.</remarks>
public sealed class WorldDelta
{
    /// <summary>Время базового снимка, секунды.</summary>
    public long FromSecond { get; init; }

    /// <summary>Время текущего снимка, секунды.</summary>
    public long ToSecond { get; init; }

    /// <summary>Ключи изменившихся клеток (отсортированы).</summary>
    public SystemKey[] ChangedCells { get; init; } = Array.Empty<SystemKey>();

    /// <summary>Идентификаторы новых новостей (отсортированы).</summary>
    public ulong[] NewNewsIds { get; init; } = Array.Empty<ulong>();

    /// <summary>Пуста ли дельта.</summary>
    public bool IsEmpty => ChangedCells.Length == 0 && NewNewsIds.Length == 0;

    /// <summary>Создаёт пустую дельту на заданной секунде.</summary>
    public static WorldDelta Empty(long second) => new() { FromSecond = second, ToSecond = second };
}
