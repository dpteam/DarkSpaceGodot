using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Детерминированный слой звёздных войн A-Life Phase 3a.
/// </summary>
/// <remarks>
/// <para>
/// Слой полностью опционален: при <see cref="LivingUniverse.WarsEnabled"/> = <see langword="false"/>
/// ни один метод шага не вызывается и состояние Phase 0/digest не меняются. Все решения выводятся
/// из <see cref="ALifeSeeds"/> (домены <see cref="ALifeDomain.War"/> и <see cref="ALifeDomain.Refugee"/>)
/// по шагу фракций, поэтому войны детерминированы от сида и времени и не зависят от порядка пробуждения клеток.
/// </para>
/// <para>
/// Влияние на мир ограничено существующими полями меты: контролирующая фракция клетки (карта),
/// спрос/запас/цена станции (экономика), новые категории новостей (СМИ) и публичные модификаторы
/// репутации/отношений для верхних слоёв. Отдельный <see cref="WorldWarSnapshot"/> не входит
/// в <see cref="WorldMetaSnapshot"/> и его digest.
/// </para>
/// </remarks>
public sealed partial class LivingUniverse
{
    private const int WarPriceBiasCapPermille = 600;
    private const int WarDemandBiasCapPermille = 900;
    private const int MilitaryOrderRewardCapCredits = 10_000_000;

    private readonly List<WarState> _wars = new();
    private readonly List<AllianceState> _alliances = new();
    private readonly List<RefugeeFlowState> _refugeeFlows = new();
    private readonly SortedDictionary<ulong, WarCaptureState> _warCaptures = new();
    private int _warNewsSequence;

    private ALifeWarsConfig WarConfig
        => Config.Wars ?? throw new InvalidOperationException("Слой войн выключен.");

    /// <summary>
    /// Возвращает войны в детерминированном порядке (по секунде начала, затем WarId).
    /// </summary>
    /// <param name="includeEnded">Включать ли завершённые войны.</param>
    public IReadOnlyList<WarSnapshot> GetWars(bool includeEnded = true)
    {
        if (!WarsEnabled)
        {
            return Array.Empty<WarSnapshot>();
        }

        var list = new List<WarSnapshot>(_wars.Count);
        foreach (WarState war in _wars)
        {
            if (includeEnded || war.IsActive)
            {
                list.Add(BuildWarSnapshot(war));
            }
        }

        list.Sort(static (left, right) =>
        {
            int start = left.StartSecond.CompareTo(right.StartSecond);
            return start != 0 ? start : left.WarId.CompareTo(right.WarId);
        });
        return list;
    }

    /// <summary>Возвращает активные союзы в порядке пары фракций.</summary>
    public IReadOnlyList<AllianceSnapshot> GetAlliances()
    {
        if (!WarsEnabled)
        {
            return Array.Empty<AllianceSnapshot>();
        }

        var list = new List<AllianceSnapshot>(_alliances.Count);
        foreach (AllianceState alliance in _alliances)
        {
            list.Add(new AllianceSnapshot(
                alliance.First,
                alliance.Second,
                alliance.SinceSecond,
                alliance.CohesionPermille));
        }

        list.Sort(static (left, right) =>
        {
            int first = left.First.CompareTo(right.First);
            return first != 0 ? first : left.Second.CompareTo(right.Second);
        });
        return list;
    }

    /// <summary>Возвращает потоки беженцев (включая завершённые) в порядке FlowId.</summary>
    public IReadOnlyList<RefugeeFlowSnapshot> GetRefugeeFlows()
    {
        if (!WarsEnabled)
        {
            return Array.Empty<RefugeeFlowSnapshot>();
        }

        var list = new List<RefugeeFlowSnapshot>(_refugeeFlows.Count);
        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            list.Add(new RefugeeFlowSnapshot(
                flow.FlowId,
                flow.From,
                flow.To,
                flow.Origin,
                flow.WarId,
                flow.StartSecond,
                flow.MovedPopulation,
                flow.Active));
        }

