using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.ALife;

public sealed partial class LivingUniverse
{
    private const int SocialAdjustmentDuration = 8;
    private const int FestivalNewsImportance = 500;
    private const int StrikeNewsImportance = 600;
    private const int ShortageNewsImportance = 700;
    private const int ShortageEndImportance = 450;
    private const int NewsLifetimeDays = 2;
    private const int PopulationRateDenominator = 100_000;
    private const int MaxFactionTreasury = 10_000_000;
    private const int FestivalHappinessBonus = 120;
    private const int StrikeHappinessPenalty = 100;
    private const int ShortageHappinessPenalty = 120;
    private const int FestivalProsperityBonus = 80;
    private const int StrikeProsperityPenalty = 120;
    private const int ShortageProsperityPenalty = 100;

    private ALifeAdvanceResult AdvanceWorld(long fromSecond, long targetSecond, bool clamped, bool advanceClock)
    {
        long newsBefore = Metrics.NewsGenerated;
        AdvanceFactionsTo(targetSecond);

        int remaining = Config.MaxCellStepsPerAdvance;
        int cellSteps = 0;
        int cellsAdvanced = 0;
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            SystemCellState cell = pair.Value;
            if (!cell.Active)
            {
                continue;
            }

            int steps = AdvanceCell(cell, targetSecond, ref remaining);
            if (steps > 0)
            {
                cellSteps += steps;
                cellsAdvanced++;
            }
        }

        bool budgetExhausted = remaining == 0 && HasActiveCellBehind(targetSecond);
        if (advanceClock)
        {
            Clock.AdvanceTo(targetSecond);
        }

