using System;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Photo;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Visuals;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Gameplay.Photo;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using DarkSpace.UI.Overlays;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Фоторежим полёта (F10): заморозка одиночной симуляции, свободная камера из кабины или
// орбита вокруг процедурной модели корабля, экранные фильтры без внешних ассетов и
// сохранение PNG в user://screenshots без интерфейса, позы/рамки/галерея кадров сессии.
// Сеть не трогаем: в сети мир идёт дальше, блокируется только полётный ввод.
public partial class SystemFlightView
{
    private const int PhotoLayerIndex = 40;
    private const float PhotoExternalElevationBias = 0.26f;
    private const float PhotoExternalDistanceFactor = 2.0f;
    // Камера обзора корабля снаружи отходит минимум на 2.5 длины корпуса (50 м), чтобы 20-метровая
    // модель не проваливалась в near и не выглядела гигантской на фоне станции/планеты.
    private const float PhotoExternalDistanceInShipLengths = 2.5f;
    // Внешний вид фоторежима — витрина корабля: если 20-метровая модель с дистанции камеры
    // стала бы меньше этого углового диаметра, она показывается стилизованным силуэтом
    // ровно такого размера (не раздувается пропорционально near и не перекрывает планету).
    private const float PhotoMinShipAngularDegrees = 2.4f;
    private const float PhotoMinNear = 1.0e-5f;

    // Экранный шейдер фильтров фоторежима: без внешних ассетов, простые операции canvas_item,
    // совместимые с Compatibility/ANGLE и LowSpec (одна выборка/несколько для CRT).
    private const string PhotoFilterShaderCode = """
        shader_type canvas_item;

        uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;
        uniform int mode = 0;

        const float bayer[16] = float[16](
             0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
            12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
             3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
            15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0);

        void fragment() {
            vec2 uv = SCREEN_UV;
            vec3 col = texture(screen_texture, uv).rgb;
            if (mode == 1) {
                vec2 cell = floor(FRAGCOORD.xy / 2.0);
                vec2 puv = (cell * 2.0 + 0.5) * SCREEN_PIXEL_SIZE;
                col = texture(screen_texture, puv).rgb;
                int bx = int(mod(cell.x, 4.0));
                int by = int(mod(cell.y, 4.0));
                float threshold = bayer[by * 4 + bx] - 0.5;
                col = floor((col + threshold * (0.60 / 10.0)) * 10.0 + 0.5) / 10.0;
                col *= 1.0 - 0.14 * (0.5 + 0.5 * sin(cell.y * 3.14159265));
                vec2 v = uv - vec2(0.5);
                col *= 1.0 - 0.28 * clamp(dot(v, v) * 2.0, 0.0, 1.0);
            } else if (mode == 2) {
                float lum = dot(col, vec3(0.299, 0.587, 0.114));
                lum = clamp((lum - 0.5) * 1.16 + 0.5, 0.0, 1.0);
                col = vec3(lum) * vec3(0.94, 0.98, 1.04);
            } else if (mode == 3) {
                float lum = dot(col, vec3(0.299, 0.587, 0.114));
                col = vec3(lum) * vec3(1.07, 0.94, 0.74) + vec3(0.06, 0.03, 0.0);
            } else if (mode == 4) {
                float scan = 0.72 + 0.28 * step(0.5, fract(FRAGCOORD.y * 0.5));
                float shift = 1.3 * SCREEN_PIXEL_SIZE.x;
                vec3 r = texture(screen_texture, uv + vec2(shift, 0.0)).rgb;
                vec3 b = texture(screen_texture, uv - vec2(shift, 0.0)).rgb;
                col = vec3(r.r, col.g, b.b) * scan;
                vec2 v = uv - vec2(0.5);
                col *= 1.0 - 0.36 * clamp(dot(v, v) * 2.2, 0.0, 1.0);
            }

            COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
        }
        """;

