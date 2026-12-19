using System;
using System.Collections.Generic;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Social;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Gameplay;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Интеграция достижений Phase 1 в полёт: событийные счётчики из дискретных снимков (контракты,
// торговля, посадки, стыковки, прыжки, эвакуации, буфет), закрытие смены, тосты и точечные хуки
// диковинок/пингов/фото. Снимок симуляции, digest и golden не затрагиваются.
public partial class SystemFlightView
{
    private AchievementToastOverlay? _achievementToast;
    private SimulationSnapshot? _achLastProcessed;
    private bool _achHasBaseline;
    private ulong _achRunSeed;
    private int _achRunIndex;
    private RunStatus _achRunStatus;
    private int _achRunCompleted;
    private int _achRunFailed;
    private double _achRunEarned;
    private double _achRunProfitPeak;
    private int _achGalaxyIndex;
    private int _achSystemIndex;
    private bool _achDocked;
    private LandingPhase _achLandingPhase;
    private int _achEvacuations;
    private int _achBuffetOrders;
    private int _achBlackHoleRams;
    private bool _achMissionRare;
    private readonly Dictionary<int, int> _achTradeCargo = new();

    /// <summary>Создаёт оверлей тостов достижений в слое HUD (под паузой, поверх остальных HUD-панелей).</summary>
    private void SetupAchievementsUi()
    {
        Achievements.EnsureLoaded();
        _achievementToast = new AchievementToastOverlay { Name = "AchievementToast" };
        _hudFrame.AddChild(_achievementToast);
        _achievementToast.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // Тост живёт в кадре HUD: модалки слоя (пауза и т. п.) рисуются выше всего кадра.
        _hudFrame.MoveChild(_achievementToast, _hudFrame.GetChildCount() - 1);
    }

    /// <summary>Учитывает открытую диковинку (и планету-аномалию как открытый мир).</summary>
    /// <param name="instance">Открытая диковинка.</param>
    private void RecordAchievementCuriosity(CuriosityInstance instance)
    {
        if (instance is null)
        {
            return;
        }

        long second = Achievements.GameSecond(LatestSnapshot?.SimTime ?? _currSnapshot?.SimTime ?? 0.0);
        bool planet = instance.Kind == CuriosityKind.PlanetAnomaly;
        // Оба счётчика (диковинка и планета-аномалия) обновляются одним вызовом, чтобы новые
        // разблокировки, тосты и немедленное сохранение не терялись при второй мутации.
        Achievements.Apply(svc => svc.RecordCuriosityDiscovery(planet, 1, second));
        RecordRankCuriosity(planet, second);
    }

    /// <summary>Учитывает секретную находку как услышанный тихий сигнал (тайное достижение).</summary>
    private void RecordAchievementSecretFinding()
    {
        long second = Achievements.GameSecond(LatestSnapshot?.SimTime ?? _currSnapshot?.SimTime ?? 0.0);
        Achievements.Apply(svc => svc.RecordQuietSignal(1, second));
    }

    /// <summary>Учитывает отправленный кооп-пинг.</summary>
    /// <param name="simTime">Модельное время события, с.</param>
    private void RecordAchievementPing(double simTime)
    {
        long second = Achievements.GameSecond(simTime);
        Achievements.Apply(svc => svc.RecordCoopPing(1, second));
    }

    /// <summary>Учитывает сохранённый снимок фото-режима.</summary>
    private void RecordAchievementPhoto()
    {
        long second = Achievements.GameSecond(LatestSnapshot?.SimTime ?? _currSnapshot?.SimTime ?? 0.0);
        Achievements.Apply(svc => svc.RecordPhoto(1, second));
    }

    /// <summary>
    /// Обрабатывает новый дискретный снимок: начальные значения при старте/смене рейса, дельты
    /// контрактов, торговли, посадок, стыковок, прыжков, эвакуаций и буфета, закрытие смены.
    /// </summary>
    /// <param name="snapshot">Последний целый снимок мира.</param>
    private void TrackAchievements(SimulationSnapshot? snapshot)
    {
        if (snapshot is null || ReferenceEquals(snapshot, _achLastProcessed))
        {
            return;
        }

        _achLastProcessed = snapshot;
        long second = Achievements.GameSecond(snapshot.SimTime);
        bool newRun = !_achHasBaseline
            || snapshot.Run.RunSeed != _achRunSeed
            || snapshot.Run.RunIndex != _achRunIndex;
        if (newRun)
        {
            CaptureAchievementBaseline(snapshot);
            if (snapshot.Run.Status != RunStatus.Active)
            {
                CompleteAchievementRun(snapshot, second);
            }

            return;
        }

        UpdateAchievementMissionDeltas(snapshot, second);
        UpdateAchievementTradeDeltas(snapshot, second);
        UpdateAchievementWorldDeltas(snapshot, second);

        if (_achRunStatus == RunStatus.Active && snapshot.Run.Status != RunStatus.Active)
        {
            CompleteAchievementRun(snapshot, second);
        }

        _achRunStatus = snapshot.Run.Status;
    }

    private void CaptureAchievementBaseline(SimulationSnapshot snapshot)
    {
        _achHasBaseline = true;
        _achRunSeed = snapshot.Run.RunSeed;
        _achRunIndex = snapshot.Run.RunIndex;
        _achRunStatus = snapshot.Run.Status;
        _achRunCompleted = snapshot.Run.MissionsCompleted;
        _achRunFailed = snapshot.Run.MissionsFailed;
        _achRunEarned = double.IsFinite(snapshot.Run.EarnedCredits) ? snapshot.Run.EarnedCredits : 0.0;
        _achRunProfitPeak = double.IsFinite(snapshot.Run.TradeProfitCredits)
            ? Math.Max(0.0, snapshot.Run.TradeProfitCredits)
            : 0.0;
        _achGalaxyIndex = snapshot.GalaxyIndex;
        _achSystemIndex = snapshot.SystemIndex;
        _achDocked = snapshot.DockedStation;
        _achLandingPhase = snapshot.Landing.Phase;
        _achEvacuations = snapshot.Expedition?.Survival?.EvacuationCount ?? 0;
        _achBuffetOrders = snapshot.Buffet.OrdersHere + snapshot.Buffet.OrdersTakeaway;
        _achBlackHoleRams = CurrentBlackHoleRamAttempts();
        _achMissionRare = snapshot.Mission is { } mission && RareContractWrappers.IsRare(mission.Offer);
        _achTradeCargo.Clear();
        CopyTradeCargo(snapshot, _achTradeCargo);
    }

    private void UpdateAchievementMissionDeltas(SimulationSnapshot snapshot, long second)
    {
        if (snapshot.Mission is { } mission)
        {
            _achMissionRare = RareContractWrappers.IsRare(mission.Offer);
        }

        int completed = snapshot.Run.MissionsCompleted;
        if (completed > _achRunCompleted)
        {
            int delta = completed - _achRunCompleted;
            bool rare = _achMissionRare;
            Achievements.Apply(svc => svc.RecordMissionCompleted(rare, delta, second));
            _achMissionRare = false;
        }

        _achRunCompleted = completed;

        int failed = snapshot.Run.MissionsFailed;
        if (failed > _achRunFailed)
        {
            int delta = failed - _achRunFailed;
            Achievements.Apply(svc => svc.RecordMissionFailed(delta, second));
        }

        _achRunFailed = failed;

        double earned = double.IsFinite(snapshot.Run.EarnedCredits) ? Math.Max(0.0, snapshot.Run.EarnedCredits) : 0.0;
        if (earned > _achRunEarned)
        {
            double delta = earned - _achRunEarned;
            Achievements.Apply(svc => svc.RecordContractEarnedCredits(delta, second));
        }

        _achRunEarned = earned;
    }

    private void UpdateAchievementTradeDeltas(SimulationSnapshot snapshot, long second)
    {
        double profit = double.IsFinite(snapshot.Run.TradeProfitCredits)
            ? Math.Max(0.0, snapshot.Run.TradeProfitCredits)
            : 0.0;
        if (profit > _achRunProfitPeak)
        {
            double delta = profit - _achRunProfitPeak;
            Achievements.Apply(svc => svc.RecordTradeProfit(delta, second));
            RecordRankTradeProfit(delta, second);
            _achRunProfitPeak = profit;
        }

        Dictionary<int, int> now = new();
        CopyTradeCargo(snapshot, now);
        if (now.Count == 0 && _achTradeCargo.Count == 0)
        {
            return;
        }

        var quoteById = new Dictionary<int, CommodityQuote>();
        for (int i = 0; i < snapshot.Market.Count; i++)
        {
            CommodityQuote quote = snapshot.Market[i];
            quoteById[quote.CommodityId] = quote;
        }

        var ids = new HashSet<int>(now.Keys);
        foreach (int id in _achTradeCargo.Keys)
        {
            ids.Add(id);
        }

        foreach (int id in ids)
        {
            now.TryGetValue(id, out int current);
            _achTradeCargo.TryGetValue(id, out int previous);
            int diff = current - previous;
            if (diff == 0)
            {
                continue;
            }

            double volume = 0.0;
            if (quoteById.TryGetValue(id, out CommodityQuote? quote))
            {
                int price = diff > 0 ? quote.BuyPrice : quote.SellPrice;
                volume = Math.Abs(diff) * Math.Max(0, price);
            }

            int commodityId = id;
            double dealVolume = volume;
            Achievements.Apply(svc => svc.RecordTradeDeal(commodityId, dealVolume, second));
            RecordRankTradeDeal(second);
        }

        _achTradeCargo.Clear();
        foreach (KeyValuePair<int, int> pair in now)
        {
            _achTradeCargo[pair.Key] = pair.Value;
        }
    }

    private void UpdateAchievementWorldDeltas(SimulationSnapshot snapshot, long second)
    {
        if (snapshot.GalaxyIndex != _achGalaxyIndex || snapshot.SystemIndex != _achSystemIndex)
        {
            _achGalaxyIndex = snapshot.GalaxyIndex;
            _achSystemIndex = snapshot.SystemIndex;
            Achievements.Apply(svc => svc.RecordJump(1, second));
            RecordRankSystemVisited(second);
        }

        if (snapshot.DockedStation && !_achDocked)
        {
            Achievements.Apply(svc => svc.RecordDocking(1, second));
            RecordRankMegaStationDocked(second);
        }

        _achDocked = snapshot.DockedStation;

        if (snapshot.Landing.Phase == LandingPhase.Landed && _achLandingPhase != LandingPhase.Landed)
        {
            Achievements.Apply(svc => svc.RecordLanding(1, second));
            RecordRankPlanetLanded(second);
        }

        _achLandingPhase = snapshot.Landing.Phase;

        int evacuations = snapshot.Expedition?.Survival?.EvacuationCount ?? 0;
        if (evacuations > _achEvacuations)
        {
            int delta = evacuations - _achEvacuations;
            Achievements.Apply(svc => svc.RecordEvacuation(delta, second));
        }

        _achEvacuations = evacuations;

        int buffetOrders = snapshot.Buffet.OrdersHere + snapshot.Buffet.OrdersTakeaway;
        if (buffetOrders > _achBuffetOrders)
        {
            int delta = buffetOrders - _achBuffetOrders;
            Achievements.Apply(svc => svc.RecordBuffetVisit(delta, second));
        }

        _achBuffetOrders = buffetOrders;
        UpdateAchievementBlackHoleRam(second);
    }

    /// <summary>
    /// Учитывает попытки тарана чёрной дыры на полной скорости: симуляция фиксирует их детерминированно
    /// в момент контакта со звездой, а представление передаёт прирост в сервис достижений.
    /// </summary>
    /// <param name="second">Игровая секунда события.</param>
    private void UpdateAchievementBlackHoleRam(long second)
    {
        int attempts = CurrentBlackHoleRamAttempts();
        if (attempts > _achBlackHoleRams)
        {
            int delta = attempts - _achBlackHoleRams;
            Achievements.Apply(svc => svc.RecordBlackHoleRamTrick(delta, second));
        }

        _achBlackHoleRams = attempts;
    }

    /// <summary>
    /// Счётчик таранов чёрной дыры текущей авторитарной симуляции. Удалённый клиент не симулирует мир
    /// и получает ноль; в хосте и одиночной игре читается счётчик сервера/комнаты.
    /// </summary>
    private int CurrentBlackHoleRamAttempts()
    {
        if (_netMode == NetSessionMode.Client)
        {
            return 0;
        }

        return _netMode is NetSessionMode.HostingRelay or NetSessionMode.HostingDirect
            ? _netSession?.Host?.BlackHoleRamAttempts ?? 0
            : _server.BlackHoleRamAttempts;
    }

    private void CompleteAchievementRun(SimulationSnapshot snapshot, long second)
    {
        RunSnapshot run = snapshot.Run;
        int coopPlayers = 1;
        if (_netMode != NetSessionMode.Off && _netSession?.Lobby is { } lobby && lobby.Players.Count > 1)
        {
            coopPlayers = lobby.Players.Count;
        }

        RecognitionSeal seal = RecognitionSealCatalog.Evaluate(run);
        var summary = new RunSummary
        {
            RunIndex = run.RunIndex,
            RunSeed = run.RunSeed,
            Status = run.Status,
            ElapsedSeconds = run.ElapsedSeconds,
            EarnedCredits = run.EarnedCredits,
            MissionRewardCredits = run.MissionRewardCredits,
            TradeProfitCredits = run.TradeProfitCredits,
            RefuelSpentCredits = run.RefuelSpentCredits,
            MissionsCompleted = run.MissionsCompleted,
            MissionsFailed = run.MissionsFailed,
            MissionsExpired = run.MissionsExpired,
            MissionsAbandoned = run.MissionsAbandoned,
            ReputationDelta = run.ReputationDelta,
            CoopPlayers = coopPlayers,
            RecognitionSeals = seal.Awarded ? 1 : 0,
        };
        Achievements.Apply(svc => svc.CompleteRun(summary, second));
        if (run.ReputationDelta != 0)
        {
            int reputationDelta = run.ReputationDelta;
            Achievements.Apply(svc => svc.RecordReputationDelta(reputationDelta, second));
        }
    }

    private static void CopyTradeCargo(SimulationSnapshot snapshot, Dictionary<int, int> target)
    {
        target.Clear();
        if (snapshot.TradeCargo is null)
        {
            return;
        }

        foreach (KeyValuePair<int, int> pair in snapshot.TradeCargo)
        {
            if (pair.Value > 0)
            {
                target[pair.Key] = pair.Value;
            }
        }
    }
}
