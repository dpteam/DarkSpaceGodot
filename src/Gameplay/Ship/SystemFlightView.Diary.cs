using System;
using DarkSpace.Core.Diary;
using DarkSpace.Core.Input;
using DarkSpace.Core.Rewards;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Дневник пилота в полёте: хост панели в HUD, горячая клавиша U, место записи из текущей системы
// и автозаписи из уже существующих событий мира (посадка, стыковка, прыжок, контракты).
// Снимок симуляции, digest и golden-регрессия не затрагиваются: летопись локальна.
public partial class SystemFlightView
{
    private DiaryHost? _diaryHost;
    private DiaryJournal? _diaryJournal;
    private bool _diaryBaseline;
    private bool _diaryWasDocked;
    private LandingPhase _diaryLandingPhase = LandingPhase.None;
    private int _diaryGalaxyIndex = -1;
    private int _diarySystemIndex = -1;
    private int _diaryMissionsCompleted;
    private int _diaryMissionsFailed;
    private string _diaryMissionKey = string.Empty;

    /// <summary>Дневник пилота открыт (ввод принадлежит панели).</summary>
    private bool DiaryOpen => _diaryHost is { IsOpen: true };

    /// <summary>Создаёт хост дневника в слое HUD и связывает его с паузой.</summary>
    private void SetupDiaryUi()
    {
        // Хост живёт на корне вида, а не в _hudLayer: доковый хаб и интерьер корабля целиком
        // скрывают HUD, и дневник из паузы этих режимов был бы невидим. Панель внутри хоста
        // рисуется своим CanvasLayer (DiaryHost.CanvasLayerIndex), поэтому порядок не зависит
        // от состава HUD.
        _diaryHost = new DiaryHost { Name = "Diary" };
        AddChild(_diaryHost);
        _diaryHost.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _diaryHost.Opened += OnDiaryOpened;
        _diaryHost.Closed += OnDiaryClosed;
        Achievements.Unlocked += OnDiaryAchievementUnlocked;

        if (_pauseMenu is not null)
        {
            _pauseMenu.Diary = _diaryHost;
        }

        if (_hubPauseMenu is not null)
        {
            _hubPauseMenu.Diary = _diaryHost;
        }
    }

    /// <summary>Привязывает дневник к мировому сиду рейса.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    private void ConfigureDiary(ulong worldSeed)
    {
        _diaryHost?.Configure(worldSeed);
        _diaryJournal = _diaryHost?.Journal;
        _diaryBaseline = false;
        _diaryMissionKey = string.Empty;
    }

    private void OnDiaryOpened()
    {
        ReleaseFlightControls();
        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        if (_interiorOpen)
        {
            // Панель дневника забирает ввод, но контекст остаётся ShipInterior: без явной
            // блокировки удержанные WASD продолжали бы идти по коридору под панелью.
            _interiorView?.SetInputBlocked(true);
        }

        SyncHudOverlayPolicy();
    }

    private void OnDiaryClosed()
    {
        if (_interiorOpen && !_interiorModel.PauseOpen)
        {
            // Пауза интерьера сама снимает блокировку в CloseShipInteriorPause.
            _interiorView?.SetInputBlocked(false);
        }

        SyncHudOverlayPolicy();
    }

    /// <summary>Добавляет автозапись об открытом достижении (событие уже существующей системы наград).</summary>
    /// <param name="definition">Открытое достижение.</param>
    private void OnDiaryAchievementUnlocked(AchievementDefinition definition)
    {
        if (_diaryJournal is null || definition is null || !IsInsideTree())
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot;
        SyncDiary(latest);
        _diaryJournal.AchievementUnlocked(
            definition.Id,
            definition.Title,
            latest is null ? 0L : GameSecond(latest.SimTime),
            BuildDiaryPlace(latest, -1));
    }

    /// <summary>Открывает дневник из полёта/бортового ПК и синхронизирует место записи.</summary>
    private void OpenDiaryPanel()
    {
        if (_diaryHost is null)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot;
        SyncDiary(latest);
        _diaryHost.Open();
    }

    /// <summary>Обновляет игровое время, место и автозаписи дневника по текущему снимку.</summary>
    /// <param name="snapshot">Последний целый снимок мира.</param>
    private void UpdateDiaryTracking(SimulationSnapshot? snapshot)
    {
        if (_diaryHost is null || snapshot is null)
        {
            return;
        }

        SyncDiary(snapshot);
        TrackDiaryEvents(snapshot);
    }

    private void SyncDiary(SimulationSnapshot? snapshot)
    {
        if (_diaryHost is null)
        {
            return;
        }

        long second = snapshot is null ? 0L : GameSecond(snapshot.SimTime);
        int bodyIndex = snapshot?.Landing.Phase == LandingPhase.Landed
            ? snapshot.Landing.BodyIndex
            : snapshot?.DockedBodyIndex ?? -1;
        _diaryHost.Sync(second, BuildDiaryPlace(snapshot, bodyIndex));
    }

