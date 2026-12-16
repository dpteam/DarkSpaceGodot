using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.Factions;

/// <summary>
/// Детерминированная система фракций и политики Phase 0: репутация, отношения, товарные ниши,
/// политические события (забастовки, выборы, схизма, пиратские налёты, блокады, пошлины,
/// золотая лихорадка), исходы и JSON-сохранение.
/// </summary>
/// <remarks>
/// <para>
/// Автономный модуль без интеграции в <c>WorldSimulation</c>, <c>SimulationSnapshot</c>,
/// golden, рынок, контракты, сеть и UI: все эффекты выдаются как данные-модификаторы
/// (<see cref="FactionTradeModifiers"/>, <see cref="FactionEventOutcome"/>,
/// <see cref="FactionSystemSnapshot"/>). Реальные цены ядра не изменяются.
/// </para>
/// <para>
/// Детерминизм: все решения — stateless-хеши <see cref="FactionSeeds"/> от мирового сида,
/// версий контента/правил, упакованного ключа системы, секунды и счётчика событий. Внутренних
/// системных часов, глобального ГПСЧ и строковых хешей платформы нет; время передаётся
/// через <see cref="AdvanceTo"/>/<see cref="Advance"/>/<see cref="Tick"/>.
/// </para>
/// </remarks>
public sealed class FactionSystem
{
    // Верхние границы защищают от повреждённых или чрезмерно больших сохранений.
    private const int MaxSavedActors = 128;
    private const int MaxSavedEffects = 256;
    private const int MaxSavedEffectsLabelLength = 256;
    private const int MaxPermillePriceBias = 2000;

    private readonly FactionState _state;
    private readonly FactionConfig _config;
    private readonly ulong _root;

    private FactionSystem(FactionState state)
    {
        _state = state;
        _config = state.Config;
        _root = state.Root;
    }

    /// <summary>Создаёт систему с заданным мировым сидом.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если стартовая секунда отрицательна.</exception>
    public FactionSystem(ulong worldSeed, FactionConfig? config = null, long startSecond = 0)
        : this(CreateState(worldSeed, config, startSecond))
    {
    }

    /// <summary>Создаёт систему с заданным мировым сидом (фабричный алиас конструктора).</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если стартовая секунда отрицательна.</exception>
    public static FactionSystem Create(ulong worldSeed, FactionConfig? config = null, long startSecond = 0)
        => new(worldSeed, config, startSecond);

    /// <summary>Создаёт начальное состояние фракций и политики без экземпляра системы.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если стартовая секунда отрицательна.</exception>
    public static FactionState CreateState(ulong worldSeed, FactionConfig? config = null, long startSecond = 0)
    {
        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Стартовая секунда не может быть отрицательной.");
        }

