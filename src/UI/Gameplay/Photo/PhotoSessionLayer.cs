using System;
using System.Globalization;
using DarkSpace.Audio;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Data;
using DarkSpace.Core.Input;
using DarkSpace.Core.Photo;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay.Photo;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Фотосессия вне полёта: тот же PS1-оверлей, фильтры, рамка, позы и альбом, что в полёте,
/// но камера ставится вокруг текущей сцены (станция, поверхность, интерьер корабля).
/// </summary>
/// <remarks>
/// <para>
/// Отдельная <see cref="CanvasLayer"/> не создаёт новых сцен и не меняет мир (AGENT §3.2):
/// это presentation-адаптер к уже идущей непрерывной сцене. Ввод захватывает
/// <see cref="InputContext.PhotoMode"/> поверх контекста прогулки; HUD владельца скрывается
/// на время кадра.
/// </para>
/// <para>
/// Камера: «кабина» — свободный обзор из текущей позы, «внешний» — орбита вокруг
/// <see cref="IPhotoSessionHost.PhotoSubjectPosition"/> (yaw/pitch, подъём/спуск). Зум — FOV,
/// фильтр — общий экранный шейдер <see cref="PhotoFilterShader"/>. Скриншот сохраняется в
/// <c>user://screenshots</c> и попадает в общий альбом сессии (<see cref="PhotoAlbumSession"/>)
/// с местом, временем и сидом мира.
/// </para>
/// </remarks>
public partial class PhotoSessionLayer : CanvasLayer
{
    /// <summary>Слой поверх HUD станции/полёта/интерьера, но ниже порталов меню.</summary>
    public const int LayerIndex = 42;

    private PhotoModeOverlay? _overlay;
    private PhotoFrameOverlay? _frameOverlay;
    private PhotoGalleryPanel? _galleryPanel;
    private ColorRect? _filterRect;
    private ShaderMaterial? _filterMaterial;
    private IPhotoSessionHost? _host;
    private PhotoSessionContext _context;
    private bool _open;
    private bool _captureBusy;
    private int _captureSerial;

    /// <summary>Открыта ли фотосессия.</summary>
    public bool IsOpen => _open;

    /// <summary>Контекст, в котором открыта фотосессия.</summary>
    public PhotoSessionContext Context => _context;

    /// <summary>Фотосессия закрылась (обычный выход или принудительный <see cref="Dismiss"/>).</summary>
    public event Action? Closed;

    /// <inheritdoc />
    public override void _Ready()
    {
        Layer = LayerIndex;
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        EnsureBuilt();
    }

    /// <summary>
    /// Открывает фотосессию поверх текущей сцены: скрывает HUD владельца, поднимает
    /// <see cref="InputContext.PhotoMode"/> и включает оверлей/фильтр.
    /// </summary>
    /// <param name="context">Контекст съёмки (станция/поверхность/интерьер).</param>
    /// <param name="host">Сцена-владелец с камерой и метаданными.</param>
    /// <param name="networked">Идёт ли сетевая сессия (симуляция не встаёт).</param>
    /// <returns><see langword="true"/>, если фотосессия открылась.</returns>
    public bool Open(PhotoSessionContext context, IPhotoSessionHost host, bool networked)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (_open || !PhotoSessionCatalog.IsDefined(context))
        {
            return false;
        }

        EnsureBuilt();
        if (_overlay is null)
        {
            return false;
        }

        _host = host;
        _context = context;
        _open = true;
        _captureBusy = false;
        _captureSerial++;
        Visible = true;
        if (_frameOverlay is not null)
        {
            _frameOverlay.Visible = true;
        }

        if (_filterRect is not null)
        {
            _filterRect.Visible = false;
        }

