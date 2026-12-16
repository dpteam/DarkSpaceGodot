using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Factions;

/// <summary>Внутреннее политическое состояние одной фракции (лидер и время его смены).</summary>
internal sealed class FactionPoliticalState
{
    public int LeaderIndex { get; set; }

    public string LeaderName { get; set; } = string.Empty;

    public long LastLeaderChangeSecond { get; set; }
}

/// <summary>
/// Состояние модуля фракций и политики: репутация акторов, межфракционные отношения,
/// лидеры, активные события, политические эффекты и кулдауны.
/// </summary>
/// <remarks>
/// <para>
/// Создаётся через <see cref="FactionSystem.CreateState"/> и изменяется только методами
/// <see cref="FactionSystem"/> (или восстанавливается из проверенного сохранения). Публичные
/// свойства и снимки возвращают копии/только чтение, чтобы UI не мог мутировать состояние.
/// </para>
/// <para>
/// Репутация хранится по акторам (строковый идентификатор; <see cref="PlayerActorId"/> — игрок),
/// для каждого актора — массив из 6 значений в диапазоне −1000…+1000. Отношения — симметричная
/// матрица 6×6 в диапазоне −1000…+1000, диагональ равна 0.
/// </para>
/// </remarks>
public sealed class FactionState
{
    /// <summary>Количество фракций (равно <see cref="FactionCatalog.FactionCount"/>).</summary>
    public const int FactionCount = FactionCatalog.FactionCount;

    /// <summary>Минимальная репутация актора у фракции.</summary>
    public const int MinReputation = FactionCatalog.MinReputation;

    /// <summary>Максимальная репутация актора у фракции.</summary>
    public const int MaxReputation = FactionCatalog.MaxReputation;

    /// <summary>Минимальное значение межфракционных отношений.</summary>
    public const int MinRelation = FactionCatalog.MinRelation;

    /// <summary>Максимальное значение межфракционных отношений.</summary>
    public const int MaxRelation = FactionCatalog.MaxRelation;

    /// <summary>Идентификатор актора «игрок» по умолчанию.</summary>
    public const string PlayerActorId = "player";

    /// <summary>Максимальная длина идентификатора актора/клана.</summary>
    public const int MaxActorIdLength = 64;

    /// <summary>Максимальное число хранимых последних исходов (кольцо для UI/диагностики).</summary>
    public const int MaxRecentOutcomes = 8;

    internal int[] RelationMatrixValue = Array.Empty<int>();
    internal readonly Dictionary<string, int[]> ActorReputations = new(StringComparer.Ordinal);
    internal readonly FactionPoliticalState[] Politics = new FactionPoliticalState[FactionCount];
    internal readonly List<FactionEventInstance> ActiveEventsValue = new();
    internal readonly List<FactionPolicyEffect> ActiveEffectsValue = new();
    internal readonly List<FactionEventOutcome> RecentOutcomesValue = new();
    internal readonly Dictionary<FactionEventType, long> LastTriggeredValue = new();

