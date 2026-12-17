using System;
using System.Collections.Generic;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Настройки планировщика разговоров NPC.</summary>
public sealed class ConversationSchedulerConfig
{
    /// <summary>Максимум разговоров за один тик.</summary>
    public int MaxPerTick { get; set; } = 4;

    /// <summary>Максимум разговоров в одном месте за тик.</summary>
    public int MaxPerPlace { get; set; } = 2;

    /// <summary>Кулдаун между разговорами одного NPC, секунд.</summary>
    public long CooldownSeconds { get; set; } = 240;

    /// <summary>Минимальная социальная потребность для разговора (0…1000).</summary>
    public int MinSocialDrive { get; set; } = 150;

    /// <summary>Максимальная задержка старта внутри тика, секунд.</summary>
    public int MaxStartDelaySeconds { get; set; } = 30;

    /// <summary>Требовать совпадения места.</summary>
    public bool RequireSamePlace { get; set; } = true;

    /// <summary>Создаёт настройки по умолчанию.</summary>
    public static ConversationSchedulerConfig Default => new();

    /// <summary>Приводит настройки в допустимые диапазоны.</summary>
    public void Normalize()
    {
        MaxPerTick = Math.Clamp(MaxPerTick, 0, 64);
        MaxPerPlace = Math.Clamp(MaxPerPlace, 0, MaxPerTick);
        CooldownSeconds = Math.Clamp(CooldownSeconds, 0L, 86400L);
        MinSocialDrive = Math.Clamp(MinSocialDrive, 0, 1000);
        MaxStartDelaySeconds = Math.Clamp(MaxStartDelaySeconds, 0, 600);
    }
}

/// <summary>Кандидат на разговор: кто, где и насколько готов говорить.</summary>
public sealed class ConversationCandidate
{
    /// <summary>Идентификатор NPC.</summary>
    public ulong NpcId { get; set; }

    /// <summary>Где находится NPC.</summary>
    public SpeechPlaceKind Place { get; set; }

    /// <summary>Социальная потребность 0…1000 (насколько хочет поговорить).</summary>
    public int SocialDrive { get; set; } = 500;

    /// <summary>Срочность 0…1000 (новость, конфликт, важная тема).</summary>
    public int Urgency { get; set; }

    /// <summary>Секунда последнего разговора (−1 — не говорил).</summary>
    public long LastTalkSecond { get; set; } = -1L;

    /// <summary>Доступен ли NPC для разговора (не занят, не в бою).</summary>
    public bool Available { get; set; } = true;

    /// <summary>Предпочитаемая тема; <see langword="null"/> — любая.</summary>
    public ConversationTopic? PreferredTopic { get; set; }

    /// <summary>Нормализует кандидата.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Place))
        {
            Place = SpeechPlaceKind.StationHub;
        }

        if (PreferredTopic.HasValue && !Enum.IsDefined(PreferredTopic.Value))
        {
            PreferredTopic = null;
        }

        SocialDrive = Math.Clamp(SocialDrive, 0, 1000);
        Urgency = Math.Clamp(Urgency, 0, 1000);
    }
}

/// <summary>Запланированный разговор: пара/группа, место, тема, время и приоритет.</summary>
public sealed class ScheduledConversation
{
    /// <summary>Сид будущего разговора.</summary>
    public ulong Seed { get; set; }

    /// <summary>Игровая секунда старта.</summary>
    public long StartSecond { get; set; }

    /// <summary>Место разговора.</summary>
    public SpeechPlaceKind Place { get; set; }

    /// <summary>Тема разговора.</summary>
    public ConversationTopic Topic { get; set; }

    /// <summary>Приоритет 0…1000 (для вытеснения при лимитах).</summary>
    public int Priority { get; set; }

    /// <summary>Ожидаемая длительность, секунд.</summary>
    public int DurationSeconds { get; set; }

    /// <summary>Идентификаторы участников (2+).</summary>
    public List<ulong> ParticipantIds { get; set; } = new();
}