    private CanvasLayer? _photoLayer;
    private PhotoModeOverlay? _photoOverlay;
    private PhotoFrameOverlay? _photoFrameOverlay;
    private ColorRect? _photoFilterRect;
    private ShaderMaterial? _photoFilterMaterial;
    private Node3D? _photoShipHolder;
    private bool _photoOpen;
    private bool _photoCaptureBusy;
    private int _photoCaptureSerial;
    private SimulationSnapshot? _lastPresentSnapshot;
    private SimulationSnapshot? _photoFrozenSnapshot;

    /// <summary>Открыт ли сейчас фоторежим полёта.</summary>
    private bool PhotoModeOpen => _photoOpen;

    /// <summary>Создаёт отдельный CanvasLayer фоторежима (фильтр + PS1-панель) и модель корабля для внешнего вида.</summary>
    private void SetupPhotoModeUi()
    {
        var layer = new CanvasLayer { Name = "PhotoModeLayer", Layer = PhotoLayerIndex };
        AddChild(layer);

        _photoFilterMaterial = new ShaderMaterial { Shader = new Shader { Code = PhotoFilterShaderCode } };
        _photoFilterMaterial.SetShaderParameter("mode", 0);
        _photoFilterRect = new ColorRect
        {
            Name = "PhotoFilter",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = _photoFilterMaterial,
            Visible = false,
        };
        layer.AddChild(_photoFilterRect);
        _photoFilterRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Оформление кадра (рамка/стикер/логотип/штамп позы) — остаётся видимым на время
        // скриншота, поэтому рисуется отдельным слоем НАД фильтром и ПОД панелью подсказок.
        _photoFrameOverlay = new PhotoFrameOverlay { Name = "PhotoFrame" };
        layer.AddChild(_photoFrameOverlay);
        _photoFrameOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _photoOverlay = new PhotoModeOverlay { Name = "PhotoOverlay" };
        layer.AddChild(_photoOverlay);
        _photoOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _photoOverlay.ExitRequested += () => ClosePhotoMode();
        _photoOverlay.CaptureRequested += OnPhotoCaptureRequested;
        _photoFrameOverlay.Bind(_photoOverlay.Style);

        // Галерея кадров сессии: сетка миниатюр, метаданные, текст публикации.
        var galleryPanel = new PhotoGalleryPanel { Name = "PhotoGallery" };
        layer.AddChild(galleryPanel);
        galleryPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        galleryPanel.Bind(_photoOverlay.Album);
        _photoOverlay.GalleryPanel = galleryPanel;
        _photoLayer = layer;

        // Процедурная «Утренняя Звезда» для внешнего вида: в обычном полёте скрыта.
        var holder = new Node3D { Name = "PhotoShip", Visible = false };
        AddChild(holder);
        DockedShipModel ship = DockedShipModel.Create(includeNameLabel: false);
        // Нос модели направлен вдоль -X; поворачиваем в -Z (вперёд корабля в полёте).
        ship.Root.RotationDegrees = new Vector3(0.0f, -90.0f, 0.0f);
        holder.AddChild(ship.Root);
        _photoShipHolder = holder;
    }

    /// <summary>Открывает фоторежим с корня полёта: скрывает HUD, замораживает одиночный мир и блокирует ввод полёта.</summary>
    private void OpenPhotoMode()
    {
        if (_photoOpen || _pauseOpen || _leaving || _warp.IsTransitioning || _dockedHubOpen || _summaryOpen
            || _netDisconnected || AnyModalOpen() || _photoOverlay is null || ShipInteriorOpen)
        {
            return;
        }

        SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
        if (latest is not null
            && (latest.Run.Status != RunStatus.Active || latest.Landing.Phase != LandingPhase.None || latest.Destroyed))
        {
            // В посадке/взлёте/на поверхности и после разрушения 3D-сцена скрыта — фоторежим не открываем.
            return;
        }

        _photoOpen = true;
        _flightInputSuppressed = false;
        SyncHudOverlayPolicy();
        ReleaseFlightControls();
        _exitHold.Reset();
        SetHoldVisuals(0f, string.Empty);
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _photoFrozenSnapshot = _lastPresentSnapshot ?? latest;

        // Игровой HUD/оверлеи скрываем целиком; фоторежим живёт на собственном CanvasLayer.
        _hudLayer.Visible = false;
        _photoOverlay.Open(_camera.Fov, _netMode != NetSessionMode.Off);
        if (_photoFrameOverlay is not null)
        {
            _photoFrameOverlay.Visible = true;
        }

        if (_photoFilterRect is not null)
        {
            _photoFilterRect.Visible = false;
        }

        if (_photoShipHolder is not null)
        {
            _photoShipHolder.Visible = false;
        }

        if (_photoLayer is not null)
        {
            _photoLayer.Visible = true;
        }

        Controls.Push(InputContext.PhotoMode);
        AudioDirector.PlayUi(UiCue.PanelOpen, -4f);
        Log.Info("SystemFlightView", $"Фоторежим открыт (режим сети: {_netMode}).");
    }

