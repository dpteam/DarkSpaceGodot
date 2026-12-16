using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Disasters;

/// <summary>
/// Детерминированный директор бедствий «Течи» Phase 0: выбор типа, тяжести и отсека
/// от <c>(worldSeed, runIndex, tick)</c> с учётом редкости, кулдаунов, лимита активных и паузы.
/// </summary>
/// <remarks>
/// <para>
/// Директор не хранит скрытого состояния: выбор зависит от мирового сида, номера смены, тика
/// и состояния корабля (<see cref="ShipSystemsState"/>). Все броски — через
/// <see cref="DisasterSeeds"/> и <see cref="DeterministicRandom"/>; системные часы и
/// недетерминированный ГСЧ не используются.
/// </para>
/// <para>
/// Штатный розыгрыш <see cref="TrySpawn"/> соблюдает лимит <see cref="DisasterConfig.MaxActiveDisasters"/>,
/// паузу <see cref="DisasterConfig.MinGapBetweenDisastersSeconds"/>, кулдауны типов и запрет
/// новых бедствий в статусе <see cref="ShipStatus.Evacuated"/>. Цепочки и распространение
/// запускаются внутри <see cref="DisasterSystem.Step"/> и тоже упираются в лимит активных.
/// </para>
/// </remarks>
public sealed class DisasterDirector
{
    private const double Epsilon = 1e-9;

    private DisasterDirector(ulong worldSeed, int runIndex)
    {
        WorldSeed = worldSeed;
        RunIndex = runIndex < 0 ? 0 : runIndex;
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Номер смены/забега (отрицательные приводятся к 0).</summary>
    public int RunIndex { get; }

    /// <summary>Создаёт директор бедствий для мирового сида и смены.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="runIndex">Номер смены/забега (отрицательные приводятся к 0).</param>
    public static DisasterDirector Create(ulong worldSeed, int runIndex = 0)
        => new(worldSeed, runIndex);

    /// <summary>Корневой сид бедствий для заданной конфигурации.</summary>
    /// <param name="config">Настройки подсистемы.</param>
    public ulong RootSeed(DisasterConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return DisasterSeeds.Root(WorldSeed, config.ContentVersion, config.RulesetVersion);
    }

    /// <summary>
    /// Чистый детерминированный выбор бедствия от <c>(worldSeed, runIndex, tick)</c> без учёта
    /// состояния корабля и кулдаунов (все типы/отсеки каталога допустимы).
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="runIndex">Номер смены (отрицательные приводятся к 0).</param>
    /// <param name="tick">Тик/шаг симуляции (отрицательные приводятся к 0).</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    public static DisasterRoll RollAt(ulong worldSeed, int runIndex, long tick, DisasterConfig? config = null)
    {
        DisasterConfig effective = (config ?? new DisasterConfig()).Normalize();
        ulong root = DisasterSeeds.Root(worldSeed, effective.ContentVersion, effective.RulesetVersion);
        ulong seed = DisasterSeeds.Spawn(root, runIndex, tick);
        var rng = new DeterministicRandom(seed);

        var kinds = new List<DisasterKind>(DisasterCatalog.Count);
        for (int i = 0; i < DisasterCatalog.All.Count; i++)
        {
            kinds.Add(DisasterCatalog.All[i].Kind);
        }

        DisasterKind kind = PickKind(kinds, effective, rng);
        DisasterDefinition definition = DisasterCatalog.Get(kind);
        DisasterSeverity severity = PickSeverity(definition, effective, rng);
        List<ShipCompartmentKind> compartments = CollectCompartments(definition, state: null);
        ShipCompartmentKind compartment = PickCompartment(compartments, rng);
        return new DisasterRoll(kind, severity, compartment, seed);
    }

    /// <summary>
    /// Детерминированно выбирает следующее бедствие с учётом кулдаунов, активных бедствий,
    /// разрушенных отсеков и лимита активных; возвращает <see langword="null"/>, если выбора нет.
    /// </summary>
    /// <param name="state">Состояние корабля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public DisasterRoll? Roll(ShipSystemsState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsEvacuated)
        {
            return null;
        }

        DisasterConfig config = state.Config;
        if (state.ActiveList.Count >= config.MaxActiveDisasters)
        {
            return null;
        }

        ulong root = RootSeed(config);
        ulong seed = DisasterSeeds.Spawn(root, RunIndex, state.Tick);
        var rng = new DeterministicRandom(seed);

        var eligibleKinds = new List<DisasterKind>(DisasterCatalog.Count);
        for (int i = 0; i < DisasterCatalog.All.Count; i++)
        {
            DisasterDefinition definition = DisasterCatalog.All[i];
            if (state.ElapsedSeconds + Epsilon < state.CooldownUntilSecond(definition.Kind))
            {
                continue;
            }

            List<ShipCompartmentKind> compartments = CollectCompartments(definition, state);
            if (compartments.Count > 0)
            {
                eligibleKinds.Add(definition.Kind);
            }
        }

        if (eligibleKinds.Count == 0)
        {
            return null;
        }

        DisasterKind kind = PickKind(eligibleKinds, config, rng);
        DisasterDefinition chosen = DisasterCatalog.Get(kind);
        DisasterSeverity severity = PickSeverity(chosen, config, rng);
        List<ShipCompartmentKind> eligibleCompartments = CollectCompartments(chosen, state);
        if (eligibleCompartments.Count == 0)
        {
            return null;
        }

        ShipCompartmentKind compartment = PickCompartment(eligibleCompartments, rng);
        return new DisasterRoll(kind, severity, compartment, seed);
    }

