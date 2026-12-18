using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>
/// Чистая сессия микро-взаимодействий: выбор одной подсказки по близости, кулдауны, визиты,
/// одноразовые действия и детерминированный флейвор.
/// </summary>
/// <remarks>
/// <para>
/// Сессия не знает о движке, сцене, камере и позиции игрока: вызывающий слой передаёт
/// <see cref="MicroInteractionProximitySample"/> с расстояниями и авторитетные игровые секунды.
/// Это позволяет использовать модуль и в бесшовном мире, и в тестах без движка.
/// </para>
/// <para>
/// Все отказы объяснимы: <see cref="MicroInteractionOutcome.ResultText"/> содержит причину и
/// подсказку, что сделать. Награда возвращается как данные; настроение, косметика и социальные
/// флаги пишутся в <see cref="State"/>, а расходники/диковинки применяет слой-владелец.
/// </para>
/// </remarks>
public sealed class MicroInteractionSession
{
    private readonly MicroInteractionCatalog _catalog;
    private readonly MicroInteractionState _state;

    /// <summary>Создаёт сессию поверх каталога и состояния.</summary>
    /// <param name="worldSeed">Мировой сид; используется, если у состояния ещё нет сида.</param>
    /// <param name="catalog">Каталог (по умолчанию <see cref="MicroInteractionCatalog.Default"/>).</param>
    /// <param name="state">Загруженное состояние или <see langword="null"/> для нового.</param>
    public MicroInteractionSession(
        ulong worldSeed = 0UL,
        MicroInteractionCatalog? catalog = null,
        MicroInteractionState? state = null)
    {
        _catalog = catalog ?? MicroInteractionCatalog.Default;
        _state = state ?? new MicroInteractionState();
        if (_state.WorldSeed == 0UL)
        {
            _state.WorldSeed = worldSeed;
        }
    }

    /// <summary>Активный каталог.</summary>
    public MicroInteractionCatalog Catalog => _catalog;

    /// <summary>Живое состояние модуля.</summary>
    public MicroInteractionState State => _state;

    /// <summary>Мировой сид, от которого зависит выбор флейвора.</summary>
    public ulong WorldSeed => _state.WorldSeed;

    /// <summary>Текущий номер визита.</summary>
    public int VisitIndex => _state.VisitIndex;

    /// <summary>
    /// Открывает новый визит: сбрасывает ограничения «раз за визит» и двигает часы вперёд.
    /// </summary>
    /// <param name="gameSecond">Игровая секунда начала визита (отрицательная трактуется как 0).</param>
    public void BeginVisit(long gameSecond)
    {
        if (_state.VisitIndex < int.MaxValue)
        {
            _state.VisitIndex++;
        }

        TouchClock(gameSecond);
    }

    /// <summary>Синхронизирует сохранённые часы состояния с авторитетным временем хоста.</summary>
    /// <param name="gameSecond">Игровая секунда (отрицательная трактуется как 0).</param>
    public void TouchClock(long gameSecond)
    {
        long value = gameSecond > 0L ? gameSecond : 0L;
        if (value > _state.ClockSecond)
        {
            _state.ClockSecond = value;
        }
    }

    /// <summary>
    /// Выбирает ровно одну подсказку: ближайшее доступное по контексту взаимодействие в радиусе.
    /// Если ближайшее занято кулдауном/визитом, подсказка всё равно возвращается с причиной.
    /// </summary>
    /// <param name="context">Текущий контекст игрока.</param>
    /// <param name="samples">Образцы близости; <see langword="null"/> или пустой список — нет подсказки.</param>
    /// <param name="gameSecond">Игровая секунда (отрицательная трактуется как 0).</param>
    /// <returns>Подсказка или <see langword="null"/>, если рядом нет подходящих объектов.</returns>
    public MicroInteractionHint? Hint(
        MicroInteractionContext context,
        IReadOnlyList<MicroInteractionProximitySample>? samples,
        long gameSecond)
    {
        if (samples is null || samples.Count == 0)
        {
            return null;
        }

        long now = gameSecond > 0L ? gameSecond : 0L;
        TouchClock(now);

        MicroInteractionDefinition? best = null;
        double bestDistance = double.PositiveInfinity;
        int bestOrder = int.MaxValue;
        for (int i = 0; i < samples.Count; i++)
        {
            MicroInteractionProximitySample? sample = samples[i];
            if (sample is null || string.IsNullOrWhiteSpace(sample.InteractionId))
            {
                continue;
            }

            if (!double.IsFinite(sample.DistanceMeters) || sample.DistanceMeters < 0.0)
            {
                continue;
            }

            MicroInteractionDefinition? definition = _catalog.Find(sample.InteractionId);
            if (definition is null || definition.Context != context)
            {
                continue;
            }

            if (!MicroInteractionProximity.IsWithinRadius(sample.DistanceMeters, definition.UseRadiusMeters))
            {
                continue;
            }

            int order = _catalog.IndexOf(definition.Id);
            bool better = sample.DistanceMeters < bestDistance
                || (sample.DistanceMeters == bestDistance && order < bestOrder);
            if (!better)
            {
                continue;
            }

            best = definition;
            bestDistance = sample.DistanceMeters;
            bestOrder = order;
        }

        return best is null ? null : BuildHint(best, bestDistance, now);
    }