    /// <summary>Закрывает фоторежим и возвращает полётный HUD/контекст; при форсированном закрытии звук не играет.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели.</param>
    private void ClosePhotoMode(bool playSound = true)
    {
        if (!_photoOpen)
        {
            return;
        }

        _photoOpen = false;
        _photoCaptureBusy = false;
        _photoCaptureSerial++;
        _photoOverlay?.Close(playSound);
        SyncHudOverlayPolicy();
        if (_photoFrameOverlay is not null)
        {
            _photoFrameOverlay.Visible = false;
        }

        if (_photoFilterRect is not null)
        {
            _photoFilterRect.Visible = false;
        }

        if (_photoShipHolder is not null)
        {
            _photoShipHolder.Visible = false;
        }

        if (_hudLayer is not null)
        {
            _hudLayer.Visible = true;
        }

        if (Controls.In(InputContext.PhotoMode))
        {
            // Смена контекста взводит release-гейт: зажатый F9/Esc не откроет фото/паузу повторно.
            Controls.Pop(InputContext.PhotoMode);
        }

        if (_netMode == NetSessionMode.Off)
        {
            _accumulator = 0.0;
        }

        _flightInputSuppressed = false;
        _mouseDelta = Vector2.Zero;
        _mouseRotation = Vector3D.Zero;
        _photoFrozenSnapshot = null;
        if (playSound)
        {
            Log.Info("SystemFlightView", "Фоторежим закрыт: возврат в полёт.");
        }
    }

    /// <summary>Покадровое обслуживание фоторежима: синхронизация фильтра и камера в замороженной одиночной игре.</summary>
    /// <param name="delta">Шаг кадра, секунды.</param>
    private void UpdatePhotoMode(double delta)
    {
        if (!_photoOpen || _photoOverlay is null)
        {
            return;
        }

        SyncPhotoFilter();
        if (_netMode == NetSessionMode.Off)
        {
            // В сети сцену, HUD и камеру обновляет обычный конвейер _Process; в одиночке мир замер,
            // поэтому двигаем только фото-камеру от последнего показанного снимка.
            ApplyPhotoCameraSolo(_photoFrozenSnapshot ?? LatestSnapshot ?? _currSnapshot);
        }
    }

    private void SyncPhotoFilter()
    {
        if (_photoFilterRect is null || _photoFilterMaterial is null || _photoOverlay is null)
        {
            return;
        }

        PhotoFilter filter = _photoOverlay.Model.Filter;
        _photoFilterRect.Visible = _photoOpen && filter != PhotoFilter.Normal;
        _photoFilterMaterial.SetShaderParameter("mode", (int)filter);
    }