/// <summary>Кулдаун разговора конкретного NPC.</summary>
public sealed class ConversationCooldown
{
    /// <summary>Идентификатор NPC.</summary>
    public ulong NpcId { get; set; }

    /// <summary>Секунда последнего завершённого разговора.</summary>
    public long LastTalkSecond { get; set; }

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        if (LastTalkSecond < 0L)
        {
            LastTalkSecond = 0L;
        }
    }
}

/// <summary>Состояние планировщика: кулдауны NPC и счётчики.</summary>
public sealed class ConversationSchedulerState
{
    /// <summary>Кулдауны NPC.</summary>
    public List<ConversationCooldown> Cooldowns { get; set; } = new();

    /// <summary>Секунда последнего планирования.</summary>
    public long LastPlanSecond { get; set; }

    /// <summary>Всего запланировано разговоров.</summary>
    public long TotalScheduled { get; set; }

    /// <summary>Возвращает секунду последнего разговора NPC (0 — не говорил).</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    public long LastTalkSecond(ulong npcId)
    {
        for (int i = 0; i < Cooldowns.Count; i++)
        {
            if (Cooldowns[i].NpcId == npcId)
            {
                return Cooldowns[i].LastTalkSecond;
            }
        }

        return 0L;
    }

    /// <summary>Записывает секунду последнего разговора NPC.</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    /// <param name="second">Игровая секунда.</param>
    public void SetLastTalk(ulong npcId, long second)
    {
        long safeSecond = Math.Max(0L, second);
        for (int i = 0; i < Cooldowns.Count; i++)
        {
            if (Cooldowns[i].NpcId == npcId)
            {
                Cooldowns[i].LastTalkSecond = Math.Max(Cooldowns[i].LastTalkSecond, safeSecond);
                return;
            }
        }

        Cooldowns.Add(new ConversationCooldown { NpcId = npcId, LastTalkSecond = safeSecond });
    }

    /// <summary>Нормализует состояние: дубликаты, отрицательные секунды, лимит записей.</summary>
    public void Normalize()
    {
        Cooldowns ??= new List<ConversationCooldown>();
        var accepted = new List<ConversationCooldown>(Cooldowns.Count);
        var seen = new HashSet<ulong>();
        for (int i = 0; i < Cooldowns.Count && accepted.Count < 4096; i++)
        {
            ConversationCooldown? cooldown = Cooldowns[i];
            if (cooldown is null || !seen.Add(cooldown.NpcId))
            {
                continue;
            }

            cooldown.Normalize();
            accepted.Add(cooldown);
        }

        Cooldowns = accepted;
        LastPlanSecond = Math.Max(0L, LastPlanSecond);
        TotalScheduled = Math.Max(0L, TotalScheduled);
    }

    /// <summary>Создаёт глубокую копию состояния.</summary>
    public ConversationSchedulerState Clone()
    {
        var copy = new ConversationSchedulerState
        {
            LastPlanSecond = LastPlanSecond,
            TotalScheduled = TotalScheduled,
        };
        for (int i = 0; i < Cooldowns.Count; i++)
        {
            copy.Cooldowns.Add(new ConversationCooldown
            {
                NpcId = Cooldowns[i].NpcId,
                LastTalkSecond = Cooldowns[i].LastTalkSecond,
            });
        }

        return copy;
    }
}

/// <summary>
/// Планировщик разговоров NPC: кто с кем, когда и где говорит, с лимитами и приоритетами.
/// </summary>
/// <remarks>
/// <para>
/// Планировщик не запускает разговоры и не меняет мир: он выдаёт список
/// <see cref="ScheduledConversation"/>. Пары подбираются в одном месте по социальной
/// потребности и срочности; сортировка детерминирована (очки, затем идентификаторы),
/// лимиты — на тик, на место и на участника.
/// </para>
/// <para>
/// Кулдауны хранятся в <see cref="ConversationSchedulerState"/> и обновляются
/// <see cref="RecordCompleted"/> после завершения разговора.
/// </para>
/// </remarks>
public sealed class ConversationScheduler
{
    private readonly ConversationSchedulerConfig _config;
    private readonly ConversationSchedulerState _state;