        _overlay.Open(host.PhotoScene.BaseFov, networked);
        host.SetPhotoHudVisible(false);
        Controls.Push(InputContext.PhotoMode);
        AudioDirector.PlayUi(UiCue.PanelOpen, -4f);
        Log.Info("PhotoSession", $"Фоторежим открыт: {PhotoSessionCatalog.ContextTitle(context)}.");
        return true;
    }

    /// <summary>Закрывает фотосессию и возвращает HUD/контекст прогулки.</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели.</param>
    public void Close(bool playSound = true)
    {
        if (!_open)
        {
            return;
        }

        PhotoSessionContext closedContext = _context;
        _open = false;
        _captureBusy = false;
        _captureSerial++;
        _overlay?.Close(playSound: false);
        Visible = false;
        if (_frameOverlay is not null)
        {
            _frameOverlay.Visible = false;
        }

        if (_filterRect is not null)
        {
            _filterRect.Visible = false;
        }

        _host?.SetPhotoHudVisible(true);
        _host = null;
        if (Controls.In(InputContext.PhotoMode))
        {
            // Смена контекста взводит release-гейт: зажатый F10/Esc не откроет панель повторно.
            Controls.Pop(InputContext.PhotoMode);
        }

        if (playSound)
        {
            AudioDirector.PlayUi(UiCue.PanelClose, -4f);
            Log.Info("PhotoSession", $"Фоторежим закрыт: возврат в {PhotoSessionCatalog.ContextTitle(closedContext)}.");
        }

        Closed?.Invoke();
    }

    /// <summary>Принудительно закрывает фотосессию без звука (выход из сцены, потеря связи, пауза).</summary>
    public void Dismiss() => Close(playSound: false);

    private void EnsureBuilt()
    {
        if (_overlay is not null)
        {
            return;
        }

        _filterMaterial = new ShaderMaterial { Shader = new Shader { Code = PhotoFilterShader.Source } };
        _filterMaterial.SetShaderParameter("mode", 0);
        _filterRect = new ColorRect
        {
            Name = "PhotoFilter",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = _filterMaterial,
            Visible = false,
        };
        AddChild(_filterRect);
        _filterRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Оформление кадра (рамка/стикер/логотип/штамп позы) остаётся на скриншоте, поэтому
        // рисуется отдельным слоем над фильтром и под панелью подсказок.
        _frameOverlay = new PhotoFrameOverlay { Name = "PhotoFrame" };
        AddChild(_frameOverlay);
        _frameOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _overlay = new PhotoModeOverlay { Name = "PhotoOverlay" };
        AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _overlay.ExitRequested += () => Close();
        _overlay.CaptureRequested += OnCaptureRequested;
        _frameOverlay.Bind(_overlay.Style);

        _galleryPanel = new PhotoGalleryPanel { Name = "PhotoGallery" };
        AddChild(_galleryPanel);
        _galleryPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _galleryPanel.Bind(_overlay.Album);
        _overlay.GalleryPanel = _galleryPanel;
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (!_open || _overlay is null)
        {
            return;
        }

        SyncFilter();
        ApplyCamera();
    }

    private void SyncFilter()
    {
        if (_filterRect is null || _filterMaterial is null || _overlay is null)
        {
            return;
        }

        PhotoFilter filter = _overlay.Model.Filter;
        _filterRect.Visible = _open && filter != PhotoFilter.Normal;
        _filterMaterial.SetShaderParameter("mode", (int)filter);
    }

    /// <summary>
    /// Ставит камеру фотосессии: «кабина» — свободный обзор из базовой позы, «внешний» — орбита
    /// вокруг точки фокуса владельца с подъёмом/спуском и ограничением дистанции.
    /// </summary>
    private void ApplyCamera()
    {
        if (_host is null || _overlay is null)
        {
            return;
        }

        Camera3D camera = _host.PhotoCamera;
        if (!GodotObject.IsInstanceValid(camera))
        {
            return;
        }

        PhotoModeModel model = _overlay.Model;
        camera.Fov = Mathf.Clamp(model.Fov, PhotoModeCatalog.MinFov, PhotoModeCatalog.MaxFov);
        Transform3D baseTransform = _host.PhotoBaseTransform;
        Basis baseBasis = baseTransform.Basis.Orthonormalized();

        if (model.CameraView == PhotoCameraView.External)
        {
            Vector3D offset = PhotoSessionOrbit.Direction(model.Yaw, model.Pitch);
            float distance = PhotoSessionOrbit.ClampDistance(PhotoSessionCatalog.CharacterOrbitDistanceMeters);
            Vector3 direction = (baseBasis.Z * (float)offset.Z)
                + (baseBasis.X * (float)offset.X)
                + (baseBasis.Y * (float)offset.Y);
            direction = direction.LengthSquared() > 1e-8f ? direction.Normalized() : baseBasis.Z;
            Vector3 upRef = Mathf.Abs(direction.Dot(Vector3.Up)) > 0.98f ? baseBasis.Y : Vector3.Up;
            camera.GlobalTransform = new Transform3D(
                Basis.LookingAt(-direction, upRef),
                _host.PhotoSubjectPosition + (direction * distance));
            return;
        }

        Basis look = baseBasis
            * new Basis(Vector3.Up, -model.Yaw)
            * new Basis(Vector3.Right, model.Pitch);
        camera.GlobalTransform = new Transform3D(look.Orthonormalized(), baseTransform.Origin);
    }

    /// <summary>
    /// Запрашивает скриншот: скрывает панель, ждёт отрисовки кадра и сохраняет PNG в
    /// <c>user://screenshots</c>. Метаданные (место/время/сид мира/стиль) попадают в общий альбом.
    /// </summary>
    private async void OnCaptureRequested()
    {
        if (!_open || _overlay is null || _captureBusy)
        {
            return;
        }

        if (IsHeadless())
        {
            _overlay.EndCapture(false, "СКРИНШОТ НЕДОСТУПЕН В HEADLESS-РЕЖИМЕ");
            return;
        }

        _captureBusy = true;
        int serial = ++_captureSerial;
        PhotoSessionContext context = _context;
        PhotoSessionScene scene = _host?.PhotoScene ?? default;
        _overlay.BeginCapture();
        try
        {
            await ToSignal(RenderingServer.Singleton, "frame_post_draw");
        }
        catch (Exception ex)
        {
            Log.Warning("PhotoSession", $"Не удалось дождаться кадра для скриншота: {ex.Message}");
        }

        if (!IsInsideTree() || !_open || _overlay is null || serial != _captureSerial)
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
                    Log.Info("PhotoSession", message);
                    RecordAlbumEntry(context, fileName, displayTime, scene);
                }
                else
                {
                    Log.Warning("PhotoSession", $"Не удалось сохранить скриншот {absPath}: {save}");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning("PhotoSession", $"Ошибка сохранения скриншота: {ex.Message}");
        }

        _captureBusy = false;
        if (IsInsideTree() && _open && _overlay is not null && serial == _captureSerial)
        {
            _overlay.EndCapture(ok, message);
        }
    }

    /// <summary>
    /// Кладёт кадр в общий альбом сессии: место по контексту, время, сид мира и стиль кадра.
    /// PNG уже сохранён; переполнение/дубликат альбома только пишется в лог.
    /// </summary>
    private void RecordAlbumEntry(
        PhotoSessionContext context,
        string fileName,
        string timeLabel,
        PhotoSessionScene scene)
    {
        if (_overlay is null)
        {
            return;
        }

        PhotoAlbumEntry entry = PhotoSessionMetadata.CreateEntry(
            context,
            fileName,
            scene.SystemName,
            scene.Landmark,
            timeLabel,
            scene.WorldSeed,
            _overlay.Style,
            _overlay.Model.Filter);
        PhotoGalleryAddResult result = _overlay.Album.TryAdd(entry);
        if (result != PhotoGalleryAddResult.Added)
        {
            Log.Warning("PhotoSession", $"Кадр не добавлен в общий альбом: {result}.");
        }
    }

    private static bool IsHeadless() =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)
        || OS.HasFeature("headless");
}