    /// <summary>Применяет фото-камеру в одиночной замороженной сцене (без шага симуляции).</summary>
    /// <param name="s">Последний показанный снимок мира.</param>
    private void ApplyPhotoCameraSolo(SimulationSnapshot? s)
    {
        if (s is null || _photoOverlay is null)
        {
            return;
        }

        Vector3 shipForward = ToGodot(s.Orientation.Rotate(ShipAxes.Forward));
        Vector3 up = ToGodot(s.Orientation.Rotate(ShipAxes.Up));
        Vector3 forward = shipForward;
        if (_dockCameraBlend > 0.0001f && _model.HasStation)
        {
            Vector3D toStation = _model.StationPosition(s.SimTime) - s.Position;
            if (toStation.Length > 1e-12)
            {
                Vector3 stationDirection = ToGodot(toStation.Normalized());
                float blend = _dockCameraBlend * _dockCameraBlend * (3.0f - (2.0f * _dockCameraBlend));
                forward = SlerpDirection(shipForward, stationDirection, blend);
            }
        }

        UpdateCameraClipping(s);
        TryApplyPhotoCamera(s, shipForward, up, forward);
    }

    /// <summary>
    /// Применяет камеру фоторежима поверх базового полёта: из кабины — свободный обзор из
    /// текущей позиции глаза, внешний вид — орбита вокруг процедурной модели корабля.
    /// Возвращает <see langword="true"/>, если камера уже выставлена фоторежимом.
    /// </summary>
    /// <param name="s">Снимок мира.</param>
    /// <param name="shipForward">Направление носа корабля в мировых осях сцены.</param>
    /// <param name="up">Верх корабля в мировых осях сцены.</param>
    /// <param name="forward">Направление взгляда базовой камеры (с учётом стыковки).</param>
    private bool TryApplyPhotoCamera(SimulationSnapshot s, Vector3 shipForward, Vector3 up, Vector3 forward)
    {
        if (!_photoOpen || _photoOverlay is null)
        {
            return false;
        }

        PhotoModeModel model = _photoOverlay.Model;
        _camera.Fov = Mathf.Clamp(model.Fov, PhotoModeCatalog.MinFov, PhotoModeCatalog.MaxFov);
        if (model.CameraView == PhotoCameraView.External)
        {
            Vector3 shipF = shipForward.LengthSquared() > 1e-10f ? shipForward.Normalized() : Vector3.Forward;
            Basis shipBasis = CameraBasis(shipF, up);
            float near = Mathf.Max(_camera.Near, PhotoMinNear);
            float elevation = Mathf.Clamp(model.Pitch + PhotoExternalElevationBias, -1.45f, 1.45f);
            Vector3 horizontal = (shipBasis.Z * Mathf.Cos(model.Yaw)) + (shipBasis.X * Mathf.Sin(model.Yaw));
            Vector3 offsetDir = ((horizontal * Mathf.Cos(elevation)) + (shipBasis.Y * Mathf.Sin(elevation))).Normalized();
            // В P 1 единица = 1 км, в O — 1 а.е.; физическая длина 20 м переводится в единицы полосы.
            double unitsPerKm = _currentBand == FlightRenderBand.Orbit ? 1.0 / FlightScaleBands.AuKm : 1.0;
            float minShipDistance = (float)(CosmicScale.ShipLengthKm * PhotoExternalDistanceInShipLengths * unitsPerKm);
            float distance = Mathf.Max(near * PhotoExternalDistanceFactor, minShipDistance);
            Vector3 cameraPosition = offsetDir * distance;
            Vector3 upRef = Mathf.Abs(offsetDir.Dot(Vector3.Up)) > 0.98f ? shipBasis.Y : Vector3.Up;
            Basis cameraBasis = CameraBasis(-offsetDir, upRef);
            _camera.GlobalTransform = new Transform3D(cameraBasis, cameraPosition);
            UpdatePhotoShipNode(shipBasis, cameraDistance: distance, visible: true);
            return true;
        }

        Basis baseBasis = CameraBasis(forward, up);
        Basis lookBasis = baseBasis * new Basis(Vector3.Up, -model.Yaw) * new Basis(Vector3.Right, model.Pitch);
        float eyeOffset = _currentBand == FlightRenderBand.Planet ? FlightScaleBands.PlanetEyeOffsetKm : 0f;
        Vector3 eye = (up * eyeOffset) + (baseBasis.Z * (DockCameraBackoffKm * _dockCameraBlend));
        _camera.GlobalTransform = new Transform3D(lookBasis, eye);
        UpdatePhotoShipNode(Basis.Identity, cameraDistance: 0f, visible: false);
        return true;
    }