    /// <summary>
    /// Пытается выполнить взаимодействие: проверяет id, контекст, дистанцию, визит, одноразовость
    /// и кулдаун, затем пишет счётчики/награды в состояние.
    /// </summary>
    /// <param name="interactionId">Стабильный id взаимодействия.</param>
    /// <param name="gameSecond">Авторитетная игровая секунда.</param>
    /// <param name="context">Текущий контекст игрока.</param>
    /// <param name="distanceMeters">Расстояние до объекта в метрах.</param>
    /// <returns>Результат с причиной отказа или текстом выполнения.</returns>
    public MicroInteractionOutcome Attempt(
        string? interactionId,
        long gameSecond,
        MicroInteractionContext context,
        double distanceMeters)
    {
        if (string.IsNullOrWhiteSpace(interactionId) || interactionId.Length > MicroInteractionLimits.MaxIdLength)
        {
            return Denied(null, interactionId ?? string.Empty, MicroInteractionDenialReason.InvalidInput, 0L, 0L);
        }

        if (gameSecond < 0L)
        {
            return Denied(null, interactionId, MicroInteractionDenialReason.InvalidInput, 0L, 0L);
        }

        if (!double.IsFinite(distanceMeters) || distanceMeters < 0.0)
        {
            return Denied(null, interactionId, MicroInteractionDenialReason.InvalidInput, gameSecond, 0L);
        }

        MicroInteractionDefinition? definition = _catalog.Find(interactionId);
        if (definition is null)
        {
            return Denied(null, interactionId, MicroInteractionDenialReason.UnknownInteraction, gameSecond, 0L);
        }

        TouchClock(gameSecond);

        if (definition.Context != context)
        {
            return Denied(definition, interactionId, MicroInteractionDenialReason.WrongContext, gameSecond, 0L);
        }

        if (!MicroInteractionProximity.IsWithinRadius(distanceMeters, definition.UseRadiusMeters))
        {
            return Denied(definition, interactionId, MicroInteractionDenialReason.TooFar, gameSecond, 0L);
        }

        MicroInteractionEntryData? entry = _state.FindEntry(definition.Id);
        if (definition.Frequency == MicroInteractionFrequency.OneShot && entry is { OneShotUsed: true })
        {
            return Denied(definition, interactionId, MicroInteractionDenialReason.AlreadyUsed, gameSecond, 0L);
        }

        if (definition.Frequency == MicroInteractionFrequency.OncePerVisit
            && entry is not null
            && entry.UsedVisitIndex == _state.VisitIndex)
        {
            return Denied(definition, interactionId, MicroInteractionDenialReason.UsedThisVisit, gameSecond, 0L);
        }

        long remaining = CooldownRemaining(definition, entry, gameSecond);
        if (remaining > 0L)
        {
            return Denied(definition, interactionId, MicroInteractionDenialReason.Cooldown, gameSecond, remaining);
        }

        int useIndex = entry?.Uses ?? 0;
        string flavor = FlavorFor(definition, useIndex);
        if (entry is null && _state.Entries is { Count: >= MicroInteractionLimits.MaxEntries })
        {
            return Denied(definition, interactionId, MicroInteractionDenialReason.InvalidInput, gameSecond, 0L);
        }

        MicroInteractionEntryData record = _state.GetOrCreateEntry(definition.Id);
        record.Uses = record.Uses == int.MaxValue ? int.MaxValue : record.Uses + 1;
        if (record.FirstUsedSecond < 0L)
        {
            record.FirstUsedSecond = gameSecond;
        }

        record.LastUsedSecond = gameSecond;
        if (definition.Frequency == MicroInteractionFrequency.OneShot)
        {
            record.OneShotUsed = true;
        }

        if (definition.Frequency == MicroInteractionFrequency.OncePerVisit)
        {
            record.UsedVisitIndex = _state.VisitIndex;
        }

        ApplyReward(definition.Reward);
        long afterCooldown = CooldownRemaining(definition, record, gameSecond);
        return new MicroInteractionOutcome(
            true,
            MicroInteractionDenialReason.None,
            definition.Id,
            definition.Title,
            definition.ResultText,
            flavor,
            MicroInteractionText.RewardLine(definition.Reward),
            definition.Reward ?? MicroInteractionReward.None,
            afterCooldown);
    }

