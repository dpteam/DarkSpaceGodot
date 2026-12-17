using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Audio.Tts;
using DarkSpace.Core.Landing;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Audio;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Menus;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Интеграция TTS Phase 1 в полёт: очередь озвучки, субтитры, уведомления симуляции,
// переходы стыковки/посадки/взлёта, достижения, ведение и точки сохранения. Симуляция,
// снимок, digest и golden не меняются: всё это presentation-слой поверх готовых событий.
public partial class SystemFlightView
{
    private const double TtsSettingsPollSeconds = 0.25;
    private const double TtsGuidanceCooldownSeconds = 12.0;

    private TtsService? _tts;
    private SubtitleOverlay? _subtitleOverlay;
    private long _lastTtsNoticeId = -1;
    private bool _ttsHasSample;
    private bool _ttsPrevDocked;
    private LandingPhase _ttsPrevLandingPhase = LandingPhase.None;
    private int _ttsPrevSystemIndex = -1;
    private int _ttsPrevRunIndex = -1;
    private float _ttsSettingsPoll;
    private double _ttsGuidanceCooldown;
    private string _ttsLastGuidance = string.Empty;
    private bool _ttsAchievementSubscribed;

    /// <summary>Создаёт оверлей субтитров и сервис озвучки в слое HUD.</summary>
    private void SetupTtsUi()
    {
        SettingsStore.EnsureLoaded();
        _subtitleOverlay = new SubtitleOverlay { Name = "Subtitles", Visible = false };
        _hudLayer.AddChild(_subtitleOverlay);
        _subtitleOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if (_pauseMenu is not null)
        {
            _hudLayer.MoveChild(_subtitleOverlay, _pauseMenu.GetIndex());
        }

        _tts = new TtsService { Name = "TtsService" };
        AddChild(_tts);
        _tts.Configure(SettingsStore.Current, _worldSeed, _subtitleOverlay);
        if (!_ttsAchievementSubscribed)
        {
            Achievements.Unlocked += OnTtsAchievementUnlocked;
            _ttsAchievementSubscribed = true;
        }

        Log.Info(
            "TTS",
            $"сервис озвучки создан: режим {SettingsStore.Current.Tts.Mode}, "
            + $"язык {SettingsStore.Current.Tts.Language}.");
    }

    /// <summary>Отписывает сервис от достижений при выходе из сцены полёта.</summary>
    private void TeardownTts()
    {
        if (!_ttsAchievementSubscribed)
        {
            return;
        }

        Achievements.Unlocked -= OnTtsAchievementUnlocked;
        _ttsAchievementSubscribed = false;
        _tts = null;
        _subtitleOverlay = null;
    }

    /// <summary>
    /// Продвигает озвучку: перечитывает настройки, глушит очередь на паузе/в модалках,
    /// кормит сервис новыми уведомлениями и переходами состояния.
    /// </summary>
    /// <param name="delta">Кадровое время, с.</param>
    private void UpdateTts(double delta)
    {
        if (_tts is null)
        {
            return;
        }

        _ttsSettingsPoll -= (float)delta;
        if (_ttsSettingsPoll <= 0f)
        {
            _ttsSettingsPoll = (float)TtsSettingsPollSeconds;
            _tts.ApplySettings(SettingsStore.Current);
        }

        SimulationSnapshot? snapshot = LatestSnapshot ?? _currSnapshot;
        bool menuOverlay = _pauseOpen || _photoOpen || _summaryOpen || ShipInteriorOpen || _leaving
            || _netDisconnected || _warp.IsTransitioning
            || (AnyModalOpen() && !_dockedHubOpen);
        _tts.SetSuppressed(menuOverlay);
        bool overloaded = _pauseOpen || _surfaceWalking
            || (snapshot is not null && snapshot.Landing.Phase is LandingPhase.Descent or LandingPhase.Takeoff);
        _tts.SetOverloaded(overloaded);
        _tts.SetWorldSeed(_worldSeed);
        _tts.Update(delta);
        _ttsGuidanceCooldown = Math.Max(0.0, _ttsGuidanceCooldown - delta);

        if (snapshot is null)
        {
            return;
        }

        // Новая смена в той же сцене начинает нумерацию уведомлений заново — сбрасываем baseline,
        // иначе первые события рейса были бы отброшены как «старые».
        if (_ttsHasSample && snapshot.Run.RunIndex != _ttsPrevRunIndex)
        {
            _ttsHasSample = false;
        }

        if (!_ttsHasSample)
        {
            _ttsHasSample = true;
            _lastTtsNoticeId = snapshot.Notices is { Count: > 0 } initial ? initial[^1].Id : -1;
            _ttsPrevDocked = snapshot.DockedStation;
            _ttsPrevLandingPhase = snapshot.Landing.Phase;
            _ttsPrevSystemIndex = snapshot.SystemIndex;
            _ttsPrevRunIndex = snapshot.Run.RunIndex;
            return;
        }

        FeedTtsNotices(snapshot);
        AnnounceTtsTransitions(snapshot);
    }