    /// <summary>
    /// Ставит/прячет процедурную модель корабля для внешнего вида: физический масштаб 20 м
    /// (в единицах полосы: км в P, а.е. в O) с витринным минимумом углового размера
    /// <see cref="PhotoMinShipAngularDegrees"/>, чтобы силуэт не терялся на дистанции камеры.
    /// </summary>
    private void UpdatePhotoShipNode(Basis shipBasis, float cameraDistance, bool visible)
    {
        if (_photoShipHolder is null)
        {
            return;
        }

        if (!visible || !_photoOpen || _currentBand == FlightRenderBand.Landing)
        {
            _photoShipHolder.Visible = false;
            return;
        }

        double unitsPerKm = _currentBand == FlightRenderBand.Orbit ? 1.0 / FlightScaleBands.AuKm : 1.0;
        float physicalScale = (float)(CosmicScale.DockedShipModelScaleKmPerUnit * unitsPerKm);
        float scale = physicalScale;
        if (cameraDistance > 0f)
        {
            float halfAngleRad = PhotoMinShipAngularDegrees * 0.5f * (Mathf.Pi / 180f);
            float minLengthUnits = 2f * cameraDistance * Mathf.Tan(halfAngleRad);
            float minScale = minLengthUnits / (float)CosmicScale.DockedShipModelLengthUnits;
            scale = Mathf.Max(physicalScale, minScale);
        }

        _photoShipHolder.Visible = true;
        _photoShipHolder.Transform = new Transform3D(shipBasis.Scaled(Vector3.One * scale), Vector3.Zero);
    }