    /// <summary>Создаёт планировщик.</summary>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="state">Состояние; <see langword="null"/> — новое.</param>
    public ConversationScheduler(
        ConversationSchedulerConfig? config = null,
        ConversationSchedulerState? state = null)
    {
        _config = config ?? ConversationSchedulerConfig.Default;
        _config.Normalize();
        _state = state ?? new ConversationSchedulerState();
        _state.Normalize();
    }

    /// <summary>Настройки планировщика.</summary>
    public ConversationSchedulerConfig Config => _config;

    /// <summary>Состояние кулдаунов.</summary>
    public ConversationSchedulerState State => _state;

    /// <summary>
    /// Планирует разговоры на текущий тик.
    /// </summary>
    /// <param name="second">Текущая игровая секунда.</param>
    /// <param name="candidates">Кандидаты (NPC в местах).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="candidates"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<ScheduledConversation> Plan(long second, IReadOnlyList<ConversationCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var result = new List<ScheduledConversation>();
        if (_config.MaxPerTick <= 0)
        {
            return result;
        }

        long now = Math.Max(0L, second);
        var eligible = new List<ConversationCandidate>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            ConversationCandidate? candidate = candidates[i];
            if (candidate is null)
            {
                continue;
            }

            candidate.Normalize();
            if (!candidate.Available || candidate.SocialDrive < _config.MinSocialDrive)
            {
                continue;
            }

            long lastTalk = Math.Max(candidate.LastTalkSecond, _state.LastTalkSecond(candidate.NpcId));
            if (lastTalk > 0L && now < lastTalk + _config.CooldownSeconds)
            {
                continue;
            }