    /// <summary>
    /// Ставит в очередь новые уведомления симуляции. Первый снимок задаёт базу, чтобы не
    /// прочитать историю событий при входе в игру.
    /// </summary>
    /// <param name="snapshot">Последний целый снимок.</param>
    private void FeedTtsNotices(SimulationSnapshot snapshot)
    {
        IReadOnlyList<SimulationNotice>? notices = snapshot.Notices;
        if (notices is null || notices.Count == 0)
        {
            return;
        }

        for (int i = 0; i < notices.Count; i++)
        {
            SimulationNotice notice = notices[i];
            if (notice.Id <= _lastTtsNoticeId)
            {
                continue;
            }

            _lastTtsNoticeId = notice.Id;
            AnnounceTts(
                TtsNoticePolicy.KeyFor(notice),
                notice.Text,
                TtsNoticePolicy.PriorityFor(notice.Kind, notice.Code),
                TtsNoticePolicy.CategoryFor(notice.Kind, notice.Code));
        }
    }

    /// <summary>Озвучивает переходы стыковки, посадки, взлёта и смены системы.</summary>
    /// <param name="snapshot">Последний целый снимок.</param>
    private void AnnounceTtsTransitions(SimulationSnapshot snapshot)
    {
        if (snapshot.DockedStation != _ttsPrevDocked)
        {
            AnnounceTts(
                snapshot.DockedStation ? "dock-complete" : "undock",
                snapshot.DockedStation ? TtsPhrases.Docked : TtsPhrases.Undocked,
                TtsPriority.Important,
                TtsCategory.FlightImportant);
            _ttsPrevDocked = snapshot.DockedStation;
        }

        LandingPhase phase = snapshot.Landing.Phase;
        if (phase != _ttsPrevLandingPhase)
        {
            if (phase == LandingPhase.Descent)
            {
                AnnounceTts("landing-start", TtsPhrases.LandingStarted, TtsPriority.Important, TtsCategory.FlightImportant);
            }
            else if (phase == LandingPhase.Landed && _ttsPrevLandingPhase == LandingPhase.Descent)
            {
                AnnounceTts("landing-complete", TtsPhrases.Landed, TtsPriority.Important, TtsCategory.FlightImportant);
            }
            else if (phase == LandingPhase.Takeoff)
            {
                AnnounceTts("takeoff-start", TtsPhrases.TakeoffStarted, TtsPriority.Important, TtsCategory.FlightImportant);
            }
            else if (phase == LandingPhase.None && _ttsPrevLandingPhase == LandingPhase.Takeoff)
            {
                AnnounceTts("takeoff-complete", TtsPhrases.TakeoffComplete, TtsPriority.Important, TtsCategory.FlightImportant);
            }

            _ttsPrevLandingPhase = phase;
        }

        if (_ttsPrevSystemIndex >= 0 && snapshot.SystemIndex != _ttsPrevSystemIndex)
        {
            string name = string.IsNullOrWhiteSpace(snapshot.SystemName) ? "система" : snapshot.SystemName;
            AnnounceTts("system-enter", $"Вход в систему {name}.", TtsPriority.Important, TtsCategory.FlightImportant);
        }

        _ttsPrevSystemIndex = snapshot.SystemIndex;
    }

    /// <summary>Озвучивает шаг ведения при смене цели/инструкции (не чаще кулдауна).</summary>
    /// <param name="state">Состояние ведения из чистого ядра.</param>
    private void AnnounceGuidanceStep(GuidanceState state)
    {
        if (_tts is null || !SettingsStore.Current.Tts.AnnounceGuidance)
        {
            return;
        }

        string step = string.IsNullOrWhiteSpace(state.StepTitle) ? state.BarText : state.StepTitle;
        if (string.IsNullOrWhiteSpace(step))
        {
            _ttsLastGuidance = string.Empty;
            return;
        }

        if (string.Equals(step, _ttsLastGuidance, StringComparison.Ordinal) || _ttsGuidanceCooldown > 0.0)
        {
            return;
        }

        _ttsLastGuidance = step;
        _ttsGuidanceCooldown = TtsGuidanceCooldownSeconds;
        AnnounceTts("guidance", TtsPhrases.Step(step), TtsPriority.Important, TtsCategory.Guidance);
    }

    /// <summary>Ставит готовую фразу в очередь озвучки.</summary>
    /// <param name="key">Ключ дедупликации.</param>
    /// <param name="text">Русский текст.</param>
    /// <param name="priority">Приоритет.</param>
    /// <param name="category">Категория TTS для расширенных настроек.</param>
    /// <param name="alienText">Инопланетный оригинал (необязательно).</param>
    private void AnnounceTts(
        string key,
        string? text,
        TtsPriority priority,
        TtsCategory category,
        string? alienText = null)
    {
        if (_tts is null || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _tts.Announce(new TtsAnnouncement(key, text, priority, alienText, category));
    }

    private void OnTtsAchievementUnlocked(AchievementDefinition definition)
    {
        if (definition is null)
        {
            return;
        }

        AnnounceTts(
            "achievement:" + definition.Id,
            TtsPhrases.Achievement(definition.Title),
            TtsPriority.Important,
            TtsCategory.Achievements);
    }
}