        Metrics.LastAdvanceCellSteps = cellSteps;
        return new ALifeAdvanceResult(
            true,
            fromSecond,
            Clock.Seconds,
            clamped,
            cellSteps,
            cellsAdvanced,
            (int)(Metrics.NewsGenerated - newsBefore),
            budgetExhausted);
    }

    private bool HasActiveCellBehind(long targetSecond)
    {
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            SystemCellState cell = pair.Value;
            if (cell.Active && targetSecond - cell.LastEvaluatedSecond >= Config.EconomyStepSeconds)
            {
                return true;
            }
        }

        return false;
    }

    private int AdvanceCell(SystemCellState cell, long targetSecond, ref int remainingSteps)
    {
        int steps = 0;
        long stepSeconds = Config.EconomyStepSeconds;
        while (remainingSteps > 0 && targetSecond - cell.LastEvaluatedSecond >= stepSeconds)
        {
            cell.LastEvaluatedSecond += stepSeconds;
            StepCellEconomy(cell, cell.LastEvaluatedSecond);
            remainingSteps--;
            steps++;
        }

        return steps;
    }

    private SystemCellState MaterializeCell(SystemStaticInfo info, long atSecond)
    {
        ulong packed = info.Key.Pack();
        int security = ALifeSeeds.Range(
            ALifeSeeds.For(RootSeed, ALifeDomain.Social, packed, 0, ALifeSeeds.PurposeSocialBaseline, 0), 350, 851);
        int happiness = ALifeSeeds.Range(
            ALifeSeeds.For(RootSeed, ALifeDomain.Social, packed, 0, ALifeSeeds.PurposeSocialBaseline, 1), 450, 801);
        int prosperity = ALifeSeeds.Range(
            ALifeSeeds.For(RootSeed, ALifeDomain.Social, packed, 0, ALifeSeeds.PurposeSocialBaseline, 2), 350, 701);
        int population = ALifeSeeds.Range(
            ALifeSeeds.For(RootSeed, ALifeDomain.Social, packed, 0, ALifeSeeds.PurposeSocialBaseline, 3), 5_000, 250_001);

        switch (info.Faction)
        {
            case FactionType.EmpireOfDawn:
                security += 80;
                break;
            case FactionType.VoidSyndicate:
                security -= 30;
                break;
            case FactionType.OrderOfKeepers:
                happiness += 60;
                break;
            case FactionType.FreeClans:
                security -= 60;
                break;
        }

        switch (info.Economy)
        {
            case EconomyType.Military:
                security += 100;
                break;
            case EconomyType.Pirate:
                security -= 180;
                happiness -= 80;
                prosperity -= 80;
                break;
            case EconomyType.Agricultural:
                happiness += 40;
                break;
            case EconomyType.Technocratic:
                prosperity += 60;
                break;
            case EconomyType.Industrial:
                prosperity += 50;
                break;
            case EconomyType.Religious:
                happiness += 50;
                break;
        }

        security = EconomyModel.Clamp(security, 50, 1000);
        happiness = EconomyModel.Clamp(happiness, 50, 1000);
        prosperity = EconomyModel.Clamp(prosperity, 50, 1000);
        int pirateHeat = EconomyModel.Clamp(
            1000 - security
            + (info.Economy == EconomyType.Pirate ? 150 : 0)
            + ALifeSeeds.Signed(
                ALifeSeeds.For(RootSeed, ALifeDomain.Social, packed, 0, ALifeSeeds.PurposeSocialBaseline, 4), 80),
            0,
            1000);

        var cell = new SystemCellState
        {
            Key = info.Key,
            SystemName = info.Name,
            HasStation = info.HasStation,
            Economy = info.Economy,
            ControllingFaction = info.Faction,
            LastEvaluatedSecond = atSecond,
            LastVisitedSecond = atSecond,
            Anchored = true,
            Active = false,
            BaseSecurityPermille = security,
            BaseHappinessPermille = happiness,
            BaseProsperityPermille = prosperity,
            SecurityPermille = security,
            HappinessPermille = happiness,
            ProsperityPermille = prosperity,
            Population = EconomyModel.Clamp(population, Config.MinPopulation, Config.MaxPopulation),
            PirateHeatPermille = pirateHeat,
            Flags = StationFlags.None,
            Station = info.HasStation ? CreateBaselineStation(info) : null,
        };

        // Захват системы войной переживает выгрузку/повторную материализацию клетки.
        if (WarsEnabled && _warCaptures.TryGetValue(packed, out WarCaptureState? capture))
        {
            cell.ControllingFaction = capture.Controller;
        }

        return cell;
    }

    private static StationState CreateBaselineStation(SystemStaticInfo info)
    {
        StationState station = StationState.CreateEmpty();
        int economyLevel = StationMarket.EconomyLevel(info.Economy);
        station.EconomyLevel = economyLevel;
        var random = new DeterministicRandom(SeedHelper.Combine(info.SystemSeed, "market"));
        int count = CommodityCatalog.Count;
        for (int id = 0; id < count; id++)
        {
            Commodity commodity = CommodityCatalog.GetById(id);
            int stockJitter = random.NextInt(0, 6);
            int fluctuation = random.NextInt(-2, 3);
            station.BaseTarget[id] = EconomyModel.ComputeBaseStock(commodity, economyLevel, stockJitter);
            station.Stock[id] = station.BaseTarget[id];
            station.BaseFluctuation[id] = fluctuation;
            station.DemandPermille[id] = EconomyModel.PermilleBase;
            station.TradeBiasPermille[id] = 0;
            station.EventBiasPermille[id] = 0;
        }

        return station;
    }

    private void StepCellEconomy(SystemCellState cell, long newSecond)
    {
        int stepSeconds = (int)Config.EconomyStepSeconds;
        long stepEpoch = newSecond / Config.EconomyStepSeconds;
        int commodityCount = CommodityCatalog.Count;
        if (cell.Station != null)
        {
            StationState station = cell.Station;
            bool strike = (cell.Flags & StationFlags.Strike) != 0;
            ulong packed = cell.Key.Pack();
            for (int id = 0; id < commodityCount; id++)
            {
                int equilibrium = StationEconomyProfiles.GetEquilibriumDemandPermille(cell.Economy, id)
                    + StationEconomyProfiles.GetFlagDemandBiasPermille(cell.Flags, id);
                int noise = 0;
                if (Config.DemandNoisePermille > 0)
                {
                    ulong hash = ALifeSeeds.For(
                        RootSeed, ALifeDomain.Market, packed, stepEpoch, ALifeSeeds.PurposeDemandNoise, id);
                    noise = ALifeSeeds.Signed(hash, Config.DemandNoisePermille);
                }

                station.DemandPermille[id] = EconomyModel.StepDemand(
                    station.DemandPermille[id],
                    equilibrium,
                    stepSeconds,
                    Config.DemandMeanReversionSeconds,
                    noise,
                    Config.MinDemandPermille,
                    Config.MaxDemandPermille);
                station.TradeBiasPermille[id] = EconomyModel.Clamp(
                    EconomyModel.DecayTradeBias(station.TradeBiasPermille[id], Config.TradeBiasDecayDivisor),
                    -Config.MaxTradeBiasPermille,
                    Config.MaxTradeBiasPermille);
            }

            int worstDeviation = int.MinValue;
            int worstCommodity = -1;
            for (int id = 0; id < commodityCount; id++)
            {
                int target = EconomyModel.ComputeTarget(station.BaseTarget[id], station.DemandPermille[id]);
                station.Stock[id] = EconomyModel.StepStock(
                    station.Stock[id],
                    target,
                    stepSeconds,
                    EconomyModel.RestockSeconds(id),
                    strike,
                    Config.StockCap);
                int deviation = EconomyModel.ComputeDeviation(target, station.Stock[id]);
                if (deviation > worstDeviation)
                {
                    worstDeviation = deviation;
                    worstCommodity = id;
                }
            }

            Metrics.CommoditySteps += commodityCount;
            bool wasShortage = (cell.Flags & StationFlags.Shortage) != 0;
            bool isShortage = wasShortage
                ? worstDeviation > Config.ShortageExitDeviationPermille
                : worstDeviation >= Config.ShortageEnterDeviationPermille;
            if (isShortage && !wasShortage)
            {
                cell.Flags |= StationFlags.Shortage;
                AddNewsForCell(
                    cell,
                    NewsCategory.Shortage,
                    "shortage-start",
                    BuildShortageStartText(cell, worstCommodity, worstDeviation),
                    ShortageNewsImportance,
                    newSecond);
            }
            else if (!isShortage && wasShortage)
            {
                cell.Flags &= ~StationFlags.Shortage;
                AddNewsForCell(
                    cell,
                    NewsCategory.Shortage,
                    "shortage-end",
                    BuildShortageEndText(cell, worstCommodity),
                    ShortageEndImportance,
                    newSecond);
            }
        }

        cell.SocialStepCounter++;
        if (cell.SocialStepCounter >= Config.SocialStepEverySteps)
        {
            cell.SocialStepCounter = 0;
            cell.LocalDay++;
            UpdateSocialAndFlags(cell, newSecond);
        }

        Metrics.CellSteps++;
    }

    private void UpdateSocialAndFlags(SystemCellState cell, long newSecond)
    {
        if (cell.HasStation && cell.Station != null)
        {
            StationFlags oldEvent = cell.Flags & (StationFlags.Festival | StationFlags.Strike);
            StationFlags newEvent = RollStationEvent(cell);
            StationFlags shortageFlag = cell.Flags & StationFlags.Shortage;
            cell.Flags = shortageFlag | newEvent;
            if ((newEvent & StationFlags.Festival) != 0 && (oldEvent & StationFlags.Festival) == 0)
            {
                AddNewsForCell(
                    cell,
                    NewsCategory.Culture,
                    "festival-start",
                    BuildFestivalStartText(cell),
                    FestivalNewsImportance,
                    newSecond);
            }
            else if ((newEvent & StationFlags.Festival) == 0 && (oldEvent & StationFlags.Festival) != 0)
            {
                AddNewsForCell(
                    cell,
                    NewsCategory.Culture,
                    "festival-end",
                    BuildFestivalEndText(cell),
                    FestivalNewsImportance - 100,
                    newSecond);
            }

            if ((newEvent & StationFlags.Strike) != 0 && (oldEvent & StationFlags.Strike) == 0)
            {
                AddNewsForCell(
                    cell,
                    NewsCategory.Security,
                    "strike-start",
                    BuildStrikeStartText(cell),
                    StrikeNewsImportance,
                    newSecond);
            }
            else if ((newEvent & StationFlags.Strike) == 0 && (oldEvent & StationFlags.Strike) != 0)
            {
                AddNewsForCell(
                    cell,
                    NewsCategory.Security,
                    "strike-end",
                    BuildStrikeEndText(cell),
                    StrikeNewsImportance - 100,
                    newSecond);
            }
        }
        else
        {
            cell.Flags &= ~(StationFlags.Festival | StationFlags.Strike);
        }

        int stress = ComputeMarketStressPermille(cell);
        bool festival = (cell.Flags & StationFlags.Festival) != 0;
        bool strike = (cell.Flags & StationFlags.Strike) != 0;
        bool shortage = (cell.Flags & StationFlags.Shortage) != 0;
        int securityTarget = EconomyModel.Clamp(
            cell.BaseSecurityPermille - (strike ? 100 : 0) - (shortage ? 60 : 0), 50, 1000);
        cell.SecurityPermille = EconomyModel.StepToward(
            cell.SecurityPermille, securityTarget, 1, SocialAdjustmentDuration);
        int pirateTarget = EconomyModel.Clamp(
            1000 - cell.SecurityPermille
            + (cell.Economy == EconomyType.Pirate ? 150 : 0)
            + (strike ? 80 : 0)
            + (shortage ? 60 : 0),
            0,
            1000);
        cell.PirateHeatPermille = EconomyModel.StepToward(
            cell.PirateHeatPermille, pirateTarget, 1, SocialAdjustmentDuration);
        int happinessTarget = EconomyModel.Clamp(
            cell.BaseHappinessPermille
            + (festival ? FestivalHappinessBonus : 0)
            - (strike ? StrikeHappinessPenalty : 0)
            - (shortage ? ShortageHappinessPenalty : 0)
            - (stress / 8)
            + ((cell.SecurityPermille - 500) / 10),
            50,
            1000);
        cell.HappinessPermille = EconomyModel.StepToward(
            cell.HappinessPermille, happinessTarget, 1, SocialAdjustmentDuration);
        int prosperityTarget = EconomyModel.Clamp(
            cell.BaseProsperityPermille
            + (festival ? FestivalProsperityBonus : 0)
            - (strike ? StrikeProsperityPenalty : 0)
            - (shortage ? ShortageProsperityPenalty : 0)
            - (stress / 10)
            + ((cell.SecurityPermille - 500) / 12),
            50,
            1000);
        cell.ProsperityPermille = EconomyModel.StepToward(
            cell.ProsperityPermille, prosperityTarget, 1, SocialAdjustmentDuration);

        long populationDelta = EconomyModel.DivRoundAwayFromZero(
            (long)cell.Population * (cell.HappinessPermille - 500), PopulationRateDenominator);
        long nextPopulation = (long)cell.Population + populationDelta;
        if (nextPopulation < Config.MinPopulation)
        {
            nextPopulation = Config.MinPopulation;
        }

        if (nextPopulation > Config.MaxPopulation)
        {
            nextPopulation = Config.MaxPopulation;
        }

        cell.Population = (int)nextPopulation;
        if (WarsEnabled)
        {
            long socialSpan = (long)Config.SocialStepEverySteps * Config.EconomyStepSeconds;
            long previousSocialSecond = newSecond > socialSpan ? newSecond - socialSpan : 0;
            ApplyRefugeeImpact(cell, previousSocialSecond, newSecond);
        }

        Metrics.SocialUpdates++;
    }

    private StationFlags RollStationEvent(SystemCellState cell)
    {
        ulong hash = ALifeSeeds.For(
            RootSeed, ALifeDomain.EventDeck, cell.Key.Pack(), cell.LocalDay, ALifeSeeds.PurposeEventFlags, 0);
        int roll = ALifeSeeds.Permille(hash);
        Metrics.EventRolls++;
        int festivalChance = cell.Economy switch
        {
            EconomyType.Religious => 180,
            EconomyType.Agricultural => 120,
            EconomyType.Pirate => 40,
            _ => 70,
        };
        int strikeChance = 30;
        if (cell.SecurityPermille < 450)
        {
            strikeChance += 60;
        }

        if (cell.HappinessPermille < 450)
        {
            strikeChance += 70;
        }

        if (cell.Economy == EconomyType.Pirate)
        {
            strikeChance += 30;
        }

        if (strikeChance > 250)
        {
            strikeChance = 250;
        }

        if (roll < festivalChance)
        {
            return StationFlags.Festival;
        }

        if (roll < festivalChance + strikeChance)
        {
            return StationFlags.Strike;
        }

        return StationFlags.None;
    }

    private int ComputeMarketStressPermille(SystemCellState cell)
    {
        if (cell.Station == null)
        {
            return 0;
        }

        StationState station = cell.Station;
        int count = CommodityCatalog.Count;
        if (count == 0)
        {
            return 0;
        }

        long sum = 0;
        for (int id = 0; id < count; id++)
        {
            int target = EconomyModel.ComputeTarget(station.BaseTarget[id], station.DemandPermille[id]);
            int deviation = EconomyModel.ComputeDeviation(target, station.Stock[id]);
            if (deviation > 0)
            {
                sum += deviation;
            }
        }

        return EconomyModel.Clamp((int)(sum / count), 0, EconomyModel.MaxDeviationPermille);
    }

    private void AddNewsForCell(
        SystemCellState cell,
        NewsCategory category,
        string code,
        string text,
        int importance,
        long second)
    {
        ulong newsId = ALifeSeeds.For(
            RootSeed, ALifeDomain.News, cell.Key.Pack(), second, ALifeSeeds.PurposeNewsId, cell.NewsCount);
        cell.NewsCount++;
        long expire = second + (NewsLifetimeDays * Config.EconomyDaySeconds);
        _news.Add(new WorldNewsItem(newsId, second, category, code, cell.Key, text, importance, expire));
        TrimNews();
        Metrics.NewsGenerated++;
    }

    private void TrimNews()
    {
        while (_news.Count > Config.MaxNews)
        {
            int oldest = 0;
            for (int i = 1; i < _news.Count; i++)
            {
                if (CompareNewsChronological(_news[i], _news[oldest]) < 0)
                {
                    oldest = i;
                }
            }

            _news.RemoveAt(oldest);
        }
    }

    private string BuildHeadline(SystemCellState cell)
    {
        WorldNewsItem? latest = FindLatestNewsForCell(cell.Key);
        if (latest != null)
        {
            return latest.Text;
        }

        if (WarsEnabled && TryBuildWarHeadline(cell.Key, out string warHeadline))
        {
            return warHeadline;
        }

        if (!cell.HasStation || cell.Station == null)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Система {cell.SystemName}: безопасность {cell.SecurityPermille}‰, настроение {cell.HappinessPermille}‰.");
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Станция {cell.SystemName}: рынок стабилен, безопасность {cell.SecurityPermille}‰, настроение {cell.HappinessPermille}‰.");
    }

    private WorldNewsItem? FindLatestNewsForCell(SystemKey key)
    {
        WorldNewsItem? latest = null;
        foreach (WorldNewsItem item in _news)
        {
            if (item.SourceSystem != key)
            {
                continue;
            }

            if (latest == null || CompareNewsChronological(item, latest) > 0)
            {
                latest = item;
            }
        }

        return latest;
    }

    private static string BuildFestivalStartText(SystemCellState cell)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"Праздник в системе {cell.SystemName}: спрос на еду, напитки и роскошь растёт.");

    private static string BuildFestivalEndText(SystemCellState cell)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"Праздник в системе {cell.SystemName} завершился: рынок возвращается к обычному ритму.");

    private static string BuildStrikeStartText(SystemCellState cell)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"Забастовка в системе {cell.SystemName}: доки замедлили пополнение запасов.");

    private static string BuildStrikeEndText(SystemCellState cell)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"Забастовка в системе {cell.SystemName} окончена: снабжение восстанавливается.");

    private static string BuildShortageStartText(SystemCellState cell, int commodityId, int deviationPermille)
    {
        string commodity = commodityId >= 0 && commodityId < CommodityCatalog.Count
            ? CommodityCatalog.GetById(commodityId).Name
            : "товар";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Дефицит в системе {cell.SystemName}: запас «{commodity}» ниже цели на {deviationPermille}‰.");
    }

    private static string BuildShortageEndText(SystemCellState cell, int commodityId)
    {
        string commodity = commodityId >= 0 && commodityId < CommodityCatalog.Count
            ? CommodityCatalog.GetById(commodityId).Name
            : "товар";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"Система {cell.SystemName}: дефицит «{commodity}» спал, цены выравниваются.");
    }

    private void InitializeFactionState()
    {
        for (int i = 0; i < FactionState.FactionCount; i++)
        {
            FactionType faction = (FactionType)i;
            var state = new FactionState
            {
                Faction = faction,
                Treasury = ALifeSeeds.Range(
                    FactionHash(faction, 0, ALifeSeeds.PurposeFactionBaseline, 0), 5_000, 20_001),
                MilitaryStrength = FactionBaseline(faction, 0, 250, 751),
                StabilityPermille = FactionBaseline(faction, 1, 450, 851),
                AggressionPermille = FactionBaseline(faction, 2, 200, 651),
                WarWearinessPermille = FactionBaseline(faction, 3, 0, 151),
            };
            state.Goal = ComputeFactionGoal(state, 0);
            _factions[i] = state;
        }

        for (int i = 0; i < FactionState.FactionCount; i++)
        {
            for (int j = i + 1; j < FactionState.FactionCount; j++)
            {
                int relation = RelationBaseline((FactionType)i, (FactionType)j);
                _factions[i].Relations[j] = relation;
                _factions[j].Relations[i] = relation;
            }
        }
    }

    private void AdvanceFactionsTo(long targetSecond)
    {
        long step = Config.FactionStepSeconds;
        while (_lastFactionStepSecond + step <= targetSecond)
        {
            _lastFactionStepSecond += step;
            StepFactions(_lastFactionStepSecond);
            if (WarsEnabled)
            {
                StepWars(_lastFactionStepSecond);
            }
        }
    }

    private void StepFactions(long stepSecond)
    {
        long epoch = stepSecond / Config.FactionStepSeconds;
        int count = FactionState.FactionCount;
        var old = new FactionState[count];
        for (int i = 0; i < count; i++)
        {
            old[i] = _factions[i].Clone();
        }

        // Двухфазно: сначала предложения по отношениям из предыдущего снимка, потом применение.
        var relationProposals = new int[count, count];
        for (int i = 0; i < count; i++)
        {
            for (int j = i + 1; j < count; j++)
            {
                int oldRelation = old[i].Relations[j];
                int baseline = RelationBaseline((FactionType)i, (FactionType)j);
                ulong pairKey = ((ulong)(uint)i << 32) | (uint)j;
                int drift = ALifeSeeds.Signed(
                    ALifeSeeds.For(
                        RootSeed,
                        ALifeDomain.Faction,
                        pairKey,
                        epoch,
                        ALifeSeeds.PurposeFactionRelationDrift,
                        0),
                    8);
                int warPressure = WarsEnabled
                    ? GetWarRelationPressure((FactionType)i, (FactionType)j)
                    : 0;
                long proposed = oldRelation
                    + drift
                    + warPressure
                    + EconomyModel.DivRoundAwayFromZero((long)(baseline - oldRelation), 16);
                int clamped = EconomyModel.Clamp(
                    (int)proposed, FactionState.MinRelation, FactionState.MaxRelation);
                relationProposals[i, j] = clamped;
                relationProposals[j, i] = clamped;
            }
        }

        for (int i = 0; i < count; i++)
        {
            FactionType faction = (FactionType)i;
            FactionState previous = old[i];
            FactionState state = _factions[i];
            int income = 150
                + ALifeSeeds.Range(FactionHash(faction, epoch, ALifeSeeds.PurposeFactionTreasury, 0), 0, 200)
                + (previous.StabilityPermille / 10);
            int expense = (previous.MilitaryStrength / 8) + 50;
            long treasury = (long)previous.Treasury + income - expense;
            state.Treasury = (int)Math.Clamp(treasury, 0, MaxFactionTreasury);

            int baselineMilitary = FactionBaseline(faction, 0, 250, 751);
            int militaryTarget = EconomyModel.Clamp(
                baselineMilitary + (state.Treasury / 5000) - (previous.WarWearinessPermille / 8),
                0,
                FactionState.MaxScalar);
            state.MilitaryStrength = EconomyModel.StepToward(
                previous.MilitaryStrength, militaryTarget, 1, SocialAdjustmentDuration);

            int baselineStability = FactionBaseline(faction, 1, 450, 851);
            int stabilityTarget = EconomyModel.Clamp(
                baselineStability - (previous.WarWearinessPermille / 5), 0, FactionState.MaxScalar);
            state.StabilityPermille = EconomyModel.StepToward(
                previous.StabilityPermille, stabilityTarget, 1, SocialAdjustmentDuration);

            int baselineAggression = FactionBaseline(faction, 2, 200, 651);
            int aggressionDrift = ALifeSeeds.Signed(
                FactionHash(faction, epoch, ALifeSeeds.PurposeFactionAggression, 0), 10);
            int aggressionTarget = EconomyModel.Clamp(
                baselineAggression + aggressionDrift - (previous.WarWearinessPermille / 4),
                0,
                FactionState.MaxScalar);
            state.AggressionPermille = EconomyModel.StepToward(
                previous.AggressionPermille, aggressionTarget, 1, SocialAdjustmentDuration);
            state.WarWearinessPermille = EconomyModel.StepToward(
                previous.WarWearinessPermille, 0, 1, 16);

            for (int j = 0; j < count; j++)
            {
                state.Relations[j] = j == i ? 0 : relationProposals[i, j];
            }

            state.Goal = ComputeFactionGoal(state, epoch);
            state.LastStepSecond = stepSecond;
        }

        Metrics.FactionSteps++;
    }

    private FactionGoal ComputeFactionGoal(FactionState state, long epoch)
    {
        if (state.WarWearinessPermille >= 500)
        {
            return FactionGoal.Recover;
        }

        if (state.StabilityPermille < 350)
        {
            return FactionGoal.Fortify;
        }

        if (state.AggressionPermille >= 650)
        {
            return FactionGoal.Expand;
        }

        if (state.AggressionPermille >= 500)
        {
            return FactionGoal.Raid;
        }

        int roll = ALifeSeeds.Permille(
            FactionHash(state.Faction, epoch, ALifeSeeds.PurposeFactionGoal, 0));
        if (state.Faction == FactionType.OrderOfKeepers && roll < 700)
        {
            return FactionGoal.Pilgrimage;
        }

        if (state.Faction == FactionType.VoidSyndicate && roll < 700)
        {
            return FactionGoal.Trade;
        }

        return roll < 500 ? FactionGoal.Trade : FactionGoal.Pilgrimage;
    }

    private int FactionBaseline(FactionType faction, int fieldIndex, int min, int max)
        => ALifeSeeds.Range(
            FactionHash(faction, 0, ALifeSeeds.PurposeFactionBaseline, fieldIndex), min, max);

    private int RelationBaseline(FactionType a, FactionType b)
    {
        int i = Math.Min((int)a, (int)b);
        int j = Math.Max((int)a, (int)b);
        ulong pairKey = ((ulong)(uint)i << 32) | (uint)j;
        return ALifeSeeds.Range(
            ALifeSeeds.For(RootSeed, ALifeDomain.Faction, pairKey, 0, ALifeSeeds.PurposeFactionRelationBaseline, 0),
            -350,
            351);
    }

    private ulong FactionHash(FactionType faction, long epoch, ulong purpose, int index)
        => ALifeSeeds.For(RootSeed, ALifeDomain.Faction, (ulong)(uint)faction, epoch, purpose, index);

    private StationSnapshot BuildStationSnapshot(SystemCellState cell, int stationIndex)
    {
        StationState station = cell.Station
            ?? throw new InvalidOperationException("У клетки нет станции для построения снимка.");
        int count = CommodityCatalog.Count;
        var snapshot = new StationSnapshot
        {
            Key = cell.Key,
            StationIndex = stationIndex,
            SystemName = cell.SystemName,
            Economy = cell.Economy,
            ControllingFaction = cell.ControllingFaction,
            Flags = cell.Flags,
            SecurityPermille = cell.SecurityPermille,
            PirateHeatPermille = cell.PirateHeatPermille,
            HappinessPermille = cell.HappinessPermille,
            ProsperityPermille = cell.ProsperityPermille,
            Population = cell.Population,
            LastEvaluatedSecond = cell.LastEvaluatedSecond,
            BaseTarget = (int[])station.BaseTarget.Clone(),
            Stock = (int[])station.Stock.Clone(),
            DemandPermille = (int[])station.DemandPermille.Clone(),
            TradeBiasPermille = (int[])station.TradeBiasPermille.Clone(),
            EventBiasPermille = (int[])station.EventBiasPermille.Clone(),
            TargetStock = new int[count],
            PriceModifierPermille = new int[count],
            BuyPrice = new int[count],
            SellPrice = new int[count],
            Headline = BuildHeadline(cell),
        };
        for (int id = 0; id < count; id++)
        {
            Commodity commodity = CommodityCatalog.GetById(id);
            int basePriceNow = EconomyModel.ComputeBasePriceNow(
                commodity, station.EconomyLevel, station.BaseFluctuation[id]);
            int target = EconomyModel.ComputeTarget(station.BaseTarget[id], station.DemandPermille[id]);
            int deviation = EconomyModel.ComputeDeviation(target, station.Stock[id]);
            int warPriceBias = WarsEnabled ? GetWarPriceBiasPermille(cell.Key, id) : 0;
            int modifier = EconomyModel.ComputePriceModifier(
                deviation,
                station.EventBiasPermille[id] + warPriceBias,
                station.TradeBiasPermille[id],
                Config.MinPriceModifierPermille,
                Config.MaxPriceModifierPermille);
            int buyPrice = EconomyModel.ComputeBuyPrice(basePriceNow, modifier);
            snapshot.TargetStock[id] = target;
            snapshot.PriceModifierPermille[id] = modifier;
            snapshot.BuyPrice[id] = buyPrice;
            snapshot.SellPrice[id] = EconomyModel.ComputeSellPrice(buyPrice);
        }

        return snapshot;
    }

    private void EnforceWakeLimit(SystemKey protectedKey)
    {
        int activeCount = 0;
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            if (pair.Value.Active)
            {
                activeCount++;
            }
        }

        while (activeCount > Config.MaxWakeCells)
        {
            SystemCellState? victim = null;
            foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
            {
                SystemCellState cell = pair.Value;
                if (!cell.Active || cell.Key == protectedKey)
                {
                    continue;
                }

                if (victim == null
                    || cell.LastVisitedSecond < victim.LastVisitedSecond
                    || (cell.LastVisitedSecond == victim.LastVisitedSecond && cell.Key.Pack() < victim.Key.Pack()))
                {
                    victim = cell;
                }
            }

            if (victim == null)
            {
                break;
            }

            victim.Active = false;
            activeCount--;
        }
    }

    private void EnforceAnchoredLimit(SystemKey protectedKey)
    {
        while (_cells.Count > Config.MaxAnchoredCells)
        {
            SystemCellState? victim = null;
            foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
            {
                SystemCellState cell = pair.Value;
                if (cell.Key == protectedKey
                    || cell.Active
                    || (cell.Flags & (StationFlags.Festival | StationFlags.Strike | StationFlags.Shortage)) != 0)
                {
                    continue;
                }

                if (victim == null
                    || cell.LastVisitedSecond < victim.LastVisitedSecond
                    || (cell.LastVisitedSecond == victim.LastVisitedSecond && cell.Key.Pack() < victim.Key.Pack()))
                {
                    victim = cell;
                }
            }

            if (victim == null)
            {
                break;
            }

            _cells.Remove(victim.Key.Pack());
        }
    }
}
