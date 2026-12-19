using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Diagnostics;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Diagnostics;
using DarkSpace.UI.Input;
using DarkSpace.UI.Gameplay.Hub;
using DarkSpace.UI.Menus;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

public partial class SystemFlightView
{
    private Task _expeditionWrite = Task.CompletedTask;
    private long _checkpointRevision;
    private bool _checkpointFailed;
    private string? _checkpointWantedJson;
    private SaveHotkeyListener? _saveHotkeys;
    private SaveSlotsMode _saveSlotsMode = SaveSlotsMode.Load;
    private SaveTriggerState? _lastSaveTriggerState;
    private bool _loadRequested;

    // Прогулка меняет показатели каждый тик. Записываем итог при посадке в корабль или эвакуации.
    private void CheckpointExpedition(SimulationSnapshot snapshot)
    {
        EnsureSaveHotkeys();
        if (_netMode == NetSessionMode.Off && !snapshot.Expedition.Outside
            && snapshot.Expedition.Revision != _checkpointRevision)
        {
            QueueAutoSave(snapshot, "возврат на борт", announce: false);
        }
    }

    private async Task FlushExpeditionAsync()
    {
        // Выход из полёта (в т.ч. загрузка слота) всегда отдаёт верфи предрейсовый кошелёк:
        // иначе панель после загрузки читала бы кредиты уже освобождённой симуляции.
        DetachShipyardDockedWallet();
        if (_netMode != NetSessionMode.Off || _loadRequested)
        {
            return;
        }

        await _expeditionWrite;
        // Явный выход посреди вылазки тоже сохраняет добычу и выработку узлов одним файлом.
        if (_client.Latest is { } snapshot && (snapshot.Expedition.Outside || _checkpointFailed
            || snapshot.Expedition.Revision != _checkpointRevision
            || CaptureWantedJson() != _checkpointWantedJson))
        {
            QueueAutoSave(snapshot, "выход из игры", announce: false);
            await _expeditionWrite;
        }
    }

    /// <summary>
    /// Лениво поднимает слушатель F5/F9 и событийных автосейвов: он живёт отдельным узлом,
    /// чтобы клавиши ловились каждый кадр, а не только в кадр фиксированного шага симуляции.
    /// </summary>
    private void EnsureSaveHotkeys()
    {
        // Верфь в доковом хабе должна тратить кредиты смены: подключаем кошелёк до открытия панели.
        AttachShipyardDockedWallet();
        if (_saveHotkeys is not null || !IsInsideTree())
        {
            return;
        }

        _saveHotkeys = new SaveHotkeyListener { Name = "SaveHotkeys", Poll = SaveHotkeysTick };
        AddChild(_saveHotkeys);

        if (_pauseMenu is not null)
        {
            _pauseMenu.SlotMenuRequested += OnPauseSlotMenuRequested;
            _pauseMenu.SlotChosen += OnPauseSlotChosen;
        }
    }

    /// <summary>Ежекадровый опрос быстрых клавиш и событийных автосохранений (только одиночная игра).</summary>
    private void SaveHotkeysTick()
    {
        if (_netMode != NetSessionMode.Off || _leaving || _quitting || _loadRequested)
        {
            return;
        }

        SimulationSnapshot? snapshot = LatestSnapshot;
        if (snapshot is null)
        {
            return;
        }

        if (_pauseOpen)
        {
            // Панель паузы честно показывает, можно ли сохраняться прямо сейчас.
            _pauseMenu.SaveBlockDecision = EvaluateSavePolicy(snapshot);
            return;
        }

        if (_photoOpen || _dockedHubOpen || _warp.IsTransitioning)
        {
            return;
        }

        // События ловим и при открытой сводке/модалке: завершение смены и контракт — как раз такие события.
        UpdateAutoSaveTriggers(snapshot);

        if (_summaryOpen || AnyModalOpen() || ShipInteriorOpen)
        {
            return;
        }

        if (Controls.PressedOnce(InputAction.QuickSave))
        {
            QuickSave(snapshot);
        }
        else if (Controls.PressedOnce(InputAction.QuickLoad))
        {
            QuickLoad();
        }
    }

