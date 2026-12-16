using System;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;

namespace DarkSpace.Gameplay.Ship;

// «Спонтанный» сейв «Архитектор спас»: детерминированная милость на фронте опасности
// (погоня/здоровье/опасная посадка/вылазка/бой), а не в момент провала. Пишется в автослот
// с особой причиной; правила и шансы — в DarkSpace.Core.Data.Save.SpontaneousSavePolicy.
public partial class SystemFlightView
{
    private SpontaneousSaveState? _lastSpontaneousState;
    private int _spontaneousOccasion;
    private int _lastSpontaneousShift = -1;
    private double _lastSpontaneousSimTime = double.NaN;
    private int _spontaneousCount;

    /// <summary>
    /// Сколько раз «Архитектор спас» уже срабатывал в этой сессии (диагностика/HUD-стенды).
    /// </summary>
    public int SpontaneousSaveCount => _spontaneousCount;

    /// <summary>
    /// Сравнивает кадры опасности и, если правила разрешают, пишет «спонтанный» сейв в автослот
    /// с причиной «спонтанный сейв (Архитектор спас) · …».
    /// </summary>
    /// <remarks>
    /// <para>
    /// Вызывается каждый кадр из событийных автосейвов (только одиночная игра). Фронт опасности
    /// ловится по смене флагов, поэтому повторные кадры того же события ничего не пишут; номер
    /// случая растёт на каждом фронте, а бросок детерминирован от мирового сида, смены и номера.
    /// </para>
    /// <para>
    /// Политика отказов <see cref="SavePolicy"/> не меняется: ручное сохранение в бою/погоне
    /// по-прежнему запрещено, «спонтанный» сейв — отдельная милость, которая пишет состояние
    /// в момент начала опасности (то есть практически «до» неё) и даёт время уйти.
    /// </para>
    /// </remarks>
    /// <param name="snapshot">Актуальный снимок мира.</param>
    private void UpdateSpontaneousSave(SimulationSnapshot snapshot)
    {
        if (_netMode != NetSessionMode.Off)
        {
            return;
        }

        SpontaneousSaveState current = BuildSpontaneousState(snapshot);
        if (_lastSpontaneousState is not { } previous)
        {
            _lastSpontaneousState = current;
            return;
        }

        PlayerProfileStore.EnsureLoaded();
        bool hasCross = SaveSitePolicy.HasCross(PlayerProfileStore.Current.CrossId);
        int shiftNumber = snapshot.Run.RunIndex + 1;
        SpontaneousSaveDecision decision = SpontaneousSavePolicy.Evaluate(
            previous,
            current,
            hasCross,
            _worldSeed,
            shiftNumber,
            _spontaneousOccasion,
            snapshot.SimTime,
            _lastSpontaneousShift,
            _lastSpontaneousSimTime);

        _lastSpontaneousState = current;
        if (decision.Cause == SpontaneousSaveCause.None)
        {
            return;
        }

        // Каждый распознанный фронт опасности — новый номер случая: тот же бросок не повторяется.
        _spontaneousOccasion++;
        if (!decision.Trigger)
        {
            return;
        }

        _lastSpontaneousShift = shiftNumber;
        _lastSpontaneousSimTime = snapshot.SimTime;
        _spontaneousCount++;
        QueueAutoSave(snapshot, decision.Reason, announce: false);
        AudioDirector.PlayUi(UiCue.Confirm);
        ShowMessage(decision.Message);
        Log.Info(
            "SystemFlightView",
            $"Спонтанный сейв ({SpontaneousSavePolicy.DescribeCause(decision.Cause)}) до опасности: шанс {decision.Chance:0.00}, смена {shiftNumber}.");
    }

    /// <summary>Собирает флаги опасности для <see cref="SpontaneousSavePolicy"/>.</summary>
    /// <param name="snapshot">Актуальный снимок мира.</param>
    private SpontaneousSaveState BuildSpontaneousState(SimulationSnapshot snapshot)
    {
        int bodyIndex = snapshot.Landing.BodyIndex;
        PlanetType planet = PlanetType.Desert;
        if (bodyIndex >= 0 && _model is not null && bodyIndex < _model.BodyCount)
        {
            planet = _model.Body(bodyIndex).Planet.Type;
        }

        return new SpontaneousSaveState(
            RunActive: snapshot.Run.Status == RunStatus.Active,
            InCombat: false,
            UnderPursuit: _wantedModel?.Chase == true,
            Health: snapshot.Expedition.Survival.Health,
            Landed: snapshot.Landing.Phase == LandingPhase.Landed,
            DangerousLanding: planet is PlanetType.Toxic or PlanetType.Volcanic or PlanetType.Radioactive,
            ExpeditionOutside: snapshot.Expedition.Outside,
            OxygenSeconds: snapshot.Expedition.Survival.OxygenSeconds,
            RadiationDose: snapshot.Expedition.Survival.RadiationDose);
    }
}