    /// <summary>
    /// Пытается детерминированно запустить следующее бедствие директора в состоянии корабля.
    /// </summary>
    /// <param name="state">Состояние корабля.</param>
    /// <param name="instance">Созданный экземпляр (в фазе телеграфа) или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если бедствие запущено.</returns>
    /// <remarks>
    /// Возвращает <see langword="false"/> при эвакуации, достигнутом лимите активных, паузе,
    /// отсутствии подходящих типов/отсеков (кулдауны, дубли в отсеке, разрушенные отсеки).
    /// </remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public bool TrySpawn(ShipSystemsState state, out DisasterInstance? instance)
    {
        ArgumentNullException.ThrowIfNull(state);
        instance = null;
        DisasterConfig config = state.Config;
        if (state.IsEvacuated)
        {
            return false;
        }

        if (state.ActiveList.Count >= config.MaxActiveDisasters)
        {
            return false;
        }

        if (state.ElapsedSeconds + Epsilon < state.NextSpawnAllowedSecond)
        {
            return false;
        }

        DisasterRoll? roll = Roll(state);
        if (roll is null)
        {
            return false;
        }

        if (!DisasterSystem.TryStartDisaster(
                state,
                roll.Kind,
                roll.Severity,
                roll.Compartment,
                DisasterSource.Director,
                state.Tick,
                state.ElapsedSeconds,
                out DisasterInstance? spawned)
            || spawned is null)
        {
            return false;
        }

        state.NextSpawnAllowedSecond = state.ElapsedSeconds + config.MinGapBetweenDisastersSeconds;
        instance = spawned;
        return true;
    }

    private static List<ShipCompartmentKind> CollectCompartments(
        DisasterDefinition definition,
        ShipSystemsState? state)
    {
        var result = new List<ShipCompartmentKind>(ShipLayout.CompartmentCount);
        IReadOnlyList<ShipCompartmentKind> all = ShipLayout.AllKinds;
        for (int i = 0; i < all.Count; i++)
        {
            ShipCompartmentKind kind = all[i];
            if ((DisasterCatalog.ToMask(kind) & definition.Compartments) == 0)
            {
                continue;
            }

            if (state is null)
            {
                result.Add(kind);
                continue;
            }

            if (state.GetCompartment(kind).Destroyed)
            {
                continue;
            }

            if (DisasterSystem.HasActiveDisaster(state, definition.Kind, kind))
            {
                continue;
            }

            result.Add(kind);
        }

        return result;
    }

    private static DisasterKind PickKind(
        IReadOnlyList<DisasterKind> eligibleKinds,
        DisasterConfig config,
        DeterministicRandom rng)
    {
        long totalWeight = 0;
        for (int i = 0; i < eligibleKinds.Count; i++)
        {
            DisasterDefinition definition = DisasterCatalog.Get(eligibleKinds[i]);
            totalWeight += (long)definition.Weight * config.GetRarityWeight(definition.Rarity);
        }

        ulong roll = rng.NextUInt64() % (ulong)totalWeight;
        for (int i = 0; i < eligibleKinds.Count; i++)
        {
            DisasterDefinition definition = DisasterCatalog.Get(eligibleKinds[i]);
            ulong weight = (ulong)((long)definition.Weight * config.GetRarityWeight(definition.Rarity));
            if (roll < weight)
            {
                return definition.Kind;
            }

            roll -= weight;
        }

        return eligibleKinds[eligibleKinds.Count - 1];
    }

    private static DisasterSeverity PickSeverity(
        DisasterDefinition definition,
        DisasterConfig config,
        DeterministicRandom rng)
    {
        int min = (int)definition.MinSeverity;
        int max = (int)definition.MaxSeverity;
        long totalWeight = 0;
        for (int value = min; value <= max; value++)
        {
            totalWeight += config.GetSeverityWeight((DisasterSeverity)value);
        }

        ulong roll = rng.NextUInt64() % (ulong)totalWeight;
        for (int value = min; value <= max; value++)
        {
            ulong weight = (ulong)config.GetSeverityWeight((DisasterSeverity)value);
            if (roll < weight)
            {
                return (DisasterSeverity)value;
            }

            roll -= weight;
        }

        return definition.MinSeverity;
    }

    private static ShipCompartmentKind PickCompartment(
        IReadOnlyList<ShipCompartmentKind> compartments,
        DeterministicRandom rng)
    {
        ulong roll = rng.NextUInt64() % (ulong)compartments.Count;
        return compartments[(int)roll];
    }
}