    private void UpdateAutoSaveTriggers(SimulationSnapshot snapshot)
    {
        var current = new SaveTriggerState(
            DockedStation: snapshot.DockedStation,
            Landed: snapshot.Landing.Phase == LandingPhase.Landed,
            DescentOrTakeoff: snapshot.Landing.Phase is LandingPhase.Descent or LandingPhase.Takeoff,
            SystemIndex: snapshot.SystemIndex,
            RunIndex: snapshot.Run.RunIndex,
            RunActive: snapshot.Run.Status == RunStatus.Active,
            MissionActive: snapshot.Mission is not null);

        if (_lastSaveTriggerState is { } previous)
        {
            SaveTrigger trigger = SavePolicy.DetectTrigger(previous, current);
            if (trigger != SaveTrigger.None)
            {
                QueueAutoSave(snapshot, SavePolicy.DescribeTrigger(trigger), announce: false);
            }
        }

        _lastSaveTriggerState = current;

        // «Спонтанный» сейв (Архитектор спас): детерминированная милость на фронте опасности.
        UpdateSpontaneousSave(snapshot);
    }

    // ------------------------------------------------------------------ Точки сохранения хаба

    /// <summary>
    /// Мост точек сохранения докового хаба: панель слотов в контроллере UI вызывает эти операции,
    /// а файл пишется тем же путём, что пауза и <c>F5</c> (<see cref="SaveSlotCatalog"/> + <see cref="GameSession"/>).
    /// </summary>
    private HubSaveBridge CreateHubSaveBridge() => new(OfferHubSaveAsync, WriteHubSaveAsync);

    /// <summary>Готовит панель слотов для точки сохранения (решение политики, слоты, слот под курсором).</summary>
    /// <param name="plan">План точки; причина записи применяется при записи слота (<see cref="WriteHubSaveAsync"/>).</param>
    private async Task<HubSaveOffer> OfferHubSaveAsync(SaveSitePlan plan)
    {
        _ = plan;
        GameSession session = GameContext.GetOrCreate();
        IReadOnlyList<SaveSlotMetadata> all = await session.Slots.ListAsync(includeLegacy: false);
        var writable = new List<SaveSlotMetadata>(SaveSlotLayout.ManualSlotCount + 1);
        foreach (SaveSlotMetadata meta in all)
        {
            if (meta.Slot.Kind is SaveSlotKind.Manual or SaveSlotKind.Quick)
            {
                writable.Add(meta);
            }
        }

        // В сети мир принадлежит хосту: панель честно объясняет отказ, как и полётная пауза.
        SaveDecision decision = HubSaveDecision();
        return new HubSaveOffer(decision, writable, SuggestSlot(writable, SaveSlotsMode.Save));
    }

    /// <summary>
    /// Пишет выбранный слот из точки сохранения хаба. Причина записи — из политики точки
    /// («храм · Тихий груз», «храм · чёрный ящик (атеист)», «терминал сохранения», «койка · короткий сон»).
    /// </summary>
    /// <param name="plan">План точки сохранения.</param>
    /// <param name="slot">Слот назначения (ручной или быстрое сохранение).</param>
    private async Task<HubSaveReport> WriteHubSaveAsync(SaveSitePlan plan, SaveSlotId slot)
    {
        if (_netMode != NetSessionMode.Off)
        {
            return HubSaveReport.Failed("СОХРАНЕНИЕ ДОСТУПНО ТОЛЬКО В ОДИНОЧНОЙ ИГРЕ");
        }

        if (LatestSnapshot is not { } snapshot)
        {
            return HubSaveReport.Failed("НЕТ СНИМКА МИРА · ПОВТОРИТЕ ЧЕРЕЗ СЕКУНДУ");
        }

        GameSession session = GameContext.GetOrCreate();
        try
        {
            SaveGame save = BuildProgressSave(snapshot, plan.Reason);
            SaveSlotMetadata meta = await Task.Run(() => session.SaveSlotAsync(slot, save));
            IReadOnlyList<SaveSlotMetadata> slots = await session.Slots.ListAsync(includeLegacy: false);
            return new HubSaveReport(true, $"СОХРАНЕНО: {meta.DisplayName} · {plan.MoodLine}", slots);
        }
        catch (Exception ex)
        {
            Log.Warning("SystemFlightView", $"Ошибка записи слота {slot} из точки сохранения: {ex.Message}");
            return HubSaveReport.Failed("НЕ УДАЛОСЬ СОХРАНИТЬ · ПРОВЕРЬТЕ МЕСТО НА ДИСКЕ");
        }
    }