    /// <summary>
    /// Запрашивает скриншот: скрывает панель, ждёт отрисовки кадра (<c>frame_post_draw</c>),
    /// читает кадр вьюпорта и сохраняет PNG в <c>user://screenshots/</c> с уникальным именем.
    /// В headless не падает и не сохраняет пустой кадр — показывает сообщение.
    /// </summary>
    private async void OnPhotoCaptureRequested()
    {
        if (!_photoOpen || _photoOverlay is null || _photoCaptureBusy)
        {
            return;
        }

        if (IsPhotoHeadless())
        {
            _photoOverlay.EndCapture(false, "СКРИНШОТ НЕДОСТУПЕН В HEADLESS-РЕЖИМЕ");
            return;
        }

        _photoCaptureBusy = true;
        int serial = ++_photoCaptureSerial;
        _photoOverlay.BeginCapture();
        try
        {
            await ToSignal(RenderingServer.Singleton, "frame_post_draw");
        }
        catch (Exception ex)
        {
            Log.Warning("PhotoMode", $"Не удалось дождаться кадра для скриншота: {ex.Message}");
        }

        if (!IsInsideTree() || !_photoOpen || _photoOverlay is null || serial != _photoCaptureSerial)
        {
            return;
        }

        bool ok = false;
        string message = "НЕ УДАЛОСЬ СОХРАНИТЬ СКРИНШОТ";
        try
        {
            ViewportTexture? texture = GetViewport()?.GetTexture();
            Image? image = texture?.GetImage();
            if (image is null || image.IsEmpty())
            {
                message = "ПУСТОЙ КАДР — СКРИНШОТ НЕ СОХРАНЁН";
            }
            else
            {
                string absDir = ProjectSettings.GlobalizePath(PhotoModeCatalog.ScreenshotDirectory);
                DirAccess.MakeDirRecursiveAbsolute(absDir);
                DateTime now = DateTime.Now;
                string timestamp = now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                string displayTime = now.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
                string fileName = PhotoModeCatalog.BuildScreenshotFileName(
                    timestamp,
                    name => Godot.FileAccess.FileExists($"{PhotoModeCatalog.ScreenshotDirectory}/{name}")
                        || System.IO.File.Exists(System.IO.Path.Combine(absDir, name)));
                string absPath = System.IO.Path.Combine(absDir, fileName);
                Error save = image.SavePng(absPath);
                if (save == Error.Ok)
                {
                    ok = true;
                    message = $"СКРИНШОТ СОХРАНЁН: {fileName}";
                    Log.Info("PhotoMode", message);
                    RecordPhotoAlbumEntry(fileName, displayTime, _photoFrozenSnapshot ?? LatestSnapshot ?? _currSnapshot);
                }
                else
                {
                    Log.Warning("PhotoMode", $"Не удалось сохранить скриншот {absPath}: {save}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning("PhotoMode", $"Ошибка сохранения скриншота: {ex.Message}");
        }

        _photoCaptureBusy = false;
        if (IsInsideTree() && _photoOpen && _photoOverlay is not null && serial == _photoCaptureSerial)
        {
            _photoOverlay.EndCapture(ok, message);
            if (ok)
            {
                RecordAchievementPhoto();
            }
        }
    }

    private static bool IsPhotoHeadless() =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
        || OS.HasFeature("headless");

    /// <summary>
    /// Добавляет успешно сохранённый кадр в альбом сессии: место, время, сид мира, поза и стиль
    /// кадра. Метаданные живут только в памяти до выхода из полёта — PNG остаётся на диске.
    /// </summary>
    /// <param name="fileName">Имя сохранённого PNG.</param>
    /// <param name="timeLabel">Человекочитаемая метка времени от UI-слоя.</param>
    /// <param name="snapshot">Снимок мира на момент кадра.</param>
    private void RecordPhotoAlbumEntry(string fileName, string timeLabel, SimulationSnapshot? snapshot)
    {
        if (_photoOverlay is null)
        {
            return;
        }

        PhotoStyleState style = _photoOverlay.Style;
        var entry = new PhotoAlbumEntry(
            fileName,
            BuildPhotoPlace(snapshot),
            timeLabel,
            PhotoCaptionCatalog.Default,
            snapshot?.WorldSeed ?? 0UL,
            style.Pose,
            _photoOverlay.Model.Filter,
            style.Frame,
            style.Sticker,
            style.Logo,
            style.ShowPoseStamp);
        PhotoGalleryAddResult result = _photoOverlay.Album.TryAdd(entry);
        if (result != PhotoGalleryAddResult.Added)
        {
            Log.Warning("PhotoMode", $"Кадр не добавлен в альбом: {result}.");
        }
    }

    /// <summary>Строит место съёмки для метаданных: система и ближайший ориентир.</summary>
    /// <param name="snapshot">Снимок мира или <see langword="null"/>.</param>
    private string BuildPhotoPlace(SimulationSnapshot? snapshot)
    {
        string system = _model is not null && _model.BodyCount > 0
            ? _model.System.Name
            : snapshot?.SystemName ?? string.Empty;
        if (snapshot is null)
        {
            return PhotoAlbumCatalog.FormatPlace(system, null);
        }

        if (snapshot.DockedStation && !string.IsNullOrWhiteSpace(snapshot.StationName))
        {
            return PhotoAlbumCatalog.FormatPlace(system, "станция " + snapshot.StationName);
        }

        if (snapshot.Landing.BodyIndex >= 0 && _model is not null && snapshot.Landing.BodyIndex < _model.BodyCount)
        {
            return PhotoAlbumCatalog.FormatPlace(system, _model.Body(snapshot.Landing.BodyIndex).Planet.Name);
        }

        if (snapshot.TargetBodyIndex >= 0 && _model is not null && snapshot.TargetBodyIndex < _model.BodyCount)
        {
            return PhotoAlbumCatalog.FormatPlace(system, "курс на " + _model.Body(snapshot.TargetBodyIndex).Planet.Name);
        }

        return PhotoAlbumCatalog.FormatPlace(system, "открытый космос");
    }
}
