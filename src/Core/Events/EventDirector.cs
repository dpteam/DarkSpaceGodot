using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Events;

/// <summary>
/// Детерминированный директор событий «Чернильница» (Phase 0).
/// </summary>
/// <remarks>
/// <para>
/// Автономный модуль без интеграции в <c>WorldSimulation</c>, снимок, сеть и UI: только данные
/// и чистые правила. Директор разыгрывает карты из каталога <see cref="EventCatalog"/> как колоду
/// с взвешенным перемешиванием, исчерпанием и детерминированным reshuffle, учитывает локацию/груз
/// из <see cref="EventContext"/>, кулдауны карт, тишину между событиями и лимит розыгрышей за смену.
/// </para>
/// <para>
/// Детерминизм обеспечивается сидами <see cref="EventSeeds"/> от <c>(worldSeed, runIndex, startTick)</c>,
/// версий контента/правил и номера перемешивания; время берётся из внутренних часов
/// (<see cref="AdvanceTo"/>/<see cref="AdvanceSeconds"/>) или из инъецированного <see cref="Func{TResult}"/>.
/// Никакие системные часы/генераторы случайности не используются.
/// </para>
/// </remarks>
public sealed class EventDirector
{
    private const int MaxHistory = 8;

    private readonly EventDirectorConfig _config;
    private readonly ulong _worldSeed;
    private readonly ulong _root;
    private readonly int _runIndex;
    private readonly long _startTick;
    private readonly Func<long>? _clock;
    private readonly List<string> _deck;
    private readonly List<EventInstance> _active;
    private readonly Dictionary<string, long> _lastPlayed;
    private readonly List<string> _playedOrder;
    private readonly List<EventOutcome> _history;

    private long _nowSeconds;
    private long _reshuffleCount;
    private int _drawCount;
    private long _outcomeCount;
    private string _lastDrawnCardId;
    private long _nextDrawAllowedSecond;

    private EventDirector(EventDirectorOptions options, EventDirectorSaveState? restored = null)
    {
        _config = (options.Config ?? new EventDirectorConfig()).Normalize();
        _worldSeed = options.WorldSeed;
        _runIndex = options.RunIndex < 0 ? 0 : options.RunIndex;
        _startTick = options.StartTickSeconds < 0 ? 0 : options.StartTickSeconds;
        _clock = options.Clock;
        _root = EventSeeds.Root(_worldSeed, _config.ContentVersion, _config.RulesetVersion);
        _deck = new List<string>();
        _active = new List<EventInstance>();
        _lastPlayed = new Dictionary<string, long>(StringComparer.Ordinal);
        _playedOrder = new List<string>();
        _history = new List<EventOutcome>();

        if (restored is null)
        {
            _nowSeconds = _startTick;
            _nextDrawAllowedSecond = 0;
            _lastDrawnCardId = string.Empty;
            _deck.AddRange(ShuffleDeck(shuffleNumber: 1));
            return;
        }

        _nowSeconds = restored.ClockSeconds;
        _reshuffleCount = restored.ReshuffleCount;
        _drawCount = restored.DrawCount;
        _outcomeCount = restored.OutcomeCount;
        _lastDrawnCardId = restored.LastDrawnCardId;
        _nextDrawAllowedSecond = restored.NextDrawAllowedSecond;
        _deck.AddRange(restored.Deck);
        _playedOrder.AddRange(restored.PlayedCardIds);

        for (int i = 0; i < restored.Cooldowns.Count; i++)
        {
            EventDirectorSaveState.CardCooldownData cooldown = restored.Cooldowns[i];
            _lastPlayed[cooldown.CardId] = cooldown.LastPlayedSecond;
        }

        for (int i = 0; i < restored.ActiveEvents.Count; i++)
        {
            EventDirectorSaveState.ActiveEventData data = restored.ActiveEvents[i];
            EventCardDef card = EventCatalog.GetById(data.CardId);
            _active.Add(CreateInstance(
                data.InstanceId,
                card,
                data.Location,
                data.DrawnAtSecond,
                data.ExpiresAtSecond));
        }
    }