    /// <summary>Решение политики для панели точки сохранения (сеть обрабатывается отдельно).</summary>
    private SaveDecision HubSaveDecision()
    {
        if (_netMode == NetSessionMode.Client)
        {
            return SaveDecision.Deny(
                SaveBlockReason.NetworkClient,
                "В сетевой игре мир сохраняет хост — клиент не пишет сохранения.");
        }

        if (_netMode is NetSessionMode.HostingRelay or NetSessionMode.HostingDirect)
        {
            return SaveDecision.Deny(
                SaveBlockReason.ServerOwnedWorld,
                "Мир сетевой комнаты живёт на сервере: серверные сохранения — следующая волна.");
        }

        // Точка сохранения — мирное место на станции; политика остаётся единой (критическое здоровье
        // после стыковки всё равно даст честный отказ с причиной).
        return EvaluateSavePolicy(LatestSnapshot);
    }

    /// <summary>Политика сохранения по текущему снимку (бой/погоня/посадка/опасность/сеть).</summary>
    private SaveDecision EvaluateSavePolicy(SimulationSnapshot? snapshot)
    {
        double health = snapshot?.Expedition.Survival.Health ?? 100.0;
        return SavePolicy.Evaluate(new SaveSituation(
            RunActive: snapshot?.Run.Status == RunStatus.Active,
            LandingManeuver: snapshot?.Landing.Phase is LandingPhase.Descent or LandingPhase.Takeoff,
            InCombat: false,
            UnderPursuit: false,
            ExpeditionOutside: snapshot?.Expedition.Outside ?? false,
            Health: health,
            OxygenSeconds: snapshot?.Expedition.Survival.OxygenSeconds ?? 600.0,
            RadiationDose: snapshot?.Expedition.Survival.RadiationDose ?? 0.0,
            ShipDestroyed: snapshot?.Destroyed ?? false,
            NetworkClient: _netMode == NetSessionMode.Client,
            NetworkHost: _netMode is NetSessionMode.HostingRelay or NetSessionMode.HostingDirect));
    }

    private void QuickSave(SimulationSnapshot snapshot)
    {
        DiagnosticsRuntime.RecordSave("Запрошено быстрое сохранение (F5).");
        SaveDecision decision = EvaluateSavePolicy(snapshot);
        if (!decision.Allowed)
        {
            DiagnosticsRuntime.RecordSave(
                "Быстрое сохранение отклонено: " + decision.Message,
                DiagnosticLevel.Warning);
            AudioDirector.PlayUi(UiCue.Denied);
            ShowMessage("СОХРАНЕНИЕ НЕВОЗМОЖНО: " + decision.Message.ToUpperInvariant());
            return;
        }

        GameSession session = GameContext.GetOrCreate();
        SaveGame save = BuildProgressSave(snapshot, "быстрое сохранение (F5)");
        AnnounceTts("save-quick", TtsPhrases.Saving, TtsPriority.Important, TtsCategory.Saves);
        _expeditionWrite = WriteQuickSaveAsync(_expeditionWrite, session, save);
    }

    /// <summary>F9: грузит быстрое сохранение, а если его нет — самый свежий слот.</summary>
    private async void QuickLoad()
    {
        if (_loadRequested || _leaving || _warp.IsTransitioning)
        {
            return;
        }

        if (_netMode != NetSessionMode.Off)
        {
            DiagnosticsRuntime.RecordSave(
                "Быстрая загрузка отклонена: доступна только в одиночной игре.",
                DiagnosticLevel.Warning);
            AudioDirector.PlayUi(UiCue.Denied);
            ShowMessage("ЗАГРУЗКА ДОСТУПНА ТОЛЬКО В ОДИНОЧНОЙ ИГРЕ");
            return;
        }

        // Резервируем загрузку сразу: повторный F9 не должен запускать вторую очередь.
        _loadRequested = true;
        DiagnosticsRuntime.RecordSave("Запрошена быстрая загрузка (F9).");
        GameSession session = GameContext.GetOrCreate();
        SaveSlotId? slot;
        try
        {
            slot = await session.Slots.FindQuickLoadSlotAsync();
        }
        catch (Exception ex)
        {
            _loadRequested = false;
            Log.Warning("SystemFlightView", $"Не удалось прочитать слоты: {ex.Message}");
            ShowMessage("ЗАГРУЗКА НЕ УДАЛАСЬ: ПРОВЕРЬТЕ ПАПКУ СОХРАНЕНИЙ");
            return;
        }

        if (slot is not { } target)
        {
            _loadRequested = false;
            AudioDirector.PlayUi(UiCue.Denied);
            ShowMessage("НЕТ СОХРАНЕНИЙ ДЛЯ БЫСТРОЙ ЗАГРУЗКИ");
            return;
        }

        await BeginLoadFromSlotAsync(target, alreadyReserved: true);
    }