    /// <summary>
    /// Пишет автозаписи по переходам состояния: посадка на планету, стыковка со станцией,
    /// прыжок в другую систему, подписанный/выполненный/проваленный контракт. Первый снимок
    /// задаёт базу, чтобы вход в игру не создавал записей задним числом.
    /// </summary>
    /// <param name="snapshot">Последний целый снимок мира.</param>
    private void TrackDiaryEvents(SimulationSnapshot snapshot)
    {
        if (_diaryJournal is null)
        {
            return;
        }

        long second = GameSecond(snapshot.SimTime);
        if (!_diaryBaseline)
        {
            _diaryBaseline = true;
            _diaryWasDocked = snapshot.DockedStation;
            _diaryLandingPhase = snapshot.Landing.Phase;
            _diaryGalaxyIndex = snapshot.GalaxyIndex;
            _diarySystemIndex = snapshot.SystemIndex;
            _diaryMissionsCompleted = snapshot.Run.MissionsCompleted;
            _diaryMissionsFailed = snapshot.Run.MissionsFailed;
            _diaryMissionKey = MissionKey(snapshot);
            return;
        }

        if (snapshot.GalaxyIndex != _diaryGalaxyIndex || snapshot.SystemIndex != _diarySystemIndex)
        {
            _diaryGalaxyIndex = snapshot.GalaxyIndex;
            _diarySystemIndex = snapshot.SystemIndex;
            string key = "system-" + snapshot.GalaxyIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + "-" + snapshot.SystemIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _diaryJournal.VisitLogged(key, snapshot.SystemName, second, BuildDiaryPlace(snapshot, -1));
        }

        if (snapshot.DockedStation && !_diaryWasDocked)
        {
            string station = string.IsNullOrWhiteSpace(snapshot.StationName) ? "станция" : snapshot.StationName;
            string key = "station-"
                + snapshot.GalaxyIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-"
                + snapshot.SystemIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-"
                + DiaryHookCatalog.CleanId(station);
            _diaryJournal.VisitLogged(key, station, second, BuildDiaryPlace(snapshot, snapshot.DockedBodyIndex));
        }

        _diaryWasDocked = snapshot.DockedStation;

        if (snapshot.Landing.Phase == LandingPhase.Landed && _diaryLandingPhase != LandingPhase.Landed)
        {
            int body = snapshot.Landing.BodyIndex;
            string name = body >= 0 && body < _model.BodyCount ? _model.Body(body).Planet.Name : "планета";
            string key = "planet-"
                + snapshot.GalaxyIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-"
                + snapshot.SystemIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + "-"
                + body.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _diaryJournal.PlanetVisited(key, name, second, BuildDiaryPlace(snapshot, body));
        }

        _diaryLandingPhase = snapshot.Landing.Phase;

        string missionKey = MissionKey(snapshot);
        if (!string.Equals(missionKey, _diaryMissionKey, StringComparison.Ordinal))
        {
            _diaryMissionKey = missionKey;
            if (snapshot.Mission is { Status: MissionStatus.Accepted } mission)
            {
                _diaryJournal.ContractSigned(
                    missionKey,
                    mission.Offer.Title,
                    second,
                    BuildDiaryPlace(snapshot, mission.Offer.TargetBodyIndex));
            }
        }

        if (snapshot.Run.MissionsCompleted > _diaryMissionsCompleted && snapshot.Mission is { } done)
        {
            _diaryJournal.ContractCompleted(
                MissionKey(snapshot),
                done.Offer.Title,
                second,
                BuildDiaryPlace(snapshot, done.Offer.TargetBodyIndex));
        }

        _diaryMissionsCompleted = snapshot.Run.MissionsCompleted;

        if (snapshot.Run.MissionsFailed > _diaryMissionsFailed)
        {
            _diaryJournal.ContractFailed(
                missionKey,
                snapshot.Mission?.Offer.Title ?? "контракт",
                second,
                BuildDiaryPlace(snapshot, snapshot.Mission?.Offer.TargetBodyIndex ?? -1));
        }

        _diaryMissionsFailed = snapshot.Run.MissionsFailed;
    }

    private static string MissionKey(SimulationSnapshot snapshot)
    {
        MissionState? mission = snapshot.Mission;
        if (mission is null)
        {
            return string.Empty;
        }

        return "contract-" + snapshot.SystemIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + "-" + mission.Offer.OfferIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private DiaryPlace BuildDiaryPlace(SimulationSnapshot? snapshot, int bodyIndex)
    {
        if (snapshot is null || snapshot.GalaxyIndex < 0 || snapshot.SystemIndex < 0)
        {
            return DiaryPlace.Empty;
        }

        int galaxy = Math.Min(snapshot.GalaxyIndex, DiaryPlace.MaxGalaxyIndex);
        int system = Math.Min(snapshot.SystemIndex, DiaryPlace.MaxSystemIndex);
        if (bodyIndex < 0 || bodyIndex >= _model.BodyCount || bodyIndex > DiaryPlace.MaxPlanetIndex)
        {
            return new DiaryPlace(galaxy, -1, system, -1, -1, systemName: snapshot.SystemName);
        }

        string planetName = _model.Body(bodyIndex).Planet.Name;
        return new DiaryPlace(
            galaxy,
            -1,
            system,
            bodyIndex,
            -1,
            systemName: snapshot.SystemName,
            planetName: planetName);
    }

    private static long GameSecond(double simTime)
        => double.IsFinite(simTime) && simTime > 0.0 ? (long)Math.Floor(simTime) : 0L;
}