    /// <summary>Нормализованные настройки директора.</summary>
    public EventDirectorConfig Config => _config;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Номер смены/забега.</summary>
    public int RunIndex => _runIndex;

    /// <summary>Старковый тик смены в секундах.</summary>
    public long StartTickSeconds => _startTick;

    /// <summary>Корневой сид событий (см. <see cref="EventSeeds.Root"/>).</summary>
    public ulong EventSeed => _root;

    /// <summary>Текущая игровая секунда (из инъецированных часов или внутренних часов).</summary>
    public long NowSeconds => ResolveNow();

    /// <summary>Число оставшихся в колоде карт.</summary>
    public int DeckRemaining => _deck.Count;

    /// <summary>Число розыгрышей за смену.</summary>
    public int DrawCount => _drawCount;

    /// <summary>Число разрешённых исходов за смену.</summary>
    public long OutcomeCount => _outcomeCount;

    /// <summary>Число перемешиваний колоды после первичного.</summary>
    public long ReshuffleCount => _reshuffleCount;

    /// <summary>Идентификатор последней разыгранной карты (пусто, если розыгрышей не было).</summary>
    public string LastDrawnCardId => _lastDrawnCardId;

    /// <summary>Секунда, с которой разрешён следующий розыгрыш.</summary>
    public long NextDrawAllowedSecond => _nextDrawAllowedSecond;

    /// <summary>Активные (неразрешённые) экземпляры событий в порядке розыгрыша.</summary>
    public IReadOnlyList<EventInstance> ActiveInstances
        => new ReadOnlyCollection<EventInstance>(new List<EventInstance>(_active));

    /// <summary>Остаток колоды в порядке очереди (копия).</summary>
    public IReadOnlyList<string> GetDeck()
        => new ReadOnlyCollection<string>(new List<string>(_deck));

    /// <summary>Разыгранные карты за смену в порядке розыгрыша (копия).</summary>
    public IReadOnlyList<string> GetPlayedCardIds()
        => new ReadOnlyCollection<string>(new List<string>(_playedOrder));

    /// <summary>Последние исходы (до 8) для диагностики/журнала; в сейв не входят.</summary>
    public IReadOnlyList<EventOutcome> GetHistory()
        => new ReadOnlyCollection<EventOutcome>(new List<EventOutcome>(_history));

    /// <summary>Создаёт директор событий с параметрами по умолчанию/заданной конфигурацией.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="runIndex">Номер смены/забега (отрицательные приводятся к 0).</param>
    /// <param name="startTickSeconds">Старковый тик в секундах (отрицательные приводятся к 0).</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние часы (текущая игровая секунда).</param>
    public static EventDirector Create(
        ulong worldSeed,
        int runIndex = 0,
        long startTickSeconds = 0,
        EventDirectorConfig? config = null,
        Func<long>? clock = null)
        => Configure(new EventDirectorOptions
        {
            WorldSeed = worldSeed,
            RunIndex = runIndex,
            StartTickSeconds = startTickSeconds,
            Config = config,
            Clock = clock,
        });

    /// <summary>Создаёт директор событий из набора параметров <see cref="EventDirectorOptions"/>.</summary>
    /// <param name="options">Параметры создания.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="options"/> равен <see langword="null"/>.</exception>
    public static EventDirector Configure(EventDirectorOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new EventDirector(options);
    }

    /// <summary>Продвигает внутренние часы директора вперёд до <paramref name="targetSecond"/>.</summary>
    /// <param name="targetSecond">Целевая игровая секунда; меньшие/отрицательные значения игнорируются.</param>
    /// <returns>Сколько секунд добавлено.</returns>
    public long AdvanceTo(long targetSecond)
    {
        if (targetSecond <= _nowSeconds)
        {
            return 0;
        }

        long delta = targetSecond - _nowSeconds;
        _nowSeconds = targetSecond;
        return delta;
    }

    /// <summary>Продвигает внутренние часы на целое число секунд из дробного значения.</summary>
    /// <param name="seconds">Секунды; NaN, бесконечность, отрицательные и &lt; 1 значения игнорируются.</param>
    /// <returns>Сколько целых секунд добавлено.</returns>
    public long AdvanceSeconds(double seconds)
    {
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0.0)
        {
            return 0;
        }