    /// <summary>Запрашивает загрузку слота: меню загрузит его при возврате в главное меню.</summary>
    private async Task BeginLoadFromSlotAsync(SaveSlotId slot, bool alreadyReserved = false)
    {
        if (_leaving || _warp.IsTransitioning || (!alreadyReserved && _loadRequested))
        {
            return;
        }

        if (_netMode != NetSessionMode.Off)
        {
            _loadRequested = false;
            AudioDirector.PlayUi(UiCue.Denied);
            ShowMessage("ЗАГРУЗКА ДОСТУПНА ТОЛЬКО В ОДИНОЧНОЙ ИГРЕ");
            return;
        }

        _pauseMenu?.SetSlotsBusy(true);
        GameSession session = GameContext.GetOrCreate();
        SaveLoadResult probe = await session.Slots.LoadAsync(slot);
        if (probe.Status is not (SaveLoadStatus.Loaded or SaveLoadStatus.Recovered) || probe.Save is null)
        {
            _loadRequested = false;
            _pauseMenu?.SetSlotsBusy(false);
            AudioDirector.PlayUi(UiCue.Denied);
            ShowMessage("СЛОТ НЕ ЧИТАЕТСЯ: " + (probe.Error ?? "НЕТ ДАННЫХ"));
            return;
        }

        _loadRequested = true;
        session.PendingLoadSlot = slot;
        AnnounceTts("load-slot", TtsPhrases.Loading, TtsPriority.Important, TtsCategory.Saves);
        Log.Info("SystemFlightView", $"Загрузка слота {slot} из паузы/по F9.");
        if (_pauseMenu is not null)
        {
            _pauseMenu.SetSlotsBusy(false);
        }

        LeaveToMenu();
    }

    private void OnPauseSlotMenuRequested(SaveSlotsMode mode)
    {
        _ = OpenSaveSlotsAsync(mode);
    }

    private async Task OpenSaveSlotsAsync(SaveSlotsMode mode)
    {
        if (_pauseMenu is null || !_pauseOpen)
        {
            return;
        }

        if (mode == SaveSlotsMode.Load && _netMode != NetSessionMode.Off)
        {
            AudioDirector.PlayUi(UiCue.Denied);
            ShowMessage("ЗАГРУЗКА СЛОТОВ ДОСТУПНА ТОЛЬКО В ОДИНОЧНОЙ ИГРЕ");
            return;
        }

        _saveSlotsMode = mode;
        GameSession session = GameContext.GetOrCreate();
        SaveDecision decision = mode == SaveSlotsMode.Save
            ? EvaluateSavePolicy(LatestSnapshot)
            : SaveDecision.Allow;
        _pauseMenu.SaveBlockDecision = decision;

        IReadOnlyList<SaveSlotMetadata> slots;
        try
        {
            slots = await session.Slots.ListAsync(includeLegacy: false);
        }
        catch (Exception ex)
        {
            Log.Warning("SystemFlightView", $"Не удалось перечислить слоты: {ex.Message}");
            ShowMessage("СЛОТЫ НЕДОСТУПНЫ: ПРОВЕРЬТЕ ПАПКУ СОХРАНЕНИЙ");
            return;
        }

        // В режиме записи показываем только то, куда пишет игрок: ручные слоты и быстрое сохранение.
        if (mode == SaveSlotsMode.Save)
        {
            var writable = new List<SaveSlotMetadata>(SaveSlotLayout.ManualSlotCount + 1);
            foreach (SaveSlotMetadata meta in slots)
            {
                if (meta.Slot.Kind is SaveSlotKind.Manual or SaveSlotKind.Quick)
                {
                    writable.Add(meta);
                }
            }

            slots = writable;
        }

        // Пока читали слоты, пауза могла закрыться (сводка/потеря связи) — тогда панель не открываем.
        if (_pauseMenu is null || !_pauseOpen || _leaving)
        {
            return;
        }

        _pauseMenu.OpenSlots(mode, slots, decision, SuggestSlot(slots, mode));
    }