    /// <summary>Возвращает копию состояния для сохранения (с актуальными часами).</summary>
    /// <param name="gameSecond">Игровая секунда (отрицательная трактуется как 0).</param>
    public MicroInteractionState CaptureState(long gameSecond)
    {
        TouchClock(gameSecond);
        return _state.Clamped();
    }

    private MicroInteractionHint BuildHint(MicroInteractionDefinition definition, double distanceMeters, long gameSecond)
    {
        MicroInteractionEntryData? entry = _state.FindEntry(definition.Id);
        long remaining = CooldownRemaining(definition, entry, gameSecond);
        MicroInteractionHintAvailability availability = ResolveAvailability(definition, entry, gameSecond, remaining);
        return new MicroInteractionHint(
            definition.Id,
            definition.Context,
            definition.Trigger,
            definition.Title,
            definition.ActionText,
            FlavorFor(definition, entry?.Uses ?? 0),
            MicroInteractionText.DefaultKeyHint,
            distanceMeters,
            remaining,
            availability);
    }

    private MicroInteractionHintAvailability ResolveAvailability(
        MicroInteractionDefinition definition,
        MicroInteractionEntryData? entry,
        long gameSecond,
        long cooldownRemaining)
    {
        if (definition.Frequency == MicroInteractionFrequency.OneShot && entry is { OneShotUsed: true })
        {
            return MicroInteractionHintAvailability.AlreadyUsed;
        }

        if (definition.Frequency == MicroInteractionFrequency.OncePerVisit
            && entry is not null
            && entry.UsedVisitIndex == _state.VisitIndex)
        {
            return MicroInteractionHintAvailability.UsedThisVisit;
        }

        return cooldownRemaining > 0L
            ? MicroInteractionHintAvailability.CoolingDown
            : MicroInteractionHintAvailability.Ready;
    }

    private static long CooldownRemaining(
        MicroInteractionDefinition definition,
        MicroInteractionEntryData? entry,
        long gameSecond)
    {
        if (definition.CooldownSeconds <= 0 || entry is null || entry.Uses <= 0 || entry.LastUsedSecond < 0L)
        {
            return 0L;
        }

        long elapsed = gameSecond - entry.LastUsedSecond;
        if (elapsed < 0L)
        {
            // Часы откатились назад (загрузка/реплей): кулдаун считаем полным, а не истёкшим.
            return definition.CooldownSeconds;
        }

        long remaining = definition.CooldownSeconds - elapsed;
        return remaining > 0L ? remaining : 0L;
    }

    private string FlavorFor(MicroInteractionDefinition definition, int useIndex)
    {
        if (definition.FlavorLines is null || definition.FlavorLines.Count == 0)
        {
            return string.Empty;
        }

        int index = MicroInteractionSeeds.FlavorIndex(
            _state.WorldSeed,
            definition.Id,
            useIndex,
            definition.FlavorLines.Count);
        return definition.FlavorLines[index] ?? string.Empty;
    }

    private void ApplyReward(MicroInteractionReward? reward)
    {
        if (reward is null || reward.Kind == MicroRewardKind.None)
        {
            return;
        }

        switch (reward.Kind)
        {
            case MicroRewardKind.Mood:
                _state.AddMood(reward.Amount <= 0 ? 1 : reward.Amount);
                break;
            case MicroRewardKind.Cosmetic:
                if (!string.IsNullOrWhiteSpace(reward.Id))
                {
                    _state.AddCollectible(reward.Id);
                }

                break;
            case MicroRewardKind.Social:
                if (!string.IsNullOrWhiteSpace(reward.Id))
                {
                    _state.AddSocialFlag(reward.Id);
                }

                break;
        }
    }

    private MicroInteractionOutcome Denied(
        MicroInteractionDefinition? definition,
        string interactionId,
        MicroInteractionDenialReason reason,
        long gameSecond,
        long cooldownRemaining)
    {
        MicroInteractionEntryData? entry = definition is null ? null : _state.FindEntry(definition.Id);
        string flavor = definition is null ? string.Empty : FlavorFor(definition, entry?.Uses ?? 0);
        return new MicroInteractionOutcome(
            false,
            reason,
            definition?.Id ?? interactionId,
            definition?.Title ?? interactionId,
            MicroInteractionText.DenialLine(reason, cooldownRemaining),
            flavor,
            string.Empty,
            MicroInteractionReward.None,
            cooldownRemaining);
    }
}