            eligible.Add(candidate);
        }

        var pairs = new List<PairCandidate>();
        for (int a = 0; a < eligible.Count; a++)
        {
            for (int b = a + 1; b < eligible.Count; b++)
            {
                ConversationCandidate first = eligible[a];
                ConversationCandidate secondCandidate = eligible[b];
                if (first.NpcId == secondCandidate.NpcId)
                {
                    continue;
                }

                if (_config.RequireSamePlace && first.Place != secondCandidate.Place)
                {
                    continue;
                }

                int score = first.SocialDrive + secondCandidate.SocialDrive + (first.Urgency + secondCandidate.Urgency);
                if (first.PreferredTopic.HasValue
                    && secondCandidate.PreferredTopic.HasValue
                    && first.PreferredTopic.Value == secondCandidate.PreferredTopic.Value)
                {
                    score += 150;
                }

                pairs.Add(new PairCandidate(first, secondCandidate, score));
            }
        }

        pairs.Sort(static (left, right) =>
        {
            int byScore = right.Score.CompareTo(left.Score);
            if (byScore != 0)
            {
                return byScore;
            }

            int byFirst = left.First.NpcId.CompareTo(right.First.NpcId);
            return byFirst != 0 ? byFirst : left.Second.NpcId.CompareTo(right.Second.NpcId);
        });

        var used = new HashSet<ulong>();
        var perPlace = new Dictionary<SpeechPlaceKind, int>();
        for (int i = 0; i < pairs.Count && result.Count < _config.MaxPerTick; i++)
        {
            PairCandidate pair = pairs[i];
            if (used.Contains(pair.First.NpcId) || used.Contains(pair.Second.NpcId))
            {
                continue;
            }

            perPlace.TryGetValue(pair.First.Place, out int placeCount);
            if (placeCount >= _config.MaxPerPlace)
            {
                continue;
            }

            ulong pairKey = MarkovSeeds.Pair(pair.First.NpcId, pair.Second.NpcId);
            ulong seed = MarkovSeeds.For(
                pairKey,
                MarkovSeedPurpose.Scheduler,
                (ulong)pair.First.Place,
                now,
                result.Count);
            int delay = _config.MaxStartDelaySeconds == 0
                ? 0
                : MarkovSeeds.Range(seed, 0, _config.MaxStartDelaySeconds + 1);
            ConversationTopic topic = ResolveTopic(pair.First, pair.Second);
            var scheduled = new ScheduledConversation
            {
                Seed = seed,
                StartSecond = now + delay,
                Place = pair.First.Place,
                Topic = topic,
                Priority = Math.Clamp(pair.Score / 6, 0, 1000),
                DurationSeconds = 10 + (int)(seed % 21UL),
            };
            scheduled.ParticipantIds.Add(pair.First.NpcId);
            scheduled.ParticipantIds.Add(pair.Second.NpcId);
            result.Add(scheduled);

            used.Add(pair.First.NpcId);
            used.Add(pair.Second.NpcId);
            perPlace[pair.First.Place] = placeCount + 1;
        }

        result.Sort(static (left, right) =>
        {
            int byTime = left.StartSecond.CompareTo(right.StartSecond);
            if (byTime != 0)
            {
                return byTime;
            }

            int byPriority = right.Priority.CompareTo(left.Priority);
            if (byPriority != 0)
            {
                return byPriority;
            }

            return left.Seed.CompareTo(right.Seed);
        });

        _state.LastPlanSecond = now;
        return result;
    }

    /// <summary>Записывает завершение разговора и ставит кулдаун его участникам.</summary>
    /// <param name="conversation">Завершённый разговор.</param>
    /// <param name="second">Игровая секунда завершения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="conversation"/> равен <see langword="null"/>.</exception>
    public void RecordCompleted(ScheduledConversation conversation, long second)
    {
        ArgumentNullException.ThrowIfNull(conversation);
        long finish = Math.Max(Math.Max(0L, second), conversation.StartSecond + conversation.DurationSeconds);
        for (int i = 0; i < conversation.ParticipantIds.Count; i++)
        {
            _state.SetLastTalk(conversation.ParticipantIds[i], finish);
        }

        _state.TotalScheduled++;
    }

    /// <summary>Проверяет, может ли NPC говорить сейчас (кулдаун истёк).</summary>
    /// <param name="npcId">Идентификатор NPC.</param>
    /// <param name="second">Текущая секунда.</param>
    public bool IsReady(ulong npcId, long second)
    {
        long lastTalk = _state.LastTalkSecond(npcId);
        return lastTalk <= 0L || Math.Max(0L, second) >= lastTalk + _config.CooldownSeconds;
    }

    private static ConversationTopic ResolveTopic(ConversationCandidate first, ConversationCandidate second)
    {
        if (first.PreferredTopic.HasValue)
        {
            return first.PreferredTopic.Value;
        }

        if (second.PreferredTopic.HasValue)
        {
            return second.PreferredTopic.Value;
        }

        return first.Place switch
        {
            SpeechPlaceKind.Bar => ConversationTopic.Gossip,
            SpeechPlaceKind.Market => ConversationTopic.Trade,
            SpeechPlaceKind.Temple => ConversationTopic.Faith,
            SpeechPlaceKind.Dock => ConversationTopic.Ship,
            SpeechPlaceKind.Street => ConversationTopic.Rumor,
            SpeechPlaceKind.ShipInterior => ConversationTopic.Work,
            SpeechPlaceKind.Surface => ConversationTopic.Weather,
            _ => ConversationTopic.SmallTalk,
        };
    }

    private readonly struct PairCandidate
    {
        public PairCandidate(ConversationCandidate first, ConversationCandidate second, int score)
        {
            First = first;
            Second = second;
            Score = score;
        }

        public ConversationCandidate First { get; }

        public ConversationCandidate Second { get; }

        public int Score { get; }
    }
}