        list.Sort(static (left, right) => left.FlowId.CompareTo(right.FlowId));
        return list;
    }

    /// <summary>Возвращает активные блокады в порядке ключа системы, затем WarId.</summary>
    public IReadOnlyList<BlockadeSnapshot> GetBlockades()
    {
        if (!WarsEnabled)
        {
            return Array.Empty<BlockadeSnapshot>();
        }

        var list = new List<BlockadeSnapshot>();
        foreach (WarState war in _wars)
        {
            if (war.IsActive && war.BlockadeActive && war.FrontSystem.HasValue)
            {
                list.Add(new BlockadeSnapshot(
                    war.FrontSystem.Value,
                    war.Attacker,
                    war.Defender,
                    war.IntensityPermille,
                    war.BlockadeSinceSecond));
            }
        }

        list.Sort(static (left, right) =>
        {
            int system = left.System.CompareTo(right.System);
            return system != 0 ? system : left.Attacker.CompareTo(right.Attacker);
        });
        return list;
    }

    /// <summary>
    /// Возвращает военные заказы, производные от активных войн (только чтение, без мутации мира).
    /// </summary>
    /// <param name="maxCount">Максимум заказов (≤ 0 → пусто).</param>
    public IReadOnlyList<MilitaryOrder> GetMilitaryOrders(int maxCount = 16)
    {
        if (!WarsEnabled || maxCount <= 0)
        {
            return Array.Empty<MilitaryOrder>();
        }

        ALifeWarsConfig config = WarConfig;
        var orders = new List<MilitaryOrder>();
        foreach (WarState war in _wars)
        {
            if (!war.IsActive || !war.FrontSystem.HasValue)
            {
                continue;
            }

            for (int side = 0; side < 2; side++)
            {
                FactionType buyer = side == 0 ? war.Attacker : war.Defender;
                FactionType enemy = side == 0 ? war.Defender : war.Attacker;
                AddMilitaryOrders(orders, config, war, buyer, enemy, side);
            }
        }

        orders.Sort(static (left, right) =>
        {
            int reward = right.RewardCredits.CompareTo(left.RewardCredits);
            return reward != 0 ? reward : left.OrderId.CompareTo(right.OrderId);
        });
        if (orders.Count > maxCount)
        {
            orders.RemoveRange(maxCount, orders.Count - maxCount);
        }

        return orders;
    }

    /// <summary>Захватывает отдельный снимок слоя войн (не входит в meta-digest).</summary>
    /// <param name="maxOrders">Максимум военных заказов.</param>
    public WorldWarSnapshot CaptureWarSnapshot(int maxOrders = 16)
    {
        return new WorldWarSnapshot
        {
            ClockSeconds = Clock.Seconds,
            WorldSeed = WorldSeed,
            Enabled = WarsEnabled,
            Wars = ToArray(GetWars()),
            Alliances = ToArray(GetAlliances()),
            RefugeeFlows = ToArray(GetRefugeeFlows()),
            Blockades = ToArray(GetBlockades()),
            MilitaryOrders = ToArray(GetMilitaryOrders(maxOrders)),
        };
    }

    /// <summary>Идут ли две фракции войну прямо сейчас (симметрично).</summary>
    public bool AreAtWar(FactionType first, FactionType second)
        => WarsEnabled && FindActiveWar(first, second) != null;

    /// <summary>Заключён ли между фракциями союз (симметрично).</summary>
    public bool AreAllied(FactionType first, FactionType second)
        => WarsEnabled && FindAlliance(first, second) != null;

    /// <summary>Заблокирована ли фронтовая система прямо сейчас.</summary>
    public bool IsBlockaded(SystemKey key)
    {
        if (!WarsEnabled)
        {
            return false;
        }

        foreach (WarState war in _wars)
        {
            if (war.IsActive && war.BlockadeActive && war.FrontSystem.HasValue && war.FrontSystem.Value == key)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Модификатор отношений между фракциями от войн/союзов (для репутации и политики верхних слоёв).
    /// </summary>
    /// <returns>Отрицательное значение для войны, положительное для союза, 0 для нейтралитета.</returns>
    public int GetWarRelationModifier(FactionType first, FactionType second)
    {
        if (!WarsEnabled || first == second)
        {
            return 0;
        }

        ALifeWarsConfig config = WarConfig;
        if (FindActiveWar(first, second) != null)
        {
            return -config.WarRelationPressurePerStep * 10;
        }

        return FindAlliance(first, second) != null
            ? config.AllianceRelationPressurePerStep * 10
            : 0;
    }

    /// <summary>
    /// Модификатор репутации фракции с точки зрения внешнего наблюдателя (например, игрока).
    /// </summary>
    /// <remarks>Агрессоры получают штраф, обороняющиеся — небольшой бонус; значение клампится −1000..+1000.</remarks>
    public int GetFactionWarReputationModifier(FactionType faction)
    {
        if (!WarsEnabled)
        {
            return 0;
        }

        ALifeWarsConfig config = WarConfig;
        int modifier = 0;
        foreach (WarState war in _wars)
        {
            if (!war.IsActive)
            {
                continue;
            }

            if (war.Attacker == faction)
            {
                modifier -= config.AggressorReputationPenalty;
            }
            else if (war.Defender == faction)
            {
                modifier += config.DefenderReputationBonus;
            }
        }

        return EconomyModel.Clamp(modifier, FactionState.MinRelation, FactionState.MaxRelation);
    }

    /// <summary>
    /// Военная добавка к равновесному спросу товара на клетке, permille.
    /// </summary>
    /// <param name="key">Система.</param>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если товар вне каталога.</exception>
    public int GetWarDemandBiasPermille(SystemKey key, int commodityId)
    {
        ValidateCommodity(commodityId);
        if (!WarsEnabled || !_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            return 0;
        }

        ALifeWarsConfig config = WarConfig;
        int bias = 0;
        foreach (WarState war in _wars)
        {
            if (!war.IsActive)
            {
                continue;
            }

            bool front = war.FrontSystem.HasValue && war.FrontSystem.Value == key;
            bool belligerent = cell.ControllingFaction == war.Attacker || cell.ControllingFaction == war.Defender;
            if (front || belligerent)
            {
                bias += WarCommodityDemand(commodityId) * war.IntensityPermille / 1000;
            }

            if (front)
            {
                bias += WarCommodityDemand(commodityId) / 2;
            }
        }

        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            if (!flow.Active)
            {
                continue;
            }

            if (flow.To == key)
            {
                bias += RefugeeCommodityDemand(commodityId, config.RefugeeDemandBiasPermille);
            }
            else if (flow.From == key)
            {
                bias += RefugeeCommodityDemand(commodityId, config.RefugeeDemandBiasPermille) / 2;
            }
        }

        return EconomyModel.Clamp(bias, 0, WarDemandBiasCapPermille);
    }

    /// <summary>
    /// Военная/блокадная добавка к множителю цены товара на клетке, permille.
    /// </summary>
    /// <param name="key">Система.</param>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если товар вне каталога.</exception>
    public int GetWarPriceBiasPermille(SystemKey key, int commodityId)
    {
        ValidateCommodity(commodityId);
        if (!WarsEnabled || !_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            return 0;
        }

        ALifeWarsConfig config = WarConfig;
        int bias = 0;
        foreach (WarState war in _wars)
        {
            if (!war.IsActive)
            {
                continue;
            }

            bool front = war.FrontSystem.HasValue && war.FrontSystem.Value == key;
            bool belligerent = cell.ControllingFaction == war.Attacker || cell.ControllingFaction == war.Defender;
            if (front || belligerent)
            {
                bias += WarCommodityPrice(commodityId) * war.IntensityPermille / 1000;
            }

            if (front && war.BlockadeActive)
            {
                bias += config.BlockadePriceBiasPermille;
            }
        }

        return EconomyModel.Clamp(bias, 0, WarPriceBiasCapPermille);
    }

    /// <summary>Возвращает фракцию, захватившую систему по итогам войны, или <see langword="null"/>.</summary>
    public FactionType? GetWarController(SystemKey key)
        => WarsEnabled && _warCaptures.TryGetValue(key.Pack(), out WarCaptureState? capture)
            ? capture.Controller
            : null;

    private int GetWarRelationPressure(FactionType first, FactionType second)
    {
        if (FindActiveWar(first, second) != null)
        {
            return -WarConfig.WarRelationPressurePerStep;
        }

        return FindAlliance(first, second) != null
            ? WarConfig.AllianceRelationPressurePerStep
            : 0;
    }

    private void StepWars(long stepSecond)
    {
        if (!WarsEnabled)
        {
            return;
        }

        long epoch = stepSecond / Config.FactionStepSeconds;
        for (int i = 0; i < _wars.Count; i++)
        {
            if (_wars[i].IsActive)
            {
                StepWar(_wars[i], stepSecond, epoch);
            }
        }

        StepRefugeeFlows(stepSecond, epoch);
        StepAlliances(stepSecond, epoch);
        DeclareNewWars(stepSecond, epoch);
        foreach (WarState war in _wars)
        {
            if (war.IsActive)
            {
                UpdateBlockade(war, stepSecond);
            }
        }

        TrimWars();
        Metrics.WarSteps++;
    }

    private void StepWar(WarState war, long stepSecond, long epoch)
    {
        ALifeWarsConfig config = WarConfig;
        war.LastStepSecond = stepSecond;
        if (!war.FrontSystem.HasValue || war.FrontCaptured)
        {
            SelectFront(war, epoch);
        }

        int attackerPower = ComputeWarPower(war, war.Attacker, war.Defender, epoch, 0);
        int defenderPower = ComputeWarPower(war, war.Defender, war.Attacker, epoch, 1);
        int noise = ALifeSeeds.Signed(
            ALifeSeeds.For(RootSeed, ALifeDomain.War, war.WarId, epoch, ALifeSeeds.PurposeWarBattleNoise, 0),
            config.BattleNoise);
        int difference = attackerPower - defenderPower + noise;
        int points = Math.Clamp(
            (Math.Abs(difference) / config.BattleScoreDivisor) + 1,
            1,
            config.BattleScoreStep);
        if (difference >= 0)
        {
            war.AttackerScore += points;
        }
        else
        {
            war.DefenderScore += points;
        }

        war.Battles++;
        war.IntensityPermille = EconomyModel.Clamp(
            war.IntensityPermille + config.IntensityGainPerStep,
            0,
            FactionState.MaxScalar);
        AddWarWeariness(war.Attacker, config.WarWearinessPerStep);
        AddWarWeariness(war.Defender, config.WarWearinessPerStep);
        Metrics.Battles++;

        if (war.FrontSystem.HasValue && !war.FrontCaptured)
        {
            int lead = war.AttackerScore - war.DefenderScore;
            FactionType? winner = lead >= config.FrontCaptureLead
                ? war.Attacker
                : (lead <= -config.FrontCaptureLead ? war.Defender : null);
            if (winner.HasValue)
            {
                CaptureFront(war, winner.Value, stepSecond);
            }
        }

        int finalLead = war.AttackerScore - war.DefenderScore;
        if (finalLead >= config.WarVictoryScore)
        {
            EndWar(war, WarOutcome.AttackerVictory, stepSecond);
            return;
        }

        if (finalLead <= -config.WarVictoryScore)
        {
            EndWar(war, WarOutcome.DefenderVictory, stepSecond);
            return;
        }

        bool weary = _factions[(int)war.Attacker].WarWearinessPermille >= config.PeaceWearinessPermille
            && _factions[(int)war.Defender].WarWearinessPermille >= config.PeaceWearinessPermille;
        long duration = stepSecond - war.StartSecond;
        if (weary || duration >= config.MaxWarDurationSeconds)
        {
            WarOutcome outcome = finalLead >= config.WarDecisiveScore
                ? WarOutcome.AttackerVictory
                : (finalLead <= -config.WarDecisiveScore ? WarOutcome.DefenderVictory : WarOutcome.WhitePeace);
            EndWar(war, outcome, stepSecond);
        }
    }

    private int ComputeWarPower(WarState war, FactionType faction, FactionType enemy, long epoch, int index)
    {
        ALifeWarsConfig config = WarConfig;
        FactionState state = _factions[(int)faction];
        long power = state.MilitaryStrength
            + (state.StabilityPermille / 4)
            + (state.Treasury / 20_000);
        if (HasAlliedSupport(faction, enemy))
        {
            power += config.AllianceSupportPower;
        }

        power += ALifeSeeds.Signed(
            ALifeSeeds.For(RootSeed, ALifeDomain.War, war.WarId, epoch, ALifeSeeds.PurposeWarPower, index),
            config.BattleNoise);
        return (int)Math.Clamp(power, 0, 4000);
    }

    private bool HasAlliedSupport(FactionType faction, FactionType enemy)
    {
        foreach (AllianceState alliance in _alliances)
        {
            FactionType partner;
            if (alliance.First == faction)
            {
                partner = alliance.Second;
            }
            else if (alliance.Second == faction)
            {
                partner = alliance.First;
            }
            else
            {
                continue;
            }

            if (FindActiveWar(partner, enemy) != null)
            {
                return true;
            }
        }

        return false;
    }

    private void AddWarWeariness(FactionType faction, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        FactionState state = _factions[(int)faction];
        state.WarWearinessPermille = EconomyModel.Clamp(
            state.WarWearinessPermille + amount,
            0,
            FactionState.MaxScalar);
    }

    private void SelectFront(WarState war, long epoch)
    {
        var candidates = new List<SystemKey>();
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            SystemCellState cell = pair.Value;
            if (!cell.HasStation)
            {
                continue;
            }

            if (cell.ControllingFaction != war.Attacker && cell.ControllingFaction != war.Defender)
            {
                continue;
            }

            // Одна и та же война не штурмует уже взятый ею фронт повторно,
            // но другие войны могут оспорить систему — карта остаётся живой.
            if (_warCaptures.TryGetValue(pair.Key, out WarCaptureState? capture)
                && capture.WarId == war.WarId)
            {
                continue;
            }

            candidates.Add(cell.Key);
        }

        if (candidates.Count == 0)
        {
            war.FrontSystem = null;
            return;
        }

        ulong hash = ALifeSeeds.For(
            RootSeed,
            ALifeDomain.War,
            war.WarId,
            epoch,
            ALifeSeeds.PurposeWarFront,
            0);
        war.FrontSystem = candidates[ALifeSeeds.Range(hash, 0, candidates.Count)];
        war.FrontCaptured = false;
    }

    private void CaptureFront(WarState war, FactionType winner, long stepSecond)
    {
        if (!war.FrontSystem.HasValue)
        {
            return;
        }

        SystemKey key = war.FrontSystem.Value;
        war.FrontSystem = null;
        war.FrontCaptured = true;
        _warCaptures[key.Pack()] = new WarCaptureState
        {
            Key = key,
            Controller = winner,
            WarId = war.WarId,
            Second = stepSecond,
        };
        if (_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            cell.ControllingFaction = winner;
        }

        if (winner == war.Attacker)
        {
            war.CapturesAttacker++;
        }
        else
        {
            war.CapturesDefender++;
        }

        FactionType loser = winner == war.Attacker ? war.Defender : war.Attacker;
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"Фронт: {LivingStationLabels.FactionName(winner)} берёт систему {SystemNameOf(key)} у {LivingStationLabels.FactionName(loser)}.");
        AddWarNews(NewsCategory.War, "front-captured", key, text, WarConfig.WarNewsImportance, stepSecond, war);
    }

    private void EndWar(WarState war, WarOutcome outcome, long stepSecond)
    {
        ALifeWarsConfig config = WarConfig;
        war.Outcome = outcome;
        war.EndedSecond = stepSecond;
        war.BlockadeActive = false;
        DeactivateRefugeeFlows(war.WarId, stepSecond);
        SystemKey anchor = war.FrontSystem ?? GetFactionAnchor(war.Attacker);
        string text = outcome switch
        {
            WarOutcome.AttackerVictory => string.Create(
                CultureInfo.InvariantCulture,
                $"Мир: {LivingStationLabels.FactionName(war.Attacker)} побеждает в войне против {LivingStationLabels.FactionName(war.Defender)}."),
            WarOutcome.DefenderVictory => string.Create(
                CultureInfo.InvariantCulture,
                $"Мир: {LivingStationLabels.FactionName(war.Defender)} отстоял независимость в войне с {LivingStationLabels.FactionName(war.Attacker)}."),
            _ => string.Create(
                CultureInfo.InvariantCulture,
                $"Перемирие: {LivingStationLabels.FactionName(war.Attacker)} и {LivingStationLabels.FactionName(war.Defender)} прекращают войну без аннексий."),
        };
        AddWarNews(NewsCategory.War, "war-end", anchor, text, config.PeaceNewsImportance, stepSecond, war);
        Metrics.WarsEnded++;
    }

    private void StepAlliances(long stepSecond, long epoch)
    {
        ALifeWarsConfig config = WarConfig;
        for (int i = _alliances.Count - 1; i >= 0; i--)
        {
            AllianceState alliance = _alliances[i];
            int relation = _factions[(int)alliance.First].Relations[(int)alliance.Second];
            if (FindActiveWar(alliance.First, alliance.Second) != null || relation < config.AllianceBreakRelation)
            {
                _alliances.RemoveAt(i);
                SystemKey anchor = GetFactionAnchor(alliance.First);
                string text = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Союз {LivingStationLabels.FactionName(alliance.First)} и {LivingStationLabels.FactionName(alliance.Second)} распался.");
                AddWarNews(NewsCategory.Diplomacy, "alliance-end", anchor, text, config.PeaceNewsImportance - 150, stepSecond, null);
                continue;
            }

            alliance.CohesionPermille = EconomyModel.StepToward(alliance.CohesionPermille, 1000, 1, 16);
        }

        int count = FactionState.FactionCount;
        for (int i = 0; i < count; i++)
        {
            for (int j = i + 1; j < count; j++)
            {
                if (_alliances.Count >= config.MaxAlliances)
                {
                    break;
                }

                FactionType first = (FactionType)i;
                FactionType second = (FactionType)j;
                if (FindActiveWar(first, second) != null || FindAlliance(first, second) != null)
                {
                    continue;
                }

                int relation = _factions[i].Relations[j];
                if (relation < config.AllianceRelation)
                {
                    continue;
                }

                ulong rollHash = ALifeSeeds.For(
                    RootSeed,
                    ALifeDomain.War,
                    PairKey(first, second),
                    epoch,
                    ALifeSeeds.PurposeWarAllianceRoll,
                    0);
                if (ALifeSeeds.Permille(rollHash) >= config.AllianceChancePermille)
                {
                    continue;
                }

                _alliances.Add(new AllianceState
                {
                    First = first,
                    Second = second,
                    SinceSecond = stepSecond,
                    CohesionPermille = 700,
                });
                SystemKey anchor = GetFactionAnchor(first);
                string text = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Союз: {LivingStationLabels.FactionName(first)} и {LivingStationLabels.FactionName(second)} подписывают договор о взаимопомощи.");
                AddWarNews(NewsCategory.Diplomacy, "alliance-start", anchor, text, config.PeaceNewsImportance - 100, stepSecond, null);
            }
        }
    }

    private void DeclareNewWars(long stepSecond, long epoch)
    {
        ALifeWarsConfig config = WarConfig;
        int active = CountActiveWars();
        int count = FactionState.FactionCount;
        for (int i = 0; i < count; i++)
        {
            for (int j = i + 1; j < count; j++)
            {
                if (active >= config.MaxActiveWars)
                {
                    return;
                }

                FactionType first = (FactionType)i;
                FactionType second = (FactionType)j;
                if (FindActiveWar(first, second) != null
                    || FindAlliance(first, second) != null
                    || HasRecentWar(first, second, stepSecond, config.WarCooldownSeconds))
                {
                    continue;
                }

                int relation = _factions[i].Relations[j];
                if (relation > config.WarDeclarationRelation)
                {
                    continue;
                }

                int aggression = Math.Max(_factions[i].AggressionPermille, _factions[j].AggressionPermille);
                if (aggression < config.WarDeclarationAggression)
                {
                    continue;
                }

                int military = Math.Max(_factions[i].MilitaryStrength, _factions[j].MilitaryStrength);
                if (military < config.MinMilitaryForWar)
                {
                    continue;
                }

                ulong rollHash = ALifeSeeds.For(
                    RootSeed,
                    ALifeDomain.War,
                    PairKey(first, second),
                    epoch,
                    ALifeSeeds.PurposeWarDeclareRoll,
                    0);
                if (ALifeSeeds.Permille(rollHash) >= config.WarChancePermille)
                {
                    continue;
                }

                DeclareWar(first, second, stepSecond, epoch, rollHash);
                active++;
            }
        }
    }

    private void DeclareWar(FactionType first, FactionType second, long stepSecond, long epoch, ulong rollHash)
    {
        ALifeWarsConfig config = WarConfig;
        bool firstAttacks = _factions[(int)first].AggressionPermille > _factions[(int)second].AggressionPermille;
        if (_factions[(int)first].AggressionPermille == _factions[(int)second].AggressionPermille)
        {
            firstAttacks = (rollHash & 1UL) == 0UL;
        }

        FactionType attacker = firstAttacks ? first : second;
        FactionType defender = firstAttacks ? second : first;
        ulong warId = ALifeSeeds.For(
            RootSeed,
            ALifeDomain.War,
            PairKey(first, second),
            stepSecond,
            ALifeSeeds.PurposeWarId,
            0);
        var war = new WarState
        {
            WarId = warId,
            Attacker = attacker,
            Defender = defender,
            StartSecond = stepSecond,
            LastStepSecond = stepSecond,
            Outcome = WarOutcome.Ongoing,
            IntensityPermille = ALifeSeeds.Range(
                ALifeSeeds.For(RootSeed, ALifeDomain.War, warId, epoch, ALifeSeeds.PurposeWarId, 1),
                config.IntensityStartMin,
                config.IntensityStartMax + 1),
        };
        _wars.Add(war);
        SelectFront(war, epoch);

        SystemKey anchor = war.FrontSystem ?? GetFactionAnchor(attacker);
        string text = war.FrontSystem.HasValue
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Война: {LivingStationLabels.FactionName(attacker)} объявляет войну {LivingStationLabels.FactionName(defender)}. Фронт — {SystemNameOf(war.FrontSystem.Value)}.")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Война: {LivingStationLabels.FactionName(attacker)} объявляет войну {LivingStationLabels.FactionName(defender)}.");
        AddWarNews(NewsCategory.War, "war-start", anchor, text, config.WarNewsImportance, stepSecond, war);
        Metrics.WarsDeclared++;
    }

    private void UpdateBlockade(WarState war, long stepSecond)
    {
        ALifeWarsConfig config = WarConfig;
        bool shouldBlockade = war.FrontSystem.HasValue
            && war.IntensityPermille >= config.BlockadeIntensityThreshold;
        if (shouldBlockade && !war.BlockadeActive)
        {
            war.BlockadeActive = true;
            war.BlockadeSinceSecond = stepSecond;
            SystemKey key = war.FrontSystem!.Value;
            string text = string.Create(
                CultureInfo.InvariantCulture,
                $"Блокада: {LivingStationLabels.FactionName(war.Attacker)} перекрывает поставки в системе {SystemNameOf(key)}.");
            AddWarNews(NewsCategory.War, "blockade-start", key, text, config.BlockadeNewsImportance, stepSecond, war);
            Metrics.BlockadesStarted++;
        }
        else if (!shouldBlockade && war.BlockadeActive)
        {
            war.BlockadeActive = false;
            SystemKey key = war.FrontSystem ?? GetFactionAnchor(war.Defender);
            string text = string.Create(
                CultureInfo.InvariantCulture,
                $"Блокада системы {SystemNameOf(key)} снята.");
            AddWarNews(NewsCategory.War, "blockade-end", key, text, config.BlockadeNewsImportance - 150, stepSecond, war);
        }
    }

    private void StepRefugeeFlows(long stepSecond, long epoch)
    {
        ALifeWarsConfig config = WarConfig;
        for (int i = 0; i < _refugeeFlows.Count; i++)
        {
            RefugeeFlowState flow = _refugeeFlows[i];
            if (!flow.Active)
            {
                continue;
            }

            // Перемещение населения выполняется в социальном шаге клетки по интервалам
            // (ApplyRefugeeImpact), чтобы результат не зависел от разбиения Advance на вызовы.
            if (!_cells.ContainsKey(flow.From.Pack()) || !_cells.ContainsKey(flow.To.Pack()))
            {
                DeactivateRefugeeFlow(flow, stepSecond);
                continue;
            }

            WarState? war = FindWarById(flow.WarId);
            if (war == null || !war.IsActive)
            {
                DeactivateRefugeeFlow(flow, stepSecond);
            }
        }

        foreach (WarState war in _wars)
        {
            if (!war.IsActive || !war.FrontSystem.HasValue)
            {
                continue;
            }

            if (CountActiveFlows() >= config.MaxRefugeeFlows)
            {
                break;
            }

            if (HasActiveFlowForWar(war.WarId))
            {
                continue;
            }

            TryCreateRefugeeFlow(war, stepSecond, epoch);
        }
    }

    private void TryCreateRefugeeFlow(WarState war, long stepSecond, long epoch)
    {
        if (!war.FrontSystem.HasValue)
        {
            return;
        }

        SystemKey from = war.FrontSystem.Value;
        if (!_cells.ContainsKey(from.Pack()))
        {
            return;
        }

        var candidates = new List<SystemKey>();
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            SystemCellState cell = pair.Value;
            if (!cell.HasStation || cell.Key == from)
            {
                continue;
            }

            if (cell.ControllingFaction == war.Attacker || cell.ControllingFaction == war.Defender)
            {
                continue;
            }

            candidates.Add(cell.Key);
        }

        if (candidates.Count == 0)
        {
            foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
            {
                if (pair.Value.HasStation && pair.Value.Key != from)
                {
                    candidates.Add(pair.Value.Key);
                }
            }
        }

        if (candidates.Count == 0)
        {
            return;
        }

        ulong targetHash = ALifeSeeds.For(
            RootSeed,
            ALifeDomain.Refugee,
            war.WarId,
            epoch,
            ALifeSeeds.PurposeRefugeeTarget,
            0);
        int index = ALifeSeeds.Range(targetHash, 0, candidates.Count);
        SystemKey to = candidates[index];
        ulong flowId = ALifeSeeds.For(
            RootSeed,
            ALifeDomain.Refugee,
            war.WarId,
            stepSecond,
            ALifeSeeds.PurposeRefugeeFlowId,
            0);
        _refugeeFlows.Add(new RefugeeFlowState
        {
            FlowId = flowId,
            From = from,
            To = to,
            Origin = war.Defender,
            WarId = war.WarId,
            StartSecond = stepSecond,
            Active = true,
        });

        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"Беженцы: из системы {SystemNameOf(from)} бегут в {SystemNameOf(to)} — война {LivingStationLabels.FactionName(war.Attacker)} и {LivingStationLabels.FactionName(war.Defender)}.");
        AddWarNews(NewsCategory.Refugee, "refugee-start", from, text, WarConfig.RefugeeNewsImportance, stepSecond, war);
    }

    private void ApplyRefugeeImpact(SystemCellState cell, long previousSecond, long currentSecond)
    {
        if (currentSecond <= previousSecond)
        {
            return;
        }

        ALifeWarsConfig config = WarConfig;
        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            if (flow.From != cell.Key && flow.To != cell.Key)
            {
                continue;
            }

            int movements = CountRefugeeMovements(flow, previousSecond, currentSecond);
            if (movements <= 0)
            {
                continue;
            }

            int amount = movements * config.RefugeePerStep;
            if (flow.From == cell.Key)
            {
                cell.Population = Math.Max(Config.MinPopulation, cell.Population - amount);
                cell.HappinessPermille = EconomyModel.Clamp(
                    cell.HappinessPermille - config.RefugeeHappinessPenalty,
                    50,
                    FactionState.MaxScalar);
            }

            if (flow.To == cell.Key)
            {
                long target = (long)cell.Population + amount;
                cell.Population = target > Config.MaxPopulation ? Config.MaxPopulation : (int)target;
                cell.HappinessPermille = EconomyModel.Clamp(
                    cell.HappinessPermille - (config.RefugeeHappinessPenalty / 2),
                    50,
                    FactionState.MaxScalar);
                flow.MovedPopulation += amount;
                WarState? war = FindWarById(flow.WarId);
                if (war != null)
                {
                    war.RefugeesMoved += amount;
                }

                Metrics.RefugeesMoved += amount;
            }
        }
    }

    private int CountRefugeeMovements(RefugeeFlowState flow, long previousSecond, long currentSecond)
    {
        long step = Config.FactionStepSeconds;
        if (step <= 0)
        {
            return 0;
        }

        long limit = flow.EndSecond > 0
            ? Math.Min(currentSecond, flow.EndSecond - 1)
            : currentSecond;
        long from = Math.Max(flow.StartSecond + step, previousSecond + 1);
        if (limit < from)
        {
            return 0;
        }

        long firstIndex = ((from - flow.StartSecond) + step - 1) / step;
        long lastIndex = (limit - flow.StartSecond) / step;
        if (lastIndex < firstIndex)
        {
            return 0;
        }

        long count = lastIndex - firstIndex + 1;
        return count > int.MaxValue ? int.MaxValue : (int)count;
    }

    private void DeactivateRefugeeFlows(ulong warId, long stepSecond)
    {
        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            if (flow.Active && flow.WarId == warId)
            {
                DeactivateRefugeeFlow(flow, stepSecond);
            }
        }
    }

    private void DeactivateRefugeeFlow(RefugeeFlowState flow, long stepSecond)
    {
        if (!flow.Active)
        {
            return;
        }

        flow.Active = false;
        flow.EndSecond = stepSecond;
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"Поток беженцев из {SystemNameOf(flow.From)} в {SystemNameOf(flow.To)} иссяк.");
        AddWarNews(NewsCategory.Refugee, "refugee-end", flow.From, text, WarConfig.RefugeeNewsImportance - 100, stepSecond, null);
    }

    private void TrimWars()
    {
        ALifeWarsConfig config = WarConfig;
        while (CountEndedWars() > config.MaxWarHistory)
        {
            int victim = -1;
            for (int i = 0; i < _wars.Count; i++)
            {
                WarState war = _wars[i];
                if (war.IsActive)
                {
                    continue;
                }

                if (victim < 0
                    || war.EndedSecond < _wars[victim].EndedSecond
                    || (war.EndedSecond == _wars[victim].EndedSecond && war.WarId < _wars[victim].WarId))
                {
                    victim = i;
                }
            }

            if (victim < 0)
            {
                return;
            }

            _wars.RemoveAt(victim);
        }
    }

    private void AddMilitaryOrders(
        List<MilitaryOrder> orders,
        ALifeWarsConfig config,
        WarState war,
        FactionType buyer,
        FactionType enemy,
        int side)
    {
        if (!war.FrontSystem.HasValue)
        {
            return;
        }

        SystemKey destination = war.FrontSystem.Value;
        int volume = config.MilitaryOrderBaseVolume
            + (config.MilitaryOrderVolumePerIntensity * war.IntensityPermille / 1000);
        int[] commodities = { 10, 0, 9 };
        foreach (int commodityId in commodities)
        {
            Commodity commodity = CommodityCatalog.GetById(commodityId);
            long reward = (long)commodity.BasePrice
                * volume
                * config.MilitaryOrderRewardMarginPermille
                / 1000;
            int rewardCredits = (int)Math.Clamp(reward, 1, MilitaryOrderRewardCapCredits);
            ulong orderId = ALifeSeeds.For(
                RootSeed,
                ALifeDomain.War,
                war.WarId,
                side,
                ALifeSeeds.PurposeMilitaryOrderId,
                commodityId);
            long created = war.LastStepSecond;
            long expires = created > long.MaxValue - config.MilitaryOrderLifetimeSeconds
                ? long.MaxValue
                : created + config.MilitaryOrderLifetimeSeconds;
            orders.Add(new MilitaryOrder(
                orderId,
                buyer,
                enemy,
                destination,
                commodityId,
                commodity.Name,
                volume,
                rewardCredits,
                created,
                expires,
                war.BlockadeActive));
        }
    }

    private WarSnapshot BuildWarSnapshot(WarState war)
    {
        var captured = new List<SystemKey>();
        foreach (KeyValuePair<ulong, WarCaptureState> pair in _warCaptures)
        {
            if (pair.Value.WarId == war.WarId)
            {
                captured.Add(pair.Value.Key);
            }
        }

        captured.Sort();
        return new WarSnapshot(
            war.WarId,
            war.Attacker,
            war.Defender,
            war.StartSecond,
            war.Outcome,
            war.EndedSecond,
            war.AttackerScore,
            war.DefenderScore,
            war.IntensityPermille,
            war.Battles,
            war.FrontSystem,
            war.BlockadeActive,
            captured.ToArray(),
            war.RefugeesMoved);
    }

    private void AddWarNews(
        NewsCategory category,
        string code,
        SystemKey source,
        string text,
        int importance,
        long second,
        WarState? war)
    {
        _warNewsSequence++;
        ulong newsId = ALifeSeeds.For(
            RootSeed,
            ALifeDomain.News,
            source.Pack(),
            second,
            ALifeSeeds.PurposeWarNews,
            _warNewsSequence);
        if (war != null)
        {
            war.NewsCount++;
        }

        long expire = second + (NewsLifetimeDays * Config.EconomyDaySeconds);
        _news.Add(new WorldNewsItem(newsId, second, category, code, source, text, importance, expire));
        TrimNews();
        Metrics.NewsGenerated++;
    }

    private WarState? FindActiveWar(FactionType first, FactionType second)
    {
        if (first == second)
        {
            return null;
        }

        foreach (WarState war in _wars)
        {
            if (!war.IsActive)
            {
                continue;
            }

            if ((war.Attacker == first && war.Defender == second)
                || (war.Attacker == second && war.Defender == first))
            {
                return war;
            }
        }

        return null;
    }

    private WarState? FindWarById(ulong warId)
    {
        foreach (WarState war in _wars)
        {
            if (war.WarId == warId)
            {
                return war;
            }
        }

        return null;
    }

    private AllianceState? FindAlliance(FactionType first, FactionType second)
    {
        if (first == second)
        {
            return null;
        }

        foreach (AllianceState alliance in _alliances)
        {
            if ((alliance.First == first && alliance.Second == second)
                || (alliance.First == second && alliance.Second == first))
            {
                return alliance;
            }
        }

        return null;
    }

    private int CountActiveWars()
    {
        int count = 0;
        foreach (WarState war in _wars)
        {
            if (war.IsActive)
            {
                count++;
            }
        }

        return count;
    }

    private int CountEndedWars()
    {
        int count = 0;
        foreach (WarState war in _wars)
        {
            if (!war.IsActive)
            {
                count++;
            }
        }

        return count;
    }

    private int CountActiveFlows()
    {
        int count = 0;
        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            if (flow.Active)
            {
                count++;
            }
        }

        return count;
    }

    private bool HasActiveFlowForWar(ulong warId)
    {
        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            if (flow.Active && flow.WarId == warId)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasRecentWar(FactionType first, FactionType second, long stepSecond, long cooldown)
    {
        foreach (WarState war in _wars)
        {
            if (war.IsActive)
            {
                continue;
            }

            bool samePair = (war.Attacker == first && war.Defender == second)
                || (war.Attacker == second && war.Defender == first);
            if (samePair && stepSecond - war.EndedSecond < cooldown)
            {
                return true;
            }
        }

        return false;
    }

    private static ulong PairKey(FactionType first, FactionType second)
    {
        int left = Math.Min((int)first, (int)second);
        int right = Math.Max((int)first, (int)second);
        return ((ulong)(uint)left << 32) | (uint)right;
    }

    private static int WarCommodityDemand(int commodityId) => commodityId switch
    {
        10 => 300, // Оружие
        9 => 200,  // Сплавы
        8 => 150,  // Механизмы
        0 => 180,  // Продовольствие
        1 => 120,  // Текстиль
        _ => 0,
    };

    private static int WarCommodityPrice(int commodityId) => commodityId switch
    {
        10 => 250,
        9 => 160,
        8 => 120,
        0 => 120,
        1 => 100,
        _ => 0,
    };

    private static int RefugeeCommodityDemand(int commodityId, int baseBias) => commodityId switch
    {
        0 => baseBias,
        1 => baseBias * 3 / 4,
        4 => baseBias / 2,
        _ => 0,
    };

    private static void ValidateCommodity(int commodityId)
    {
        if (commodityId < 0 || commodityId >= CommodityCatalog.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(commodityId), commodityId, "Нет товара с таким id.");
        }
    }

    private static T[] ToArray<T>(IReadOnlyList<T> source)
    {
        var result = new T[source.Count];
        for (int i = 0; i < source.Count; i++)
        {
            result[i] = source[i];
        }

        return result;
    }

    private SystemKey GetFactionAnchor(FactionType faction)
    {
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            if (pair.Value.ControllingFaction == faction)
            {
                return pair.Value.Key;
            }
        }

        return new SystemKey(0, 0);
    }

    private string SystemNameOf(SystemKey key)
    {
        if (_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            return cell.SystemName;
        }

        try
        {
            return ALifeSystemStatics.Describe(WorldSeed, key).Name;
        }
        catch (ArgumentOutOfRangeException)
        {
            return key.ToString();
        }
    }

    private bool TryBuildWarHeadline(SystemKey key, out string headline)
    {
        headline = string.Empty;
        if (!WarsEnabled)
        {
            return false;
        }

        string name = SystemNameOf(key);
        foreach (WarState war in _wars)
        {
            if (!war.IsActive)
            {
                continue;
            }

            bool front = war.FrontSystem.HasValue && war.FrontSystem.Value == key;
            if (front && war.BlockadeActive)
            {
                headline = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Блокада: {name} под ударом — поставки перекрыты, цены растут.");
                return true;
            }

            if (front)
            {
                headline = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Фронт: {LivingStationLabels.FactionName(war.Attacker)} и {LivingStationLabels.FactionName(war.Defender)} сражаются за систему {name}.");
                return true;
            }
        }

        foreach (WarState war in _wars)
        {
            if (!war.IsActive || !_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
            {
                continue;
            }

            if (cell.ControllingFaction == war.Attacker || cell.ControllingFaction == war.Defender)
            {
                headline = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Война: {LivingStationLabels.FactionName(cell.ControllingFaction)} участвует в конфликте; рынок нервничает.");
                return true;
            }
        }

        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            if (flow.Active && flow.To == key)
            {
                headline = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Убежище: в систему {name} прибывают беженцы, спрос на еду и ткани растёт.");
                return true;
            }
        }

        return false;
    }

    private ALifeSaveState.WarsSaveData CaptureWarsSave()
    {
        var save = new ALifeSaveState.WarsSaveData
        {
            NewsSequence = _warNewsSequence,
        };
        foreach (WarState war in _wars)
        {
            save.Wars.Add(new ALifeSaveState.WarSaveData
            {
                WarId = war.WarId,
                Attacker = war.Attacker,
                Defender = war.Defender,
                StartSecond = war.StartSecond,
                LastStepSecond = war.LastStepSecond,
                Outcome = war.Outcome,
                EndedSecond = war.EndedSecond,
                AttackerScore = war.AttackerScore,
                DefenderScore = war.DefenderScore,
                IntensityPermille = war.IntensityPermille,
                Battles = war.Battles,
                HasFront = war.FrontSystem.HasValue,
                FrontGalaxyIndex = war.FrontSystem?.GalaxyIndex ?? 0,
                FrontSystemIndex = war.FrontSystem?.SystemIndex ?? 0,
                FrontCaptured = war.FrontCaptured,
                BlockadeActive = war.BlockadeActive,
                BlockadeSinceSecond = war.BlockadeSinceSecond,
                CapturesAttacker = war.CapturesAttacker,
                CapturesDefender = war.CapturesDefender,
                RefugeesMoved = war.RefugeesMoved,
                NewsCount = war.NewsCount,
            });
        }

        foreach (AllianceState alliance in _alliances)
        {
            save.Alliances.Add(new ALifeSaveState.AllianceSaveData
            {
                First = alliance.First,
                Second = alliance.Second,
                SinceSecond = alliance.SinceSecond,
                CohesionPermille = alliance.CohesionPermille,
            });
        }

        foreach (RefugeeFlowState flow in _refugeeFlows)
        {
            save.RefugeeFlows.Add(new ALifeSaveState.RefugeeFlowSaveData
            {
                FlowId = flow.FlowId,
                FromGalaxyIndex = flow.From.GalaxyIndex,
                FromSystemIndex = flow.From.SystemIndex,
                ToGalaxyIndex = flow.To.GalaxyIndex,
                ToSystemIndex = flow.To.SystemIndex,
                Origin = flow.Origin,
                WarId = flow.WarId,
                StartSecond = flow.StartSecond,
                EndSecond = flow.EndSecond,
                MovedPopulation = flow.MovedPopulation,
                Active = flow.Active,
            });
        }

        foreach (KeyValuePair<ulong, WarCaptureState> pair in _warCaptures)
        {
            save.Captures.Add(new ALifeSaveState.WarCaptureSaveData
            {
                GalaxyIndex = pair.Value.Key.GalaxyIndex,
                SystemIndex = pair.Value.Key.SystemIndex,
                Controller = pair.Value.Controller,
                WarId = pair.Value.WarId,
                Second = pair.Value.Second,
            });
        }

        return save;
    }

    private void RestoreWarsState(ALifeSaveState.WarsSaveData? data)
    {
        if (!WarsEnabled || data == null)
        {
            return;
        }

        _wars.Clear();
        _alliances.Clear();
        _refugeeFlows.Clear();
        _warCaptures.Clear();
        _warNewsSequence = Math.Max(0, data.NewsSequence);

        if (data.Wars == null || data.Alliances == null || data.RefugeeFlows == null || data.Captures == null)
        {
            throw new System.IO.InvalidDataException("Некорректное сохранение слоя войн A-Life.");
        }

        var warIds = new HashSet<ulong>();
        foreach (ALifeSaveState.WarSaveData warData in data.Wars)
        {
            if (warData == null)
            {
                throw new System.IO.InvalidDataException("Пустая запись войны в сохранении A-Life.");
            }

            if (!Enum.IsDefined(typeof(FactionType), warData.Attacker)
                || !Enum.IsDefined(typeof(FactionType), warData.Defender)
                || !Enum.IsDefined(typeof(WarOutcome), warData.Outcome)
                || warData.Attacker == warData.Defender)
            {
                throw new System.IO.InvalidDataException("Некорректная фракция/исход войны в сохранении A-Life.");
            }

            if (!warIds.Add(warData.WarId))
            {
                throw new System.IO.InvalidDataException("Дубликат войны в сохранении A-Life.");
            }

            if (warData.StartSecond < 0 || warData.LastStepSecond < 0 || warData.EndedSecond < 0)
            {
                throw new System.IO.InvalidDataException("Отрицательное время войны в сохранении A-Life.");
            }

            SystemKey? front = warData.HasFront
                ? new SystemKey(warData.FrontGalaxyIndex, warData.FrontSystemIndex)
                : null;
            if (front.HasValue && (front.Value.GalaxyIndex < 0 || front.Value.SystemIndex < 0))
            {
                throw new System.IO.InvalidDataException("Некорректный фронт войны в сохранении A-Life.");
            }

            _wars.Add(new WarState
            {
                WarId = warData.WarId,
                Attacker = warData.Attacker,
                Defender = warData.Defender,
                StartSecond = warData.StartSecond,
                LastStepSecond = warData.LastStepSecond,
                Outcome = warData.Outcome,
                EndedSecond = warData.EndedSecond,
                AttackerScore = Math.Max(0, warData.AttackerScore),
                DefenderScore = Math.Max(0, warData.DefenderScore),
                IntensityPermille = EconomyModel.Clamp(warData.IntensityPermille, 0, FactionState.MaxScalar),
                Battles = Math.Max(0, warData.Battles),
                FrontSystem = front,
                FrontCaptured = warData.FrontCaptured,
                BlockadeActive = warData.BlockadeActive,
                BlockadeSinceSecond = Math.Max(0, warData.BlockadeSinceSecond),
                CapturesAttacker = Math.Max(0, warData.CapturesAttacker),
                CapturesDefender = Math.Max(0, warData.CapturesDefender),
                RefugeesMoved = Math.Max(0, warData.RefugeesMoved),
                NewsCount = Math.Max(0, warData.NewsCount),
            });
        }

        var alliancePairs = new HashSet<ulong>();
        foreach (ALifeSaveState.AllianceSaveData allianceData in data.Alliances)
        {
            if (allianceData == null
                || !Enum.IsDefined(typeof(FactionType), allianceData.First)
                || !Enum.IsDefined(typeof(FactionType), allianceData.Second)
                || allianceData.First == allianceData.Second)
            {
                throw new System.IO.InvalidDataException("Некорректный союз в сохранении A-Life.");
            }

            ulong pair = PairKey(allianceData.First, allianceData.Second);
            if (!alliancePairs.Add(pair))
            {
                throw new System.IO.InvalidDataException("Дубликат союза в сохранении A-Life.");
            }

            _alliances.Add(new AllianceState
            {
                First = allianceData.First,
                Second = allianceData.Second,
                SinceSecond = Math.Max(0, allianceData.SinceSecond),
                CohesionPermille = EconomyModel.Clamp(allianceData.CohesionPermille, 0, FactionState.MaxScalar),
            });
        }

        var flowIds = new HashSet<ulong>();
        foreach (ALifeSaveState.RefugeeFlowSaveData flowData in data.RefugeeFlows)
        {
            if (flowData == null
                || flowData.FromGalaxyIndex < 0
                || flowData.FromSystemIndex < 0
                || flowData.ToGalaxyIndex < 0
                || flowData.ToSystemIndex < 0
                || !Enum.IsDefined(typeof(FactionType), flowData.Origin))
            {
                throw new System.IO.InvalidDataException("Некорректный поток беженцев в сохранении A-Life.");
            }

            if (!flowIds.Add(flowData.FlowId))
            {
                throw new System.IO.InvalidDataException("Дубликат потока беженцев в сохранении A-Life.");
            }

            if (flowData.WarId != 0 && FindWarById(flowData.WarId) == null)
            {
                throw new System.IO.InvalidDataException("Поток беженцев ссылается на неизвестную войну.");
            }

            _refugeeFlows.Add(new RefugeeFlowState
            {
                FlowId = flowData.FlowId,
                From = new SystemKey(flowData.FromGalaxyIndex, flowData.FromSystemIndex),
                To = new SystemKey(flowData.ToGalaxyIndex, flowData.ToSystemIndex),
                Origin = flowData.Origin,
                WarId = flowData.WarId,
                StartSecond = Math.Max(0, flowData.StartSecond),
                EndSecond = Math.Max(0, flowData.EndSecond),
                MovedPopulation = Math.Max(0, flowData.MovedPopulation),
                Active = flowData.Active,
            });
        }

        foreach (ALifeSaveState.WarCaptureSaveData captureData in data.Captures)
        {
            if (captureData == null
                || captureData.GalaxyIndex < 0
                || captureData.SystemIndex < 0
                || !Enum.IsDefined(typeof(FactionType), captureData.Controller))
            {
                throw new System.IO.InvalidDataException("Некорректный захват системы в сохранении A-Life.");
            }

            var key = new SystemKey(captureData.GalaxyIndex, captureData.SystemIndex);
            if (_warCaptures.ContainsKey(key.Pack()))
            {
                throw new System.IO.InvalidDataException("Дубликат захвата системы в сохранении A-Life.");
            }

            _warCaptures.Add(key.Pack(), new WarCaptureState
            {
                Key = key,
                Controller = captureData.Controller,
                WarId = captureData.WarId,
                Second = Math.Max(0, captureData.Second),
            });
        }
    }
}