        FactionConfig effective = (config ?? new FactionConfig()).Normalize();
        return FactionState.CreateInitial(worldSeed, effective, startSecond);
    }

    /// <summary>Оборачивает существующее состояние модуля в систему для вызовов API.</summary>
    /// <param name="state">Состояние, полученное через <see cref="CreateState"/> или <see cref="Restore"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static FactionSystem FromState(FactionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new FactionSystem(state);
    }

    /// <summary>Состояние модуля (только через API системы; публичные снимки возвращают копии).</summary>
    public FactionState State => _state;

    /// <summary>Нормализованная конфигурация модуля.</summary>
    public FactionConfig Config => _config;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed => _state.WorldSeed;

    /// <summary>Корневой сид политики.</summary>
    public ulong EventSeedRoot => _root;

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond => _state.CurrentSecond;

    /// <summary>Секунда следующей плановой проверки событий.</summary>
    public long NextCheckSecond => _state.NextCheckSecond;

    /// <summary>Счётчик сгенерированных событий.</summary>
    public int EventSequence => _state.EventSequence;

    /// <summary>Число событий в текущем бюджетном окне.</summary>
    public int EventsInWindow => _state.EventsInWindow;

    /// <summary>Возвращает репутацию актора у фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    public int GetReputation(FactionId faction, string? actorId = null)
        => _state.GetReputation(faction, actorId);

    /// <summary>Возвращает отношение между двумя фракциями.</summary>
    /// <param name="first">Первая фракция.</param>
    /// <param name="second">Вторая фракция.</param>
    public int GetRelation(FactionId first, FactionId second) => _state.GetRelation(first, second);

    /// <summary>Возвращает политическую стойку отношения двух фракций.</summary>
    /// <param name="first">Первая фракция.</param>
    /// <param name="second">Вторая фракция.</param>
    public FactionRelationStance GetRelationStance(FactionId first, FactionId second)
        => FactionCatalog.GetStance(_state.GetRelation(first, second));

    /// <summary>Возвращает имя текущего лидера фракции.</summary>
    /// <param name="faction">Фракция.</param>
    public string GetLeaderName(FactionId faction) => _state.GetLeaderName(faction);

    /// <summary>Возвращает индекс текущего лидера фракции в списке кандидатов.</summary>
    /// <param name="faction">Фракция.</param>
    public int GetLeaderIndex(FactionId faction) => _state.GetLeaderIndex(faction);

    /// <summary>Проверяет, активна ли схизма у фракции на текущую секунду.</summary>
    /// <param name="faction">Фракция.</param>
    public bool IsSchismActive(FactionId faction) => _state.HasActiveSchism(faction);

    /// <summary>Применяет дельту репутации к актору у фракции с клэмпом диапазона.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="delta">Дельта репутации (может быть отрицательной или очень большой).</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    /// <returns>Новое значение репутации после клэмпа.</returns>
    /// <remarks>Детерминировано; неизвестный актор создаётся со стартовыми репутациями каталога.</remarks>
    public int ApplyReputation(FactionId faction, int delta, string? actorId = null)
    {
        int factionIndex = FactionCatalog.Index(faction);
        string actor = FactionState.NormalizeActorId(actorId);
        int[] reputations = _state.GetOrCreateActor(actor);
        int next = FactionState.ClampReputation((long)reputations[factionIndex] + delta);
        reputations[factionIndex] = next;
        return next;
    }

    /// <summary>Возвращает ранг и титул актора у фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    public FactionRankInfo GetRank(FactionId faction, string? actorId = null)
        => FactionCatalog.GetRank(faction, _state.GetReputation(faction, actorId));

    /// <summary>Возвращает ранг и титул фракции для явно заданного значения репутации.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="reputation">Репутация (клампится в −1000…+1000).</param>
    public FactionRankInfo GetRank(FactionId faction, int reputation)
        => FactionCatalog.GetRank(faction, reputation);

    /// <summary>Изменяет симметричное отношение двух разных фракций с клэмпом.</summary>
    /// <param name="first">Первая фракция.</param>
    /// <param name="second">Вторая фракция (должна отличаться от первой).</param>
    /// <param name="delta">Дельта отношения.</param>
    /// <returns>Новое симметричное значение отношения.</returns>
    /// <exception cref="ArgumentException">Если фракции совпадают.</exception>
    public int ApplyRelationChange(FactionId first, FactionId second, int delta)
    {
        int a = FactionCatalog.Index(first);
        int b = FactionCatalog.Index(second);
        if (a == b)
        {
            throw new ArgumentException("Нельзя изменить отношение фракции к самой себе.", nameof(second));
        }

        int index = (a * FactionState.FactionCount) + b;
        int reverse = (b * FactionState.FactionCount) + a;
        int next = FactionState.ClampRelation((long)_state.RelationMatrixValue[index] + delta);
        _state.RelationMatrixValue[index] = next;
        _state.RelationMatrixValue[reverse] = next;
        return next;
    }

    /// <summary>
    /// Возвращает базовый множитель цены покупки по репутации актора (без учёта товарной ниши и событий).
    /// </summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    /// <returns>Permille в диапазоне 800…1200 (1000 — нейтрально).</returns>
    public int GetPriceModifier(FactionId faction, string? actorId = null)
    {
        FactionCatalog.GetById(faction);
        int reputation = _state.GetReputation(faction, actorId);
        return 1000 - ((reputation * 200) / 1000);
    }

    /// <summary>
    /// Возвращает множитель цены покупки товара для фракции с учётом репутации, ниши
    /// и активных политических эффектов в указанной системе.
    /// </summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    /// <param name="system">Необязательная система; без неё учитываются только репутация и ниша.</param>
    /// <returns>Множитель цены покупки в permille.</returns>
    public int GetPriceModifier(
        FactionId faction,
        int commodityId,
        string? actorId = null,
        FactionSystemKey? system = null)
        => GetTradeModifiers(faction, commodityId, actorId, system).BuyPricePermille;

    /// <summary>Возвращает множитель цены продажи товара для фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    /// <param name="system">Необязательная система для учёта активных эффектов.</param>
    public int GetSellPriceModifier(
        FactionId faction,
        int commodityId,
        string? actorId = null,
        FactionSystemKey? system = null)
        => GetTradeModifiers(faction, commodityId, actorId, system).SellPricePermille;

    /// <summary>Возвращает множитель награды за миссии фракции.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="commodityId">Товар контекста миссии (влияет на эффекты конкретного товара).</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    /// <param name="system">Необязательная система для учёта активных эффектов.</param>
    public int GetMissionRewardModifier(
        FactionId faction,
        int commodityId,
        string? actorId = null,
        FactionSystemKey? system = null)
        => GetTradeModifiers(faction, commodityId, actorId, system).MissionRewardPermille;

    /// <summary>
    /// Возвращает полные данные-модификаторы торговли и миссий для товара у фракции.
    /// </summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    /// <param name="actorId">Актор; <see langword="null"/> или пусто — игрок.</param>
    /// <param name="system">Необязательная система; при задании учитываются активные политические эффекты этой системы.</param>
    /// <remarks>
    /// Формулы в permille: покупка <c>1000 − rep·200/1000</c>, продажа <c>1000 + rep·200/1000</c>,
    /// миссии <c>1000 + rep·100/1000</c>. Любимый товар: покупка −60, продажа +40, миссии +100.
    /// Запретный товар недоступен, пока его не откроет эффект (например, схизма).
    /// Активные эффекты складываются в надбавки и не меняют цены ядра.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция, товар или индексы системы недопустимы.</exception>
    public FactionTradeModifiers GetTradeModifiers(
        FactionId faction,
        int commodityId,
        string? actorId = null,
        FactionSystemKey? system = null)
    {
        FactionDefinition definition = FactionCatalog.GetById(faction);
        Commodity commodity = CommodityCatalog.GetById(commodityId);
        if (system.HasValue)
        {
            ValidateSystemKey(system.Value);
        }

        string actor = FactionState.NormalizeActorId(actorId);
        int reputation = _state.GetReputation(faction, actor);
        FactionRankInfo rank = FactionCatalog.GetRank(faction, reputation);
        bool isFavorite = definition.IsFavorite(commodityId);
        bool isForbidden = definition.IsForbidden(commodityId);

        int buy = 1000 - ((reputation * 200) / 1000);
        int sell = 1000 + ((reputation * 200) / 1000);
        int mission = 1000 + ((reputation * 100) / 1000);
        if (isFavorite)
        {
            buy -= 60;
            sell += 40;
            mission += 100;
        }

        int tariff = definition.BaseTariffPermille;
        int priceBias = 0;
        int missionBias = 0;
        bool blocked = false;
        bool unlockedForbidden = false;
        if (system.HasValue)
        {
            FactionSystemKey targetSystem = system.Value;
            long now = _state.CurrentSecond;
            for (int i = 0; i < _state.ActiveEffectsValue.Count; i++)
            {
                FactionPolicyEffect effect = _state.ActiveEffectsValue[i];
                if (effect.Faction != faction || effect.System != targetSystem || !effect.IsActiveAt(now))
                {
                    continue;
                }

                if (effect.CommodityId != -1 && effect.CommodityId != commodityId)
                {
                    continue;
                }

                priceBias += effect.PriceBiasPermille;
                tariff += effect.TariffPermille;
                missionBias += effect.MissionRewardBiasPermille;
                blocked |= effect.BlocksTrade;
                unlockedForbidden |= effect.UnlocksForbidden;
            }
        }

        buy += priceBias;
        sell += priceBias;
        mission += missionBias;
        bool available = !blocked && (!isForbidden || unlockedForbidden);
        bool forbiddenUnlocked = isForbidden && unlockedForbidden;
        return new FactionTradeModifiers(
            faction,
            commodityId,
            commodity.Name,
            available,
            isFavorite,
            isForbidden,
            forbiddenUnlocked,
            Math.Clamp(buy, 100, 3000),
            Math.Clamp(sell, 100, 3000),
            Math.Clamp(tariff, 0, 1000),
            Math.Clamp(mission, 100, 3000),
            priceBias,
            missionBias,
            reputation,
            rank.Tier,
            rank.Title);
    }

    /// <summary>
    /// Пытается детерминированно сгенерировать одно политическое событие в системе на указанной секунде.
    /// </summary>
    /// <param name="second">Игровая секунда; меньше текущей трактуется как текущая.</param>
    /// <param name="system">Система-цель события (неотрицательные индексы).</param>
    /// <param name="instance">Созданный экземпляр или <see langword="null"/>, если событие не появилось.</param>
    /// <returns><see langword="true"/>, если событие создано и добавлено в активные.</returns>
    /// <remarks>
    /// Учитывает шанс <see cref="FactionConfig.EventChancePermille"/>, кулдауны типов из каталога,
    /// лимит активных событий, бюджет событий на окно и совместимость фракций (схизма — только для
    /// склонных фракций). Детерминировано от сида, системы, секунды и счётчика событий.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Если секунда или индексы системы отрицательны.</exception>
    public bool TryGenerateEvent(long second, FactionSystemKey system, out FactionEventInstance? instance)
    {
        if (second < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(second), second, "Секунда не может быть отрицательной.");
        }

        ValidateSystemKey(system);
        long effectiveSecond = Math.Max(second, _state.CurrentSecond);
        MoveClockTo(effectiveSecond, null);
        AlignNextCheckSecond();
        return TryGenerateEventAtCurrentSecond(system, out instance);
    }

    /// <summary>
    /// Продвигает политические часы к целевой секунде и при заданной системе выполняет плановые
    /// проверки событий в пределах бюджета <see cref="FactionConfig.MaxEventChecksPerAdvance"/>.
    /// </summary>
    /// <param name="targetSecond">Целевая игровая секунда (≥ 0).</param>
    /// <param name="system">Система для плановых проверок; без неё часы просто двигаются и истекают события/эффекты.</param>
    /// <remarks>
    /// Детерминировано. При исчерпании бюджета проверок <see cref="FactionAdvanceResult.BudgetExhausted"/>
    /// равен <see langword="true"/>, а <see cref="FactionAdvanceResult.CurrentSecond"/> остаётся на последней
    /// обработанной проверке; повторный вызов с той же целью продолжает с места остановки и даёт тот же итог,
    /// что и один большой прогон. Истёкшие окна выбора разрешаются пассивным вариантом (таймаут).
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Если цель или индексы системы отрицательны.</exception>
    public FactionAdvanceResult AdvanceTo(long targetSecond, FactionSystemKey? system = null)
    {
        if (targetSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetSecond), targetSecond, "Целевая секунда не может быть отрицательной.");
        }

        if (system.HasValue)
        {
            ValidateSystemKey(system.Value);
        }

        long from = _state.CurrentSecond;
        var generated = new List<FactionEventInstance>();
        var outcomes = new List<FactionEventOutcome>();
        if (targetSecond <= from)
        {
            return new FactionAdvanceResult(from, targetSecond, from, false, 0, generated, outcomes);
        }

        if (!system.HasValue)
        {
            MoveClockTo(targetSecond, outcomes);
            AlignNextCheckSecond();
            return new FactionAdvanceResult(from, targetSecond, _state.CurrentSecond, false, 0, generated, outcomes);
        }

        FactionSystemKey targetSystem = system.Value;
        int checks = 0;
        bool budgetExhausted = false;
        AlignNextCheckSecond();
        while (_state.NextCheckSecond <= targetSecond)
        {
            if (checks >= _config.MaxEventChecksPerAdvance)
            {
                budgetExhausted = true;
                break;
            }

            long checkSecond = _state.NextCheckSecond;
            long nextCheck = FactionState.AddClamped(checkSecond, _config.EventCheckIntervalSeconds);
            bool overflowStop = nextCheck == checkSecond;
            _state.NextCheckSecond = nextCheck;
            MoveClockTo(checkSecond, outcomes);
            checks++;
            if (TryGenerateEventAtCurrentSecond(targetSystem, out FactionEventInstance? generatedEvent)
                && generatedEvent is not null)
            {
                generated.Add(generatedEvent);
            }

            if (overflowStop)
            {
                break;
            }
        }

        if (!budgetExhausted)
        {
            MoveClockTo(targetSecond, outcomes);
            AlignNextCheckSecond();
        }

        return new FactionAdvanceResult(from, targetSecond, _state.CurrentSecond, budgetExhausted, checks, generated, outcomes);
    }

    /// <summary>Продвигает часы на целое число секунд (<see cref="Tick"/> — алиас для UI/хоста).</summary>
    /// <param name="deltaSeconds">Число секунд (≤ 0 — no-op).</param>
    /// <param name="system">Необязательная система для плановых проверок событий.</param>
    public FactionAdvanceResult Tick(long deltaSeconds, FactionSystemKey? system = null)
    {
        if (deltaSeconds <= 0)
        {
            return NoOpAdvance();
        }

        long target = FactionState.AddClamped(_state.CurrentSecond, deltaSeconds);
        return AdvanceTo(target, system);
    }

    /// <summary>Продвигает часы на дробное число секунд (floor с эпсилоном; ≤ 0/NaN/∞ — no-op).</summary>
    /// <param name="deltaSeconds">Число секунд.</param>
    /// <param name="system">Необязательная система для плановых проверок событий.</param>
    public FactionAdvanceResult Advance(double deltaSeconds, FactionSystemKey? system = null)
    {
        if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return NoOpAdvance();
        }

        double floored = Math.Floor(deltaSeconds + 1e-9);
        if (floored < 1.0)
        {
            return NoOpAdvance();
        }

        long whole = floored >= long.MaxValue ? long.MaxValue : (long)floored;
        return Tick(whole, system);
    }

    /// <summary>Алиас <see cref="Advance"/> для явного продвижения на дробное число секунд.</summary>
    /// <param name="deltaSeconds">Число секунд.</param>
    /// <param name="system">Необязательная система для плановых проверок событий.</param>
    public FactionAdvanceResult AdvanceSeconds(double deltaSeconds, FactionSystemKey? system = null)
        => Advance(deltaSeconds, system);

    /// <summary>
    /// Разрешает активное событие выбранным вариантом и применяет безопасные последствия-данные:
    /// дельту репутации актора, дельту отношений, смену лидера (выборы) и временный эффект.
    /// </summary>
    /// <param name="instance">Экземпляр, выданный <see cref="TryGenerateEvent"/> или <see cref="FactionAdvanceResult.GeneratedEvents"/>.</param>
    /// <param name="choiceIndex">Индекс варианта (0..<see cref="FactionEventInstance.Choices"/>.Count−1).</param>
    /// <param name="actorId">Актор, чья репутация меняется; <see langword="null"/> или пусто — игрок.</param>
    /// <returns>Исход с фактическими дельтами и данными созданного эффекта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если событие неактивно или окно выбора истекло.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс варианта вне диапазона.</exception>
    public FactionEventOutcome ResolveEventChoice(FactionEventInstance instance, int choiceIndex, string? actorId = null)
    {
        ArgumentNullException.ThrowIfNull(instance);
        int activeIndex = FindActiveEventIndex(instance);
        if (activeIndex < 0)
        {
            throw new InvalidOperationException("Событие не активно или уже разрешено.");
        }

        FactionEventInstance active = _state.ActiveEventsValue[activeIndex];
        if (_state.CurrentSecond > active.ChoiceExpiresSecond)
        {
            throw new InvalidOperationException("Окно выбора истекло.");
        }

        if (choiceIndex < 0 || choiceIndex >= active.Choices.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(choiceIndex), choiceIndex, "Недопустимый индекс варианта выбора.");
        }

        string actor = FactionState.NormalizeActorId(actorId);
        return CompleteEvent(activeIndex, choiceIndex, timedOut: false, actor, _state.CurrentSecond);
    }

    /// <summary>Снимает data-only снимок состояния для сохранения/round-trip.</summary>
    public FactionSaveState CaptureSave()
    {
        var actorIds = new List<string>(_state.ActorReputations.Keys);
        actorIds.Sort(StringComparer.Ordinal);
        var actors = new List<FactionSaveState.ActorSaveData>(actorIds.Count);
        for (int i = 0; i < actorIds.Count; i++)
        {
            string actorId = actorIds[i];
            actors.Add(new FactionSaveState.ActorSaveData
            {
                ActorId = actorId,
                Reputation = (int[])_state.ActorReputations[actorId].Clone(),
            });
        }

        var politics = new List<FactionSaveState.FactionPoliticsSaveData>(FactionState.FactionCount);
        for (int i = 0; i < FactionState.FactionCount; i++)
        {
            FactionPoliticalState political = _state.Politics[i];
            politics.Add(new FactionSaveState.FactionPoliticsSaveData
            {
                Faction = (FactionId)i,
                LeaderIndex = political.LeaderIndex,
                LeaderName = political.LeaderName,
                LastLeaderChangeSecond = political.LastLeaderChangeSecond,
            });
        }

        var cooldowns = new List<FactionSaveState.CooldownSaveData>();
        for (int t = 0; t < FactionCatalog.EventDefinitions.Count; t++)
        {
            FactionEventType eventType = (FactionEventType)t;
            if (_state.LastTriggeredValue.TryGetValue(eventType, out long lastTriggered))
            {
                cooldowns.Add(new FactionSaveState.CooldownSaveData
                {
                    EventType = eventType,
                    LastTriggeredSecond = lastTriggered,
                });
            }
        }

        var activeEvents = new List<FactionSaveState.ActiveEventSaveData>(_state.ActiveEventsValue.Count);
        for (int i = 0; i < _state.ActiveEventsValue.Count; i++)
        {
            FactionEventInstance item = _state.ActiveEventsValue[i];
            activeEvents.Add(new FactionSaveState.ActiveEventSaveData
            {
                EventId = item.EventId,
                Type = item.Type,
                Faction = item.Faction,
                RivalFaction = item.RivalFaction,
                GalaxyIndex = item.System.GalaxyIndex,
                SystemIndex = item.System.SystemIndex,
                CreatedSecond = item.CreatedSecond,
                ChoiceExpiresSecond = item.ChoiceExpiresSecond,
            });
        }

        var activeEffects = new List<FactionSaveState.ActiveEffectSaveData>(_state.ActiveEffectsValue.Count);
        for (int i = 0; i < _state.ActiveEffectsValue.Count; i++)
        {
            FactionPolicyEffect effect = _state.ActiveEffectsValue[i];
            activeEffects.Add(new FactionSaveState.ActiveEffectSaveData
            {
                EffectId = effect.EffectId,
                SourceEventId = effect.SourceEventId,
                EventType = effect.EventType,
                Faction = effect.Faction,
                GalaxyIndex = effect.System.GalaxyIndex,
                SystemIndex = effect.System.SystemIndex,
                CommodityId = effect.CommodityId,
                CreatedSecond = effect.CreatedSecond,
                ExpiresSecond = effect.ExpiresSecond,
                PriceBiasPermille = effect.PriceBiasPermille,
                TariffPermille = effect.TariffPermille,
                MissionRewardBiasPermille = effect.MissionRewardBiasPermille,
                BlocksTrade = effect.BlocksTrade,
                UnlocksForbidden = effect.UnlocksForbidden,
                Label = effect.Label,
            });
        }

        return new FactionSaveState
        {
            SchemaVersion = FactionSaveState.CurrentSchemaVersion,
            ContentVersion = _config.ContentVersion,
            RulesetVersion = _config.RulesetVersion,
            WorldSeed = _state.WorldSeed,
            CurrentSecond = _state.CurrentSecond,
            NextCheckSecond = _state.NextCheckSecond,
            WindowStartSecond = _state.WindowStartSecond,
            EventsInWindow = _state.EventsInWindow,
            EventSequence = _state.EventSequence,
            Relations = (int[])_state.RelationMatrixValue.Clone(),
            Actors = actors,
            Politics = politics,
            Cooldowns = cooldowns,
            ActiveEvents = activeEvents,
            ActiveEffects = activeEffects,
        };
    }

    /// <summary>Сериализует состояние системы в детерминированную JSON-строку (инвариантная культура).</summary>
    public string ToJson() => FactionSaveState.ToJson(CaptureSave());

    /// <summary>Алиас <see cref="ToJson"/> (совместимость с директором событий/директором мира).</summary>
    public string WriteState() => ToJson();

    /// <summary>Восстанавливает систему из DTO сохранения с полной валидацией.</summary>
    /// <param name="state">Сохранённое состояние.</param>
    /// <param name="config">Ожидаемые настройки (версии должны совпасть); <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние повреждено или несовместимо.</exception>
    public static FactionSystem Restore(FactionSaveState state, FactionConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        FactionConfig expected = (config ?? new FactionConfig()).Normalize();
        ValidateSaveState(state, expected);

        ulong root = FactionSeeds.Root(state.WorldSeed, state.ContentVersion, state.RulesetVersion);
        var restored = new FactionState(state.WorldSeed, expected, root)
        {
            CurrentSecond = state.CurrentSecond,
            NextCheckSecond = state.NextCheckSecond,
            WindowStartSecond = state.WindowStartSecond,
            EventsInWindow = state.EventsInWindow,
            EventSequence = state.EventSequence,
        };
        restored.RelationMatrixValue = (int[])state.Relations.Clone();

        for (int i = 0; i < state.Actors.Count; i++)
        {
            FactionSaveState.ActorSaveData actor = state.Actors[i];
            restored.ActorReputations[actor.ActorId] = (int[])actor.Reputation.Clone();
        }

        for (int i = 0; i < state.Politics.Count; i++)
        {
            FactionSaveState.FactionPoliticsSaveData data = state.Politics[i];
            int index = FactionCatalog.Index(data.Faction);
            restored.Politics[index].LeaderIndex = data.LeaderIndex;
            restored.Politics[index].LeaderName = data.LeaderName;
            restored.Politics[index].LastLeaderChangeSecond = data.LastLeaderChangeSecond;
        }

        for (int i = 0; i < state.Cooldowns.Count; i++)
        {
            FactionSaveState.CooldownSaveData cooldown = state.Cooldowns[i];
            restored.LastTriggeredValue[cooldown.EventType] = cooldown.LastTriggeredSecond;
        }

        var system = new FactionSystem(restored);
        for (int i = 0; i < state.ActiveEvents.Count; i++)
        {
            FactionSaveState.ActiveEventSaveData data = state.ActiveEvents[i];
            FactionEventInstance instance = system.BuildInstance(
                data.Type,
                data.Faction,
                data.RivalFaction,
                new FactionSystemKey(data.GalaxyIndex, data.SystemIndex),
                data.CreatedSecond,
                data.EventId);
            restored.ActiveEventsValue.Add(instance);
        }

        for (int i = 0; i < state.ActiveEffects.Count; i++)
        {
            FactionSaveState.ActiveEffectSaveData data = state.ActiveEffects[i];
            restored.ActiveEffectsValue.Add(new FactionPolicyEffect(
                data.EffectId,
                data.SourceEventId,
                data.EventType,
                data.Faction,
                new FactionSystemKey(data.GalaxyIndex, data.SystemIndex),
                data.CommodityId,
                data.CreatedSecond,
                data.ExpiresSecond,
                data.PriceBiasPermille,
                data.TariffPermille,
                data.MissionRewardBiasPermille,
                data.BlocksTrade,
                data.UnlocksForbidden,
                data.Label));
        }

        return system;
    }

    /// <summary>Восстанавливает систему из JSON-строки (round-trip для будущего сейва v2).</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <param name="config">Ожидаемые настройки; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или несовместим.</exception>
    public static FactionSystem ReadJson(string json, FactionConfig? config = null)
        => Restore(FactionSaveState.FromJson(json), config);

    /// <summary>Снимает независимый снимок фракций, отношений, событий и эффектов для UI.</summary>
    /// <param name="actorId">Актор для расчёта репутации/рангов; <see langword="null"/> или пусто — игрок.</param>
    public FactionSystemSnapshot CaptureSnapshot(string? actorId = null)
    {
        string actor = FactionState.NormalizeActorId(actorId);
        long now = _state.CurrentSecond;
        var factions = new FactionView[FactionCatalog.FactionCount];
        for (int i = 0; i < factions.Length; i++)
        {
            FactionId faction = (FactionId)i;
            FactionDefinition definition = FactionCatalog.GetById(faction);
            int reputation = _state.GetReputation(faction, actor);
            FactionRankInfo rank = FactionCatalog.GetRank(faction, reputation);
            FactionPoliticalState political = _state.Politics[i];
            factions[i] = new FactionView(
                definition,
                political.LeaderName,
                political.LeaderIndex,
                reputation,
                rank,
                _state.HasActiveSchism(faction));
        }

        var relations = new List<FactionRelationView>();
        for (int a = 0; a < FactionCatalog.FactionCount; a++)
        {
            for (int b = a + 1; b < FactionCatalog.FactionCount; b++)
            {
                int value = _state.RelationMatrixValue[(a * FactionState.FactionCount) + b];
                relations.Add(new FactionRelationView(
                    (FactionId)a,
                    (FactionId)b,
                    value,
                    FactionCatalog.GetStance(value)));
            }
        }

        var activeEvents = new FactionEventView[_state.ActiveEventsValue.Count];
        for (int i = 0; i < activeEvents.Length; i++)
        {
            activeEvents[i] = new FactionEventView(_state.ActiveEventsValue[i], now);
        }

        var activeEffects = new FactionPolicyEffectView[_state.ActiveEffectsValue.Count];
        for (int i = 0; i < activeEffects.Length; i++)
        {
            activeEffects[i] = new FactionPolicyEffectView(_state.ActiveEffectsValue[i], now);
        }

        var recentOutcomes = new FactionEventOutcome[_state.RecentOutcomesValue.Count];
        for (int i = 0; i < recentOutcomes.Length; i++)
        {
            recentOutcomes[i] = _state.RecentOutcomesValue[i];
        }

        return new FactionSystemSnapshot(
            _state.WorldSeed,
            now,
            actor,
            _state.EventSequence,
            _state.EventsInWindow,
            _state.WindowStartSecond,
            _state.NextCheckSecond,
            factions,
            relations.ToArray(),
            activeEvents,
            activeEffects,
            recentOutcomes);
    }

    private FactionAdvanceResult NoOpAdvance()
    {
        long now = _state.CurrentSecond;
        return new FactionAdvanceResult(
            now,
            now,
            now,
            false,
            0,
            new List<FactionEventInstance>(),
            new List<FactionEventOutcome>());
    }

    private static void ValidateSystemKey(FactionSystemKey system)
    {
        if (!system.IsValid)
        {
            throw new ArgumentOutOfRangeException(
                nameof(system),
                system,
                "Индексы галактики и системы должны быть неотрицательными.");
        }
    }

    private void AlignNextCheckSecond()
    {
        if (_state.NextCheckSecond > _state.CurrentSecond)
        {
            return;
        }

        long interval = _config.EventCheckIntervalSeconds;
        long behind = _state.CurrentSecond - _state.NextCheckSecond;
        long steps = (behind / interval) + 1;
        long advance = steps > long.MaxValue / interval ? long.MaxValue : steps * interval;
        _state.NextCheckSecond = FactionState.AddClamped(_state.NextCheckSecond, advance);
    }

    private void MoveClockTo(long targetSecond, List<FactionEventOutcome>? collectedOutcomes)
    {
        if (targetSecond <= _state.CurrentSecond)
        {
            return;
        }

        while (true)
        {
            int chosenIndex = -1;
            long bestMoment = long.MaxValue;
            ulong bestId = ulong.MaxValue;
            for (int i = 0; i < _state.ActiveEventsValue.Count; i++)
            {
                FactionEventInstance candidate = _state.ActiveEventsValue[i];
                long moment = FactionState.AddClamped(candidate.ChoiceExpiresSecond, 1);
                if (moment > targetSecond)
                {
                    continue;
                }

                if (chosenIndex < 0
                    || moment < bestMoment
                    || (moment == bestMoment && candidate.EventId < bestId))
                {
                    chosenIndex = i;
                    bestMoment = moment;
                    bestId = candidate.EventId;
                }
            }

            if (chosenIndex < 0)
            {
                break;
            }

            FactionEventInstance expiring = _state.ActiveEventsValue[chosenIndex];
            long resolvedSecond = FactionState.AddClamped(expiring.ChoiceExpiresSecond, 1);
            FactionEventOutcome outcome = CompleteEvent(
                chosenIndex,
                expiring.DefaultChoiceIndex,
                timedOut: true,
                FactionState.PlayerActorId,
                resolvedSecond);
            collectedOutcomes?.Add(outcome);
        }

        for (int i = _state.ActiveEffectsValue.Count - 1; i >= 0; i--)
        {
            if (_state.ActiveEffectsValue[i].ExpiresSecond <= targetSecond)
            {
                _state.ActiveEffectsValue.RemoveAt(i);
            }
        }

        _state.CurrentSecond = targetSecond;
    }

    private bool TryGenerateEventAtCurrentSecond(FactionSystemKey system, out FactionEventInstance? instance)
    {
        instance = null;
        long now = _state.CurrentSecond;
        if (_state.ActiveEventsValue.Count >= _config.MaxActiveEvents)
        {
            return false;
        }

        if (_config.MaxEventsPerWindow <= 0)
        {
            return false;
        }

        long windowEnd = FactionState.AddClamped(_state.WindowStartSecond, _config.BudgetWindowSeconds);
        if (now >= windowEnd)
        {
            _state.WindowStartSecond = now;
            _state.EventsInWindow = 0;
        }

        if (_state.EventsInWindow >= _config.MaxEventsPerWindow)
        {
            return false;
        }

        ulong chanceHash = FactionSeeds.For(
            _root,
            FactionSeedPurpose.Chance,
            system.Pack(),
            now,
            _state.EventSequence);
        if (FactionSeeds.Permille(chanceHash) >= _config.EventChancePermille)
        {
            return false;
        }

        var candidateTypes = new List<(FactionEventDefinition Definition, List<FactionId> Factions)>();
        int totalWeight = 0;
        IReadOnlyList<FactionEventDefinition> definitions = FactionCatalog.EventDefinitions;
        for (int i = 0; i < definitions.Count; i++)
        {
            FactionEventDefinition definition = definitions[i];
            if (IsTypeOnCooldown(definition.Type, now))
            {
                continue;
            }

            List<FactionId> eligibleFactions = FindEligibleFactions(definition.Type);
            if (eligibleFactions.Count == 0)
            {
                continue;
            }

            candidateTypes.Add((definition, eligibleFactions));
            totalWeight += definition.Weight;
        }

        if (candidateTypes.Count == 0 || totalWeight <= 0)
        {
            return false;
        }

        ulong typeRollHash = FactionSeeds.For(
            _root,
            FactionSeedPurpose.TypePick,
            system.Pack(),
            now,
            _state.EventSequence);
        int roll = (int)(typeRollHash % (ulong)totalWeight);
        FactionEventDefinition selectedDefinition = candidateTypes[0].Definition;
        List<FactionId> selectedFactions = candidateTypes[0].Factions;
        for (int i = 0; i < candidateTypes.Count; i++)
        {
            int weight = candidateTypes[i].Definition.Weight;
            if (roll < weight)
            {
                selectedDefinition = candidateTypes[i].Definition;
                selectedFactions = candidateTypes[i].Factions;
                break;
            }

            roll -= weight;
        }

        ulong factionRollHash = FactionSeeds.For(
            _root,
            FactionSeedPurpose.FactionPick,
            system.Pack(),
            now,
            _state.EventSequence);
        FactionId faction = selectedFactions[(int)(factionRollHash % (ulong)selectedFactions.Count)];

        ulong rivalRollHash = FactionSeeds.For(
            _root,
            FactionSeedPurpose.RivalPick,
            system.Pack(),
            now,
            _state.EventSequence);
        int rivalSlot = (int)(rivalRollHash % (ulong)(FactionCatalog.FactionCount - 1));
        int factionIndex = FactionCatalog.Index(faction);
        int rivalIndex = rivalSlot >= factionIndex ? rivalSlot + 1 : rivalSlot;
        FactionId rival = (FactionId)rivalIndex;

        ulong eventId = FactionSeeds.For(
            _root,
            FactionSeedPurpose.EventId,
            system.Pack(),
            now,
            _state.EventSequence);
        if (eventId == 0UL)
        {
            eventId = 1UL;
        }

        FactionEventInstance built = BuildInstance(
            selectedDefinition.Type,
            faction,
            rival,
            system,
            now,
            eventId);
        _state.ActiveEventsValue.Add(built);
        _state.LastTriggeredValue[selectedDefinition.Type] = now;
        _state.EventSequence++;
        _state.EventsInWindow++;
        instance = built;
        return true;
    }

    private bool IsTypeOnCooldown(FactionEventType type, long now)
    {
        if (!_state.LastTriggeredValue.TryGetValue(type, out long lastTriggered))
        {
            return false;
        }

        FactionEventDefinition definition = FactionCatalog.GetEventDefinition(type);
        long readySecond = FactionState.AddClamped(lastTriggered, definition.CooldownSeconds);
        return now < readySecond;
    }

    private List<FactionId> FindEligibleFactions(FactionEventType type)
    {
        var result = new List<FactionId>();
        for (int i = 0; i < FactionCatalog.FactionCount; i++)
        {
            FactionId faction = (FactionId)i;
            FactionDefinition definition = FactionCatalog.GetById(faction);
            if (type == FactionEventType.Schism && !definition.SchismProne)
            {
                continue;
            }

            if (type == FactionEventType.Schism && _state.HasActiveSchism(faction))
            {
                continue;
            }

            if (HasPendingEvent(faction, type))
            {
                continue;
            }

            result.Add(faction);
        }

        return result;
    }

    private bool HasPendingEvent(FactionId faction, FactionEventType type)
    {
        for (int i = 0; i < _state.ActiveEventsValue.Count; i++)
        {
            FactionEventInstance active = _state.ActiveEventsValue[i];
            if (active.Faction == faction && active.Type == type)
            {
                return true;
            }
        }

        return false;
    }

    private FactionEventInstance BuildInstance(
        FactionEventType type,
        FactionId faction,
        FactionId rival,
        FactionSystemKey system,
        long createdSecond,
        ulong eventId)
    {
        FactionEventDefinition definition = FactionCatalog.GetEventDefinition(type);
        FactionDefinition factionDefinition = FactionCatalog.GetById(faction);
        string factionName = factionDefinition.Name;
        string title = FormatText(definition.TitleTemplate, factionName);
        string telegraph = FormatText(definition.TelegraphTemplate, factionName);
        FactionEventChoiceDef[] choices;
        if (type == FactionEventType.Election)
        {
            choices = BuildElectionChoices(factionDefinition, factionName, createdSecond, eventId);
        }
        else
        {
            int commodityId = -1;
            if (type == FactionEventType.GoldRush)
            {
                int[] precious = FactionCatalog.GoldRushCommoditiesRaw;
                int pick = FactionSeeds.Range(
                    FactionSeeds.For(_root, FactionSeedPurpose.CommodityPick, eventId, createdSecond, 0),
                    0,
                    precious.Length);
                commodityId = precious[pick];
            }

            choices = new FactionEventChoiceDef[definition.Choices.Count];
            for (int i = 0; i < choices.Length; i++)
            {
                FactionEventChoiceDef prototype = definition.Choices[i];
                choices[i] = prototype.WithContext(
                    FormatText(prototype.Text, factionName),
                    FormatText(prototype.SummaryText, factionName),
                    commodityId,
                    -1);
            }
        }

        long choiceExpires = FactionState.AddClamped(createdSecond, definition.ChoiceWindowSeconds);
        return new FactionEventInstance(
            eventId,
            type,
            faction,
            rival,
            system,
            createdSecond,
            choiceExpires,
            title,
            telegraph,
            definition.DefaultChoiceIndex,
            choices);
    }

    private FactionEventChoiceDef[] BuildElectionChoices(
        FactionDefinition factionDefinition,
        string factionName,
        long createdSecond,
        ulong eventId)
    {
        IReadOnlyList<string> candidates = factionDefinition.LeaderCandidates;
        int count = Math.Min(3, candidates.Count);
        var remaining = new List<int>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            remaining.Add(i);
        }

        var choices = new FactionEventChoiceDef[count];
        for (int slot = 0; slot < count; slot++)
        {
            ulong hash = FactionSeeds.For(_root, FactionSeedPurpose.Candidate, eventId, createdSecond, slot);
            int pick = FactionSeeds.Range(hash, 0, remaining.Count);
            int candidateIndex = remaining[pick];
            remaining.RemoveAt(pick);
            string candidateName = candidates[candidateIndex];
            string text = string.Create(CultureInfo.InvariantCulture, $"Поддержать: {candidateName}");
            string summary = string.Create(
                CultureInfo.InvariantCulture,
                $"{factionName}: новый лидер — {candidateName}.");
            string choiceId = "candidate_" + candidateIndex.ToString(CultureInfo.InvariantCulture);
            choices[slot] = new FactionEventChoiceDef(
                choiceId,
                text,
                summary,
                4,
                5,
                0,
                0,
                0,
                0,
                false,
                false,
                0,
                -1,
                candidateIndex);
        }

        return choices;
    }

    private static string FormatText(string template, string factionName)
        => string.Format(CultureInfo.InvariantCulture, template, factionName);

    private int FindActiveEventIndex(FactionEventInstance instance)
    {
        for (int i = 0; i < _state.ActiveEventsValue.Count; i++)
        {
            if (_state.ActiveEventsValue[i].EventId == instance.EventId)
            {
                return i;
            }
        }

        return -1;
    }

    private FactionEventOutcome CompleteEvent(
        int activeIndex,
        int choiceIndex,
        bool timedOut,
        string actor,
        long resolvedSecond)
    {
        FactionEventInstance active = _state.ActiveEventsValue[activeIndex];
        _state.ActiveEventsValue.RemoveAt(activeIndex);
        if (choiceIndex < 0 || choiceIndex >= active.Choices.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(choiceIndex), choiceIndex, "Недопустимый индекс варианта выбора.");
        }

        FactionEventChoiceDef choice = active.Choices[choiceIndex];
        string normalizedActor = FactionState.NormalizeActorId(actor);
        int factionIndex = FactionCatalog.Index(active.Faction);
        int rivalIndex = FactionCatalog.Index(active.RivalFaction);

        int[] reputations = _state.GetOrCreateActor(normalizedActor);
        int oldReputation = reputations[factionIndex];
        int newReputation = FactionState.ClampReputation((long)oldReputation + choice.ReputationDelta);
        reputations[factionIndex] = newReputation;
        int reputationDelta = newReputation - oldReputation;

        int relationIndex = (factionIndex * FactionState.FactionCount) + rivalIndex;
        int reverseRelationIndex = (rivalIndex * FactionState.FactionCount) + factionIndex;
        int oldRelation = _state.RelationMatrixValue[relationIndex];
        int newRelation = FactionState.ClampRelation((long)oldRelation + choice.RelationDelta);
        _state.RelationMatrixValue[relationIndex] = newRelation;
        _state.RelationMatrixValue[reverseRelationIndex] = newRelation;
        int relationDelta = newRelation - oldRelation;

        string? newLeaderName = null;
        int newLeaderIndex = -1;
        if (active.Type == FactionEventType.Election)
        {
            FactionDefinition factionDefinition = FactionCatalog.GetById(active.Faction);
            if (choice.LeaderCandidateIndex < 0
                || choice.LeaderCandidateIndex >= factionDefinition.LeaderCandidates.Count)
            {
                throw new InvalidOperationException("Некорректный кандидат в событии выборов.");
            }

            FactionPoliticalState political = _state.Politics[factionIndex];
            political.LeaderIndex = choice.LeaderCandidateIndex;
            political.LeaderName = factionDefinition.LeaderCandidates[choice.LeaderCandidateIndex];
            political.LastLeaderChangeSecond = resolvedSecond;
            newLeaderName = political.LeaderName;
            newLeaderIndex = political.LeaderIndex;
        }

        ulong effectId = 0;
        long effectExpires = 0;
        if (active.Type != FactionEventType.Election && choice.EffectDurationSeconds > 0)
        {
            ulong computedEffectId = FactionSeeds.For(
                _root,
                FactionSeedPurpose.EffectId,
                active.EventId,
                resolvedSecond,
                choiceIndex);
            effectId = computedEffectId == 0UL ? 1UL : computedEffectId;
            effectExpires = FactionState.AddClamped(resolvedSecond, choice.EffectDurationSeconds);
            string factionName = FactionCatalog.GetById(active.Faction).Name;
            string label = string.Create(CultureInfo.InvariantCulture, $"{factionName}: {choice.SummaryText}");
            var effect = new FactionPolicyEffect(
                effectId,
                active.EventId,
                active.Type,
                active.Faction,
                active.System,
                choice.EffectCommodityId,
                resolvedSecond,
                effectExpires,
                choice.PriceBiasPermille,
                choice.TariffPermille,
                choice.MissionRewardBiasPermille,
                choice.BlocksTrade,
                choice.UnlocksForbidden,
                label);
            _state.ActiveEffectsValue.Add(effect);
        }

        var outcome = new FactionEventOutcome(
            active.EventId,
            active.Type,
            active.Faction,
            active.RivalFaction,
            active.System,
            choiceIndex,
            choice.Id,
            choice.Text,
            choice.SummaryText,
            timedOut,
            resolvedSecond,
            reputationDelta,
            newReputation,
            relationDelta,
            newRelation,
            choice.CreditHint,
            normalizedActor,
            newLeaderName,
            newLeaderIndex,
            effectId,
            effectExpires);
        _state.RecentOutcomesValue.Add(outcome);
        while (_state.RecentOutcomesValue.Count > FactionState.MaxRecentOutcomes)
        {
            _state.RecentOutcomesValue.RemoveAt(0);
        }

        return outcome;
    }

    private static void ValidateSaveState(FactionSaveState state, FactionConfig config)
    {
        if (state.SchemaVersion != FactionSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы сохранения фракций: {state.SchemaVersion}.");
        }

        if (state.ContentVersion != config.ContentVersion || state.RulesetVersion != config.RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил сохранения фракций не совпадают с конфигурацией.");
        }

        if (state.CurrentSecond < 0
            || state.NextCheckSecond < 0
            || state.WindowStartSecond < 0
            || state.EventsInWindow < 0
            || state.EventSequence < 0)
        {
            throw new InvalidDataException("Сохранение фракций содержит отрицательные счётчики или время.");
        }

        if (state.EventsInWindow > config.MaxEventsPerWindow || state.EventsInWindow > state.EventSequence)
        {
            throw new InvalidDataException("Число событий в окне недопустимо для конфигурации или счётчика событий.");
        }

        if (state.WindowStartSecond > state.CurrentSecond)
        {
            throw new InvalidDataException("Начало бюджетного окна позже текущей секунды.");
        }

        if (state.NextCheckSecond < state.CurrentSecond)
        {
            throw new InvalidDataException("Секунда следующей проверки раньше текущей секунды.");
        }

        int[]? relations = state.Relations;
        int matrixSize = FactionState.FactionCount * FactionState.FactionCount;
        if (relations is null || relations.Length != matrixSize)
        {
            throw new InvalidDataException("Матрица отношений должна содержать 36 значений.");
        }

        for (int a = 0; a < FactionState.FactionCount; a++)
        {
            if (relations[(a * FactionState.FactionCount) + a] != 0)
            {
                throw new InvalidDataException("Диагональ матрицы отношений должна быть нулевой.");
            }

            for (int b = 0; b < FactionState.FactionCount; b++)
            {
                int value = relations[(a * FactionState.FactionCount) + b];
                if (value < FactionState.MinRelation || value > FactionState.MaxRelation)
                {
                    throw new InvalidDataException("Значение отношения вне диапазона −1000…+1000.");
                }

                if (value != relations[(b * FactionState.FactionCount) + a])
                {
                    throw new InvalidDataException("Матрица отношений должна быть симметричной.");
                }
            }
        }

        List<FactionSaveState.ActorSaveData>? actors = state.Actors;
        if (actors is null || actors.Count == 0 || actors.Count > MaxSavedActors)
        {
            throw new InvalidDataException("Список акторов пуст или превышает допустимый размер.");
        }

        var actorIds = new HashSet<string>(StringComparer.Ordinal);
        bool hasPlayer = false;
        for (int i = 0; i < actors.Count; i++)
        {
            FactionSaveState.ActorSaveData? actor = actors[i];
            if (actor is null)
            {
                throw new InvalidDataException("Запись актора не может быть null.");
            }

            string actorId = actor.ActorId;
            if (string.IsNullOrWhiteSpace(actorId) || actorId.Length > FactionState.MaxActorIdLength)
            {
                throw new InvalidDataException("Некорректный идентификатор актора.");
            }

            if (!actorIds.Add(actorId))
            {
                throw new InvalidDataException("Повторяющийся идентификатор актора.");
            }

            if (string.Equals(actorId, FactionState.PlayerActorId, StringComparison.Ordinal))
            {
                hasPlayer = true;
            }

            int[]? reputations = actor.Reputation;
            if (reputations is null || reputations.Length != FactionState.FactionCount)
            {
                throw new InvalidDataException("Репутация актора должна содержать 6 значений.");
            }

            for (int f = 0; f < reputations.Length; f++)
            {
                if (reputations[f] < FactionState.MinReputation || reputations[f] > FactionState.MaxReputation)
                {
                    throw new InvalidDataException("Репутация актора вне диапазона −1000…+1000.");
                }
            }
        }

        if (!hasPlayer)
        {
            throw new InvalidDataException("Сохранение не содержит репутации игрока.");
        }

        List<FactionSaveState.FactionPoliticsSaveData>? politics = state.Politics;
        if (politics is null || politics.Count != FactionState.FactionCount)
        {
            throw new InvalidDataException("Список политики фракций должен содержать 6 записей.");
        }

        var seenFactions = new bool[FactionState.FactionCount];
        for (int i = 0; i < politics.Count; i++)
        {
            FactionSaveState.FactionPoliticsSaveData? data = politics[i];
            if (data is null)
            {
                throw new InvalidDataException("Запись политики фракции не может быть null.");
            }

            if (!FactionCatalog.IsKnownFaction(data.Faction))
            {
                throw new InvalidDataException("Политика ссылается на неизвестную фракцию.");
            }

            int factionIndex = FactionCatalog.Index(data.Faction);
            if (seenFactions[factionIndex])
            {
                throw new InvalidDataException("Повторяющаяся запись политики фракции.");
            }

            seenFactions[factionIndex] = true;
            FactionDefinition definition = FactionCatalog.GetById(data.Faction);
            if (data.LeaderIndex < 0 || data.LeaderIndex >= definition.LeaderCandidates.Count)
            {
                throw new InvalidDataException("Индекс лидера вне списка кандидатов.");
            }

            if (data.LeaderName is null
                || !string.Equals(data.LeaderName, definition.LeaderCandidates[data.LeaderIndex], StringComparison.Ordinal))
            {
                throw new InvalidDataException("Имя лидера не совпадает с кандидатом.");
            }

            if (data.LastLeaderChangeSecond < 0 || data.LastLeaderChangeSecond > state.CurrentSecond)
            {
                throw new InvalidDataException("Некорректная секунда смены лидера.");
            }
        }

        List<FactionSaveState.CooldownSaveData>? cooldowns = state.Cooldowns;
        if (cooldowns is null)
        {
            throw new InvalidDataException("Сохранение не содержит списка кулдаунов.");
        }

        var seenCooldowns = new bool[FactionCatalog.EventDefinitions.Count];
        for (int i = 0; i < cooldowns.Count; i++)
        {
            FactionSaveState.CooldownSaveData? data = cooldowns[i];
            if (data is null)
            {
                throw new InvalidDataException("Запись кулдауна не может быть null.");
            }

            if (!FactionCatalog.IsKnownEventType(data.EventType))
            {
                throw new InvalidDataException("Кулдаун ссылается на неизвестный тип события.");
            }

            int typeIndex = (int)data.EventType;
            if (seenCooldowns[typeIndex])
            {
                throw new InvalidDataException("Повторяющийся кулдаун типа события.");
            }

            seenCooldowns[typeIndex] = true;
            if (data.LastTriggeredSecond < 0 || data.LastTriggeredSecond > state.CurrentSecond)
            {
                throw new InvalidDataException("Кулдаун содержит некорректную секунду.");
            }
        }

        List<FactionSaveState.ActiveEventSaveData>? activeEvents = state.ActiveEvents;
        if (activeEvents is null || activeEvents.Count > config.MaxActiveEvents)
        {
            throw new InvalidDataException("Список активных событий превышает лимит конфигурации.");
        }

        var eventIds = new HashSet<ulong>();
        for (int i = 0; i < activeEvents.Count; i++)
        {
            FactionSaveState.ActiveEventSaveData? data = activeEvents[i];
            if (data is null)
            {
                throw new InvalidDataException("Запись активного события не может быть null.");
            }

            if (data.EventId == 0 || !eventIds.Add(data.EventId))
            {
                throw new InvalidDataException("Некорректный или повторяющийся идентификатор активного события.");
            }

            if (!FactionCatalog.IsKnownEventType(data.Type)
                || !FactionCatalog.IsKnownFaction(data.Faction)
                || !FactionCatalog.IsKnownFaction(data.RivalFaction)
                || data.Faction == data.RivalFaction)
            {
                throw new InvalidDataException("Активное событие содержит недопустимый тип или фракции.");
            }

            if (data.GalaxyIndex < 0 || data.SystemIndex < 0)
            {
                throw new InvalidDataException("Активное событие содержит отрицательные индексы системы.");
            }

            if (data.CreatedSecond < 0 || data.CreatedSecond > state.CurrentSecond)
            {
                throw new InvalidDataException("Активное событие содержит некорректную секунду создания.");
            }

            FactionEventDefinition definition = FactionCatalog.GetEventDefinition(data.Type);
            long expectedExpires = FactionState.AddClamped(data.CreatedSecond, definition.ChoiceWindowSeconds);
            if (data.ChoiceExpiresSecond != expectedExpires)
            {
                throw new InvalidDataException("Временные границы активного события не совпадают с каталогом.");
            }

            if (data.ChoiceExpiresSecond < state.CurrentSecond)
            {
                throw new InvalidDataException("Активное событие уже истекло по текущей секунде сохранения.");
            }

            if (data.Type == FactionEventType.Schism
                && !FactionCatalog.GetById(data.Faction).SchismProne)
            {
                throw new InvalidDataException("Схизма назначена фракции, не склонной к расколу.");
            }
        }

        List<FactionSaveState.ActiveEffectSaveData>? activeEffects = state.ActiveEffects;
        if (activeEffects is null || activeEffects.Count > MaxSavedEffects)
        {
            throw new InvalidDataException("Список активных эффектов превышает допустимый размер.");
        }

        var effectIds = new HashSet<ulong>();
        for (int i = 0; i < activeEffects.Count; i++)
        {
            FactionSaveState.ActiveEffectSaveData? data = activeEffects[i];
            if (data is null)
            {
                throw new InvalidDataException("Запись активного эффекта не может быть null.");
            }

            if (data.EffectId == 0 || !effectIds.Add(data.EffectId))
            {
                throw new InvalidDataException("Некорректный или повторяющийся идентификатор эффекта.");
            }

            if (data.SourceEventId == 0)
            {
                throw new InvalidDataException("Эффект не содержит идентификатора события-источника.");
            }

            if (!FactionCatalog.IsKnownEventType(data.EventType)
                || data.EventType == FactionEventType.Election
                || !FactionCatalog.IsKnownFaction(data.Faction))
            {
                throw new InvalidDataException("Активный эффект содержит недопустимый тип или фракцию.");
            }

            if (data.GalaxyIndex < 0 || data.SystemIndex < 0)
            {
                throw new InvalidDataException("Активный эффект содержит отрицательные индексы системы.");
            }

            if (data.CommodityId < -1 || data.CommodityId >= CommodityCatalog.Count)
            {
                throw new InvalidDataException("Активный эффект содержит недопустимый товар.");
            }

            if (data.CreatedSecond < 0 || data.CreatedSecond > state.CurrentSecond)
            {
                throw new InvalidDataException("Активный эффект содержит некорректную секунду создания.");
            }

            if (data.ExpiresSecond <= data.CreatedSecond || data.ExpiresSecond <= state.CurrentSecond)
            {
                throw new InvalidDataException("Активный эффект уже истёк или имеет неверные временные границы.");
            }

            if (data.PriceBiasPermille < -MaxPermillePriceBias || data.PriceBiasPermille > MaxPermillePriceBias)
            {
                throw new InvalidDataException("Надбавка к цене эффекта вне допустимого диапазона.");
            }

            if (data.TariffPermille < 0 || data.TariffPermille > 1000)
            {
                throw new InvalidDataException("Пошлина эффекта вне диапазона 0…1000 permille.");
            }

            if (data.MissionRewardBiasPermille < -MaxPermillePriceBias
                || data.MissionRewardBiasPermille > MaxPermillePriceBias)
            {
                throw new InvalidDataException("Надбавка к награде миссий вне допустимого диапазона.");
            }

            if (string.IsNullOrWhiteSpace(data.Label) || data.Label.Length > MaxSavedEffectsLabelLength)
            {
                throw new InvalidDataException("Некорректная подпись активного эффекта.");
            }
        }
    }
}