        double floored = Math.Floor(seconds + 1e-9);
        if (floored < 1.0)
        {
            return 0;
        }

        long whole = floored >= long.MaxValue ? long.MaxValue : (long)floored;
        if (_nowSeconds > long.MaxValue - whole)
        {
            long delta = long.MaxValue - _nowSeconds;
            _nowSeconds = long.MaxValue;
            return delta;
        }

        _nowSeconds += whole;
        return whole;
    }

    /// <summary>
    /// Пытается разыграть следующую карту события в заданном внешнем контексте.
    /// </summary>
    /// <param name="context">Локация и наличие груза; отрицательные значения нормализуются.</param>
    /// <param name="instance">Разыгранный экземпляр или <see langword="null"/>, если события сейчас нет.</param>
    /// <returns><see langword="true"/>, если карта разыграна.</returns>
    /// <remarks>
    /// Детерминировано: при одинаковых сиде, времени, конфиге и последовательности вызовов
    /// результат совпадает. Возвращает <see langword="false"/> при активном лимите, тишине,
    /// исчерпанном лимите смены или отсутствии подходящей карты в колоде/каталоге.
    /// </remarks>
    public bool TryDrawNext(EventContext context, out EventInstance? instance)
    {
        instance = null;
        long now = ResolveNow();
        if (_active.Count >= _config.MaxActiveEvents)
        {
            return false;
        }

        if (_drawCount >= _config.MaxEventsPerShift)
        {
            return false;
        }

        if (now < _nextDrawAllowedSecond)
        {
            return false;
        }

        context = context.Normalize();
        EventLocationMask locationMask = context.LocationMask;
        if (locationMask == EventLocationMask.None)
        {
            return false;
        }

        bool heavyActive = HasHeavyActive();
        int chosenIndex = FindEligibleDeckIndex(context, now, heavyActive);
        if (chosenIndex < 0)
        {
            if (!AnyCatalogCardEligible(context, now, heavyActive))
            {
                return false;
            }

            ReshuffleDeck();
            chosenIndex = FindEligibleDeckIndex(context, now, heavyActive);
            if (chosenIndex < 0)
            {
                return false;
            }
        }

        // Защита от повтора подряд: если первая подходящая карта совпала с предыдущей,
        // берём следующую подходящую из колоды (если она есть).
        if (string.Equals(_deck[chosenIndex], _lastDrawnCardId, StringComparison.Ordinal))
        {
            int alternativeIndex = FindEligibleDeckIndex(context, now, heavyActive, skipIndex: chosenIndex);
            if (alternativeIndex >= 0)
            {
                chosenIndex = alternativeIndex;
            }
        }

        EventCardDef? chosenCard = EventCatalog.FindById(_deck[chosenIndex]);
        if (chosenCard is null)
        {
            return false;
        }

        _deck.RemoveAt(chosenIndex);
        _drawCount++;
        _lastDrawnCardId = chosenCard.Id;
        _lastPlayed[chosenCard.Id] = now;
        _playedOrder.Add(chosenCard.Id);

        long silence = chosenCard.Severity == EventSeverity.Heavy ? _config.HeavySilenceSeconds : 0;
        if (silence < _config.MinGapSeconds)
        {
            silence = _config.MinGapSeconds;
        }

        _nextDrawAllowedSecond = AddClamped(now, silence);
        long expires = AddClamped(now, chosenCard.DurationSeconds);
        instance = CreateInstance(_drawCount, chosenCard, context.Location, now, expires);
        _active.Add(instance);
        return true;
    }

    /// <summary>
    /// Разрешает активное событие выбранным вариантом и возвращает безопасные последствия-данные.
    /// </summary>
    /// <param name="instance">Экземпляр, выданный <see cref="TryDrawNext"/>.</param>
    /// <param name="choiceIndex">Индекс варианта выбора (0..2).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс выбора вне диапазона.</exception>
    /// <exception cref="InvalidOperationException">
    /// Если событие не активно, уже разрешено или окно выбора истекло.
    /// </exception>
    public EventOutcome ResolveChoice(EventInstance instance, int choiceIndex)
    {
        ArgumentNullException.ThrowIfNull(instance);
        int activeIndex = FindActiveIndex(instance);
        if (activeIndex < 0)
        {
            throw new InvalidOperationException("Событие не активно или уже разрешено.");
        }

        EventInstance active = _active[activeIndex];
        if (choiceIndex < 0 || choiceIndex >= active.Choices.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(choiceIndex),
                choiceIndex,
                "Недопустимый индекс варианта выбора.");
        }

        long now = ResolveNow();
        if (now > active.ExpiresAtSecond)
        {
            throw new InvalidOperationException("Окно выбора истекло; используйте ResolveTimeout.");
        }

        EventCardDef card = EventCatalog.GetById(active.CardId);
        return Complete(activeIndex, active, card, choiceIndex, timedOut: false, now);
    }

    /// <summary>
    /// Разрешает истёкшее событие пассивным вариантом (таймаут, fail-forward).
    /// </summary>
    /// <param name="instance">Экземпляр, выданный <see cref="TryDrawNext"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">
    /// Если событие не активно, уже разрешено или окно выбора ещё не истекло.
    /// </exception>
    public EventOutcome ResolveTimeout(EventInstance instance)
    {
        ArgumentNullException.ThrowIfNull(instance);
        int activeIndex = FindActiveIndex(instance);
        if (activeIndex < 0)
        {
            throw new InvalidOperationException("Событие не активно или уже разрешено.");
        }

        EventInstance active = _active[activeIndex];
        long now = ResolveNow();
        if (now <= active.ExpiresAtSecond)
        {
            throw new InvalidOperationException("Окно выбора ещё не истекло.");
        }

        EventCardDef card = EventCatalog.GetById(active.CardId);
        return Complete(activeIndex, active, card, card.TimeoutChoiceIndex, timedOut: true, now);
    }

    /// <summary>Снимает data-only снимок состояния директора для сохранения/round-trip.</summary>
    public EventDirectorSaveState CaptureSave()
    {
        var cooldowns = new List<EventDirectorSaveState.CardCooldownData>();
        for (int i = 0; i < EventCatalog.All.Count; i++)
        {
            string cardId = EventCatalog.All[i].Id;
            if (_lastPlayed.TryGetValue(cardId, out long lastPlayed))
            {
                cooldowns.Add(new EventDirectorSaveState.CardCooldownData
                {
                    CardId = cardId,
                    LastPlayedSecond = lastPlayed,
                });
            }
        }

        var active = new List<EventDirectorSaveState.ActiveEventData>(_active.Count);
        for (int i = 0; i < _active.Count; i++)
        {
            EventInstance item = _active[i];
            active.Add(new EventDirectorSaveState.ActiveEventData
            {
                InstanceId = item.InstanceId,
                CardId = item.CardId,
                Location = item.Location,
                DrawnAtSecond = item.DrawnAtSecond,
                ExpiresAtSecond = item.ExpiresAtSecond,
            });
        }

        return new EventDirectorSaveState
        {
            SchemaVersion = EventDirectorSaveState.CurrentSchemaVersion,
            ContentVersion = _config.ContentVersion,
            RulesetVersion = _config.RulesetVersion,
            WorldSeed = _worldSeed,
            RunIndex = _runIndex,
            StartTickSeconds = _startTick,
            ClockSeconds = ResolveNow(),
            ReshuffleCount = _reshuffleCount,
            DrawCount = _drawCount,
            OutcomeCount = _outcomeCount,
            LastDrawnCardId = _lastDrawnCardId,
            NextDrawAllowedSecond = _nextDrawAllowedSecond,
            Deck = new List<string>(_deck),
            PlayedCardIds = new List<string>(_playedOrder),
            Cooldowns = cooldowns,
            ActiveEvents = active,
        };
    }

    /// <summary>Сериализует состояние директора в детерминированную JSON-строку.</summary>
    public string WriteState() => EventDirectorSaveState.ToJson(CaptureSave());

    /// <summary>Восстанавливает директор из JSON-строки (round-trip для будущего сейва v2).</summary>
    /// <param name="json">JSON, полученный из <see cref="WriteState"/>.</param>
    /// <param name="config">Ожидаемые настройки (версии должны совпасть); <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние часы для продолжения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или несовместим.</exception>
    public static EventDirector ReadState(
        string json,
        EventDirectorConfig? config = null,
        Func<long>? clock = null)
        => Restore(EventDirectorSaveState.FromJson(json), config, clock);

    /// <summary>Восстанавливает директор из DTO состояния с полной валидацией.</summary>
    /// <param name="state">Сохранённое состояние.</param>
    /// <param name="config">Ожидаемые настройки (версии должны совпасть); <see langword="null"/> — по умолчанию.</param>
    /// <param name="clock">Необязательные внешние часы для продолжения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние повреждено или несовместимо.</exception>
    public static EventDirector Restore(
        EventDirectorSaveState state,
        EventDirectorConfig? config = null,
        Func<long>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        EventDirectorConfig effective = (config ?? new EventDirectorConfig()).Normalize();
        ValidateState(state, effective);
        return new EventDirector(
            new EventDirectorOptions
            {
                WorldSeed = state.WorldSeed,
                RunIndex = state.RunIndex,
                StartTickSeconds = state.StartTickSeconds,
                Config = effective,
                Clock = clock,
            },
            state);
    }

    private static EventInstance CreateInstance(
        long instanceId,
        EventCardDef card,
        EventLocation location,
        long drawnAtSecond,
        long expiresAtSecond)
        => new(
            instanceId,
            card.Id,
            card.Title,
            card.Category,
            card.Rarity,
            card.Severity,
            location,
            drawnAtSecond,
            expiresAtSecond,
            card.TelegraphText,
            card.Choices);

    private static long AddClamped(long value, long delta)
    {
        if (delta <= 0)
        {
            return value;
        }

        return value > long.MaxValue - delta ? long.MaxValue : value + delta;
    }

    private long ResolveNow()
    {
        if (_clock is null)
        {
            return _nowSeconds;
        }

        long raw = _clock();
        return raw < 0 ? 0 : raw;
    }

    private long EffectiveWeight(EventCardDef card)
        => (long)card.Weight * _config.GetRarityWeight(card.Rarity);

    private List<string> ShuffleDeck(long shuffleNumber)
    {
        var remaining = new List<EventCardDef>(EventCatalog.All);
        var random = new DeterministicRandom(
            EventSeeds.DeckShuffle(_root, _runIndex, _startTick, shuffleNumber));
        var deck = new List<string>(remaining.Count);

        while (remaining.Count > 0)
        {
            long totalWeight = 0;
            for (int i = 0; i < remaining.Count; i++)
            {
                totalWeight += EffectiveWeight(remaining[i]);
            }

            ulong roll = random.NextUInt64() % (ulong)totalWeight;
            int selectedIndex = 0;
            for (int i = 0; i < remaining.Count; i++)
            {
                ulong weight = (ulong)EffectiveWeight(remaining[i]);
                if (roll < weight)
                {
                    selectedIndex = i;
                    break;
                }

                roll -= weight;
            }

            deck.Add(remaining[selectedIndex].Id);
            remaining.RemoveAt(selectedIndex);
        }

        return deck;
    }

    private void ReshuffleDeck()
    {
        _reshuffleCount++;
        List<string> shuffled = ShuffleDeck(_reshuffleCount + 1);
        _deck.Clear();
        _deck.AddRange(shuffled);
    }

    private int FindEligibleDeckIndex(EventContext context, long now, bool heavyActive, int skipIndex = -1)
    {
        for (int i = 0; i < _deck.Count; i++)
        {
            if (i == skipIndex)
            {
                continue;
            }

            EventCardDef? card = EventCatalog.FindById(_deck[i]);
            if (card is not null && IsCardEligible(card, context, now, heavyActive))
            {
                return i;
            }
        }

        return -1;
    }

    private bool HasHeavyActive()
    {
        for (int i = 0; i < _active.Count; i++)
        {
            if (_active[i].Severity == EventSeverity.Heavy)
            {
                return true;
            }
        }

        return false;
    }

    private bool AnyCatalogCardEligible(EventContext context, long now, bool heavyActive)
    {
        for (int i = 0; i < EventCatalog.All.Count; i++)
        {
            if (IsCardEligible(EventCatalog.All[i], context, now, heavyActive))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsCardEligible(EventCardDef card, EventContext context, long now, bool heavyActive)
    {
        if ((card.Locations & context.LocationMask) == 0)
        {
            return false;
        }

        if (card.RequiresCargo && !context.HasCargo)
        {
            return false;
        }

        if (card.Severity == EventSeverity.Heavy && heavyActive)
        {
            return false;
        }

        if (_lastPlayed.TryGetValue(card.Id, out long lastPlayed))
        {
            long cooldownUntil = AddClamped(lastPlayed, card.CooldownSeconds);
            if (now < cooldownUntil)
            {
                return false;
            }
        }

        return true;
    }

    private int FindActiveIndex(EventInstance instance)
    {
        for (int i = 0; i < _active.Count; i++)
        {
            EventInstance active = _active[i];
            if (active.InstanceId == instance.InstanceId && string.Equals(active.CardId, instance.CardId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private EventOutcome Complete(
        int activeIndex,
        EventInstance active,
        EventCardDef card,
        int choiceIndex,
        bool timedOut,
        long now)
    {
        EventChoiceDef choice = card.Choices[choiceIndex];
        _active.RemoveAt(activeIndex);
        _outcomeCount++;
        string code = string.Concat(card.Id, ".", choice.Id);
        var outcome = new EventOutcome(
            active.InstanceId,
            card.Id,
            choiceIndex,
            choice.Id,
            choice.Text,
            timedOut,
            active.DrawnAtSecond,
            now,
            choice.Effects,
            choice.SummaryText,
            code);
        _history.Add(outcome);
        if (_history.Count > MaxHistory)
        {
            _history.RemoveAt(0);
        }

        return outcome;
    }

    private static void ValidateState(EventDirectorSaveState state, EventDirectorConfig config)
    {
        if (state.SchemaVersion != EventDirectorSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы сохранения событий: {state.SchemaVersion}.");
        }

        if (state.ContentVersion != config.ContentVersion || state.RulesetVersion != config.RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил сохранения событий не совпадают с конфигурацией.");
        }

        if (state.RunIndex < 0 || state.StartTickSeconds < 0 || state.ClockSeconds < 0
            || state.NextDrawAllowedSecond < 0 || state.ReshuffleCount < 0 || state.OutcomeCount < 0
            || state.DrawCount < 0)
        {
            throw new InvalidDataException("Сохранение событий содержит отрицательные счётчики или время.");
        }

        if (state.DrawCount > config.MaxEventsPerShift)
        {
            throw new InvalidDataException("Число розыгрышей превышает лимит смены в конфигурации.");
        }

        List<string>? deck = state.Deck;
        List<string>? played = state.PlayedCardIds;
        List<EventDirectorSaveState.CardCooldownData>? cooldowns = state.Cooldowns;
        List<EventDirectorSaveState.ActiveEventData>? activeEvents = state.ActiveEvents;
        if (deck is null || played is null || cooldowns is null || activeEvents is null)
        {
            throw new InvalidDataException("Сохранение событий не содержит обязательных списков.");
        }

        if (state.LastDrawnCardId is null)
        {
            throw new InvalidDataException("Сохранение событий не содержит идентификатора последней карты.");
        }

        if (played.Count != state.DrawCount)
        {
            throw new InvalidDataException("Список разыгранных карт не соответствует числу розыгрышей.");
        }

        var cooldownByCard = new Dictionary<string, long>(StringComparer.Ordinal);
        for (int i = 0; i < cooldowns.Count; i++)
        {
            EventDirectorSaveState.CardCooldownData? cooldown = cooldowns[i];
            if (cooldown is null || EventCatalog.FindById(cooldown.CardId) is null)
            {
                throw new InvalidDataException("Кулдаун ссылается на неизвестную карту.");
            }

            if (cooldown.LastPlayedSecond < 0)
            {
                throw new InvalidDataException("Кулдаун содержит отрицательное время.");
            }

            if (!cooldownByCard.TryAdd(cooldown.CardId, cooldown.LastPlayedSecond))
            {
                throw new InvalidDataException("Повторяющийся кулдаун карты.");
            }
        }

        for (int i = 0; i < played.Count; i++)
        {
            string cardId = played[i];
            if (EventCatalog.FindById(cardId) is null)
            {
                throw new InvalidDataException("Список разыгранных карт содержит неизвестную карту.");
            }

            if (!cooldownByCard.ContainsKey(cardId))
            {
                throw new InvalidDataException("Разыгранная карта не имеет записи кулдауна.");
            }
        }

        if (state.DrawCount == 0)
        {
            if (state.LastDrawnCardId.Length != 0)
            {
                throw new InvalidDataException("При нуле розыгрышей идентификатор последней карты должен быть пуст.");
            }

            if (state.ReshuffleCount != 0)
            {
                throw new InvalidDataException("При нуле розыгрышей перемешиваний колоды быть не должно.");
            }
        }
        else
        {
            if (EventCatalog.FindById(state.LastDrawnCardId) is null
                || !string.Equals(played[played.Count - 1], state.LastDrawnCardId, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Идентификатор последней карты не совпадает с журналом розыгрышей.");
            }
        }

        var deckSeen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < deck.Count; i++)
        {
            string cardId = deck[i];
            if (EventCatalog.FindById(cardId) is null)
            {
                throw new InvalidDataException("Колода содержит неизвестную карту.");
            }

            if (!deckSeen.Add(cardId))
            {
                throw new InvalidDataException("Колода содержит повторяющуюся карту.");
            }
        }

        if (state.DrawCount == 0 && state.ReshuffleCount == 0
            && (deck.Count != EventCatalog.Count || deckSeen.Count != EventCatalog.Count))
        {
            throw new InvalidDataException("Нетронутая колода должна содержать все карты каталога.");
        }

        if (activeEvents.Count > config.MaxActiveEvents || activeEvents.Count > state.DrawCount)
        {
            throw new InvalidDataException("Число активных событий превышает допустимый лимит.");
        }

        var activeIds = new HashSet<long>();
        var activeCards = new HashSet<string>(StringComparer.Ordinal);
        int heavyActive = 0;
        for (int i = 0; i < activeEvents.Count; i++)
        {
            EventDirectorSaveState.ActiveEventData? data = activeEvents[i];
            if (data is null)
            {
                throw new InvalidDataException("Активное событие не может быть null.");
            }

            EventCardDef? card = EventCatalog.FindById(data.CardId);
            if (card is null)
            {
                throw new InvalidDataException("Активное событие ссылается на неизвестную карту.");
            }

            if (data.InstanceId <= 0 || data.InstanceId > state.DrawCount)
            {
                throw new InvalidDataException("Идентификатор активного события вне диапазона розыгрышей.");
            }

            if (!activeIds.Add(data.InstanceId))
            {
                throw new InvalidDataException("Повторяющийся идентификатор активного события.");
            }

            if (!activeCards.Add(data.CardId))
            {
                throw new InvalidDataException("Одна карта не может быть активна дважды.");
            }

            EventLocationMask mask = EventCatalog.ToMask(data.Location);
            if (mask == EventLocationMask.None || (card.Locations & mask) == 0)
            {
                throw new InvalidDataException("Локация активного события недопустима для карты.");
            }

            if (data.DrawnAtSecond < 0 || data.ExpiresAtSecond != AddClamped(data.DrawnAtSecond, card.DurationSeconds))
            {
                throw new InvalidDataException("Некорректные временные границы активного события.");
            }

            if (!cooldownByCard.TryGetValue(card.Id, out long lastPlayed) || lastPlayed != data.DrawnAtSecond)
            {
                throw new InvalidDataException("Кулдаун активного события не совпадает со временем розыгрыша.");
            }

            if (card.Severity == EventSeverity.Heavy)
            {
                heavyActive++;
                if (heavyActive > 1)
                {
                    throw new InvalidDataException("Одновременно допускается не более одного тяжёлого события.");
                }
            }
        }
    }
}