    private static SaveSlotId SuggestSlot(IReadOnlyList<SaveSlotMetadata> slots, SaveSlotsMode mode)
    {
        if (mode == SaveSlotsMode.Save)
        {
            foreach (SaveSlotMetadata meta in slots)
            {
                if (meta.Slot.Kind == SaveSlotKind.Manual && !meta.Exists)
                {
                    return meta.Slot;
                }
            }

            return SaveSlotId.Manual(1);
        }

        SaveSlotMetadata? newest = null;
        foreach (SaveSlotMetadata meta in slots)
        {
            if (meta.CanLoad && (newest is null || meta.SavedAtUtc > newest.SavedAtUtc))
            {
                newest = meta;
            }
        }

        return newest?.Slot ?? SaveSlotId.Auto(1);
    }

    private void OnPauseSlotChosen(SaveSlotId slot)
    {
        if (_saveSlotsMode == SaveSlotsMode.Save)
        {
            _ = SaveToSlotFromPauseAsync(slot);
            return;
        }

        _ = BeginLoadFromSlotAsync(slot);
    }

    private async Task SaveToSlotFromPauseAsync(SaveSlotId slot)
    {
        if (_pauseMenu is null)
        {
            return;
        }

        if (LatestSnapshot is not { } snapshot)
        {
            _pauseMenu.SetSlotNote("Нет снимка мира для записи.");
            return;
        }

        SaveDecision decision = EvaluateSavePolicy(snapshot);
        if (!decision.Allowed)
        {
            AudioDirector.PlayUi(UiCue.Denied);
            _pauseMenu.SetSlotNote("СОХРАНЕНИЕ НЕДОСТУПНО: " + decision.Message);
            return;
        }

        GameSession session = GameContext.GetOrCreate();
        SaveGame save = BuildProgressSave(snapshot, slot.Kind == SaveSlotKind.Quick
            ? "быстрое сохранение (панель)"
            : "ручное сохранение");

        _pauseMenu.SetSlotsBusy(true);
        try
        {
            SaveSlotMetadata meta = await Task.Run(() => session.SaveSlotAsync(slot, save));
            IReadOnlyList<SaveSlotMetadata> slots = await session.Slots.ListAsync(includeLegacy: false);
            _pauseMenu.UpdateSlots(slots);
            _pauseMenu.SetSlotNote($"СОХРАНЕНО: {meta.DisplayName}");
            AudioDirector.PlayUi(UiCue.Confirm);
            AnnounceTts("save-slot-done", TtsPhrases.Saved, TtsPriority.Important, TtsCategory.Saves);
            Log.Info("SystemFlightView", $"Сохранено в слот {slot} ({meta.SystemName}).");
        }
        catch (Exception ex)
        {
            Log.Warning("SystemFlightView", $"Ошибка записи слота {slot}: {ex.Message}");
            _pauseMenu.SetSlotNote("НЕ УДАЛОСЬ СОХРАНИТЬ: ПРОВЕРЬТЕ МЕСТО НА ДИСКЕ");
            AudioDirector.PlayUi(UiCue.Denied);
            AnnounceTts("save-slot-failed", TtsPhrases.SaveFailed, TtsPriority.Critical, TtsCategory.Saves);
        }
        finally
        {
            _pauseMenu.SetSlotsBusy(false);
        }
    }

    private SaveGame BuildProgressSave(SimulationSnapshot snapshot, string reason)
    {
        GameSession session = GameContext.GetOrCreate();
        // Розыск — локальное presentation-состояние: пишем его аддитивным блоком SaveGame.Wanted.
        session.PendingWantedJson = CaptureWantedJson();
        _checkpointWantedJson = session.PendingWantedJson;
        // Прогресс путешествий — аддитивный блок SaveGame.Travel (технология, топливо, анлоки).
        session.PendingTravelJson = _travelProgress?.ToJson();
        // Снимок вылазки снимается на потоке симуляции; в фон уходит только запись файла.
        ExpeditionSaveState expedition = _server.CaptureExpeditionSave();
        // Гараж верфи — аддитивный блок SaveGame.Shipyard: купленные корабли, активный и износ.
        return session.CaptureProgress(
            expedition,
            snapshot.Credits,
            meta => FillSaveMetadata(meta, snapshot, reason),
            GameContext.CaptureShipyardSave());
    }