    internal FactionState(ulong worldSeed, FactionConfig config, ulong root)
    {
        WorldSeed = worldSeed;
        Config = config;
        Root = root;
        RelationMatrixValue = new int[FactionCount * FactionCount];
        for (int i = 0; i < FactionCount; i++)
        {
            Politics[i] = new FactionPoliticalState();
        }
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Нормализованная конфигурация модуля.</summary>
    public FactionConfig Config { get; }

    /// <summary>Корневой сид политики (см. <see cref="FactionSeeds.Root(ulong, int, int)"/>).</summary>
    public ulong Root { get; }

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond { get; internal set; }

    /// <summary>Секунда следующей плановой проверки появления события.</summary>
    public long NextCheckSecond { get; internal set; }

    /// <summary>Начало текущего бюджетного окна событий.</summary>
    public long WindowStartSecond { get; internal set; }

    /// <summary>Число событий, сгенерированных в текущем бюджетном окне.</summary>
    public int EventsInWindow { get; internal set; }

    /// <summary>Счётчик сгенерированных событий (входит в сид идентификаторов).</summary>
    public int EventSequence { get; internal set; }

    /// <summary>Активные (ожидающие выбора) события в порядке генерации (копия).</summary>
    public IReadOnlyList<FactionEventInstance> ActiveEvents
        => new ReadOnlyCollection<FactionEventInstance>(new List<FactionEventInstance>(ActiveEventsValue));

    /// <summary>Активные политические эффекты в порядке создания (копия).</summary>
    public IReadOnlyList<FactionPolicyEffect> ActiveEffects
        => new ReadOnlyCollection<FactionPolicyEffect>(new List<FactionPolicyEffect>(ActiveEffectsValue));

    /// <summary>Последние исходы событий (до <see cref="MaxRecentOutcomes"/>), в порядке разрешения (копия).</summary>
    public IReadOnlyList<FactionEventOutcome> RecentOutcomes
        => new ReadOnlyCollection<FactionEventOutcome>(new List<FactionEventOutcome>(RecentOutcomesValue));

    /// <summary>Возвращает репутацию актора у фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="actorId">Идентификатор актора; <see langword="null"/> или пусто — игрок.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    /// <exception cref="ArgumentException">Если идентификатор актора слишком длинный.</exception>
    public int GetReputation(FactionId faction, string? actorId = null)
    {
        FactionDefinition definition = FactionCatalog.GetById(faction);
        string actor = NormalizeActorId(actorId);
        if (ActorReputations.TryGetValue(actor, out int[]? reputations))
        {
            return reputations[FactionCatalog.Index(faction)];
        }

        return definition.StartingReputation;
    }

    /// <summary>Возвращает отношение между двумя фракциями (для одинаковых — <see cref="MaxRelation"/>).</summary>
    /// <param name="first">Первая фракция.</param>
    /// <param name="second">Вторая фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public int GetRelation(FactionId first, FactionId second)
    {
        int a = FactionCatalog.Index(first);
        int b = FactionCatalog.Index(second);
        if (a == b)
        {
            return MaxRelation;
        }

        return RelationMatrixValue[(a * FactionCount) + b];
    }

    /// <summary>Возвращает имя текущего лидера фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public string GetLeaderName(FactionId faction) => Politics[FactionCatalog.Index(faction)].LeaderName;

    /// <summary>Возвращает индекс текущего лидера фракции в списке кандидатов.</summary>
    /// <param name="faction">Фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public int GetLeaderIndex(FactionId faction) => Politics[FactionCatalog.Index(faction)].LeaderIndex;

    /// <summary>Возвращает секунду последней смены лидера фракции (0 — лидер начальный).</summary>
    /// <param name="faction">Фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public long GetLastLeaderChangeSecond(FactionId faction)
        => Politics[FactionCatalog.Index(faction)].LastLeaderChangeSecond;

    /// <summary>Проверяет, активна ли схизма у фракции на текущую секунду.</summary>
    /// <param name="faction">Фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public bool HasActiveSchism(FactionId faction)
    {
        FactionCatalog.GetById(faction);
        for (int i = 0; i < ActiveEffectsValue.Count; i++)
        {
            FactionPolicyEffect effect = ActiveEffectsValue[i];
            if (effect.EventType == FactionEventType.Schism
                && effect.Faction == faction
                && effect.IsActiveAt(CurrentSecond))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает секунду последнего срабатывания типа события или <see langword="null"/>.</summary>
    /// <param name="type">Тип события.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип события неизвестен.</exception>
    public long? GetLastTriggeredSecond(FactionEventType type)
    {
        if (!FactionCatalog.IsKnownEventType(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Неизвестный тип политического события.");
        }

        return LastTriggeredValue.TryGetValue(type, out long second) ? second : null;
    }

    /// <summary>Возвращает отсортированный список идентификаторов акторов (копия).</summary>
    public IReadOnlyList<string> GetActorIds()
    {
        var ids = new List<string>(ActorReputations.Keys);
        ids.Sort(StringComparer.Ordinal);
        return new ReadOnlyCollection<string>(ids);
    }

    /// <summary>Нормализует идентификатор актора: пустой/пробельный — игрок.</summary>
    /// <param name="actorId">Исходный идентификатор.</param>
    /// <exception cref="ArgumentException">Если идентификатор длиннее <see cref="MaxActorIdLength"/>.</exception>
    public static string NormalizeActorId(string? actorId)
    {
        if (string.IsNullOrWhiteSpace(actorId))
        {
            return PlayerActorId;
        }

        if (actorId.Length > MaxActorIdLength)
        {
            throw new ArgumentException($"Идентификатор актора длиннее {MaxActorIdLength} символов.", nameof(actorId));
        }

        return actorId;
    }

    /// <summary>Применяет к репутации дельту с клэмпом без создания актора (внутренний helper).</summary>
    internal int[] GetOrCreateActor(string actor)
    {
        if (ActorReputations.TryGetValue(actor, out int[]? existing))
        {
            return existing;
        }

        int[] created = new int[FactionCount];
        for (int i = 0; i < FactionCount; i++)
        {
            created[i] = FactionCatalog.GetById((FactionId)i).StartingReputation;
        }

        ActorReputations[actor] = created;
        return created;
    }

    internal static int ClampReputation(long value)
        => (int)Math.Clamp(value, MinReputation, MaxReputation);

    internal static int ClampRelation(long value)
        => (int)Math.Clamp(value, MinRelation, MaxRelation);

    internal static FactionState CreateInitial(ulong worldSeed, FactionConfig config, long startSecond)
    {
        ulong root = FactionSeeds.Root(worldSeed, config.ContentVersion, config.RulesetVersion);
        var state = new FactionState(worldSeed, config, root)
        {
            CurrentSecond = startSecond,
            WindowStartSecond = startSecond,
            EventsInWindow = 0,
            EventSequence = 0,
            NextCheckSecond = AddClamped(startSecond, config.EventCheckIntervalSeconds),
        };

        int[] baseline = FactionCatalog.GetRelationBaselineArray();
        Array.Copy(baseline, state.RelationMatrixValue, baseline.Length);

        int[] player = new int[FactionCount];
        for (int i = 0; i < FactionCount; i++)
        {
            FactionDefinition definition = FactionCatalog.GetById((FactionId)i);
            player[i] = definition.StartingReputation;
            int candidateCount = definition.LeaderCandidates.Count;
            int leaderIndex = FactionSeeds.Range(
                FactionSeeds.For(root, FactionSeedPurpose.LeaderInit, (ulong)i, 0, 0),
                0,
                candidateCount);
            state.Politics[i].LeaderIndex = leaderIndex;
            state.Politics[i].LeaderName = definition.LeaderCandidates[leaderIndex];
            state.Politics[i].LastLeaderChangeSecond = 0;
        }

        state.ActorReputations[PlayerActorId] = player;
        return state;
    }

    internal static long AddClamped(long value, long delta)
    {
        if (delta <= 0)
        {
            return value;
        }

        return value > long.MaxValue - delta ? long.MaxValue : value + delta;
    }
}