    private void FillSaveMetadata(SaveMetadata meta, SimulationSnapshot snapshot, string reason)
    {
        meta.GalaxyIndex = snapshot.GalaxyIndex;
        meta.SystemIndex = snapshot.SystemIndex;
        meta.SystemName = snapshot.SystemName ?? string.Empty;
        meta.StationName = string.IsNullOrWhiteSpace(snapshot.StationName)
            ? _model?.Station?.Name ?? string.Empty
            : snapshot.StationName;
        meta.PlanetIndex = snapshot.Landing.BodyIndex;
        meta.PlanetName = PlanetNameFor(snapshot.Landing.BodyIndex);
        meta.PlayTimeSeconds = snapshot.SimTime;
        meta.Credits = snapshot.Credits;
        meta.ShiftNumber = snapshot.Run.RunIndex + 1;
        meta.SnapshotFormat = SnapshotDigest.FormatVersion;
        meta.SnapshotDigest = DigestOf(snapshot);
        meta.Reason = reason;
    }

    private string PlanetNameFor(int bodyIndex)
    {
        if (bodyIndex < 0 || _model is null || bodyIndex >= _model.BodyCount)
        {
            return string.Empty;
        }

        return _model.Body(bodyIndex).Planet.Name ?? string.Empty;
    }

    private static string DigestOf(SimulationSnapshot snapshot)
    {
        try
        {
            return SnapshotDigest.Compute(snapshot);
        }
        catch (ArgumentException)
        {
            // NaN/Infinity в снимке — метаданные без отпечатка, сохранение всё равно пишем.
            return string.Empty;
        }
    }

    private void QueueAutoSave(SimulationSnapshot snapshot, string reason, bool announce)
    {
        EnsureSaveHotkeys();
        _checkpointRevision = snapshot.Expedition.Revision;
        GameSession session = GameContext.GetOrCreate();
        SaveGame save = BuildProgressSave(snapshot, reason);
        _expeditionWrite = WriteAutoSaveAsync(_expeditionWrite, session, save, announce);
    }

    private async Task WriteAutoSaveAsync(Task previous, GameSession session, SaveGame save, bool announce)
    {
        // Быстрые перемещения стаков не должны писать одновременно в один временный файл.
        await previous;
        try
        {
            SaveSlotMetadata meta = await Task.Run(() => session.AutoSaveAsync(save, save.Metadata.Reason));
            _checkpointFailed = false;
            if (announce && !_leaving && GodotObject.IsInstanceValid(this) && IsInsideTree())
            {
                ShowMessage($"СОХРАНЕНО · {meta.DisplayName}");
            }
        }
        catch (Exception ex)
        {
            _checkpointFailed = true;
            Log.Warning("SystemFlightView", $"Ошибка автосохранения: {ex.Message}");
            if (!_leaving && GodotObject.IsInstanceValid(this) && IsInsideTree())
            {
                ShowMessage("Не удалось сохранить вылазку. Проверьте место на диске.");
            }
        }
    }

    private async Task WriteQuickSaveAsync(Task previous, GameSession session, SaveGame save)
    {
        await previous;
        try
        {
            SaveSlotMetadata meta = await Task.Run(() => session.QuickSaveAsync(save));
            _checkpointFailed = false;
            if (!_leaving && GodotObject.IsInstanceValid(this) && IsInsideTree())
            {
                AudioDirector.PlayUi(UiCue.Confirm);
                ShowMessage($"БЫСТРОЕ СОХРАНЕНИЕ · {meta.DisplayName}");
                AnnounceTts("save-quick-done", TtsPhrases.Saved, TtsPriority.Important, TtsCategory.Saves);
            }
        }
        catch (Exception ex)
        {
            _checkpointFailed = true;
            Log.Warning("SystemFlightView", $"Ошибка быстрого сохранения: {ex.Message}");
            if (!_leaving && GodotObject.IsInstanceValid(this) && IsInsideTree())
            {
                AudioDirector.PlayUi(UiCue.Denied);
                ShowMessage("НЕ УДАЛОСЬ СОХРАНИТЬ: ПРОВЕРЬТЕ МЕСТО НА ДИСКЕ");
                AnnounceTts("save-quick-failed", TtsPhrases.SaveFailed, TtsPriority.Critical, TtsCategory.Saves);
            }
        }
    }

    /// <summary>
    /// Узел-слушатель: опрашивает F5/F9 и переходы фаз каждый кадр, независимо от фиксированного
    /// шага симуляции (на 144 Гц кадры без шага иначе теряли бы фронт нажатия).
    /// </summary>
    private sealed partial class SaveHotkeyListener : Node
    {
        /// <summary>Опрос; вызывает вид полёта каждую кадровую итерацию.</summary>
        public Action? Poll { get; init; }

        /// <inheritdoc />
        public override void _Process(double delta) => Poll?.Invoke();
    }
}