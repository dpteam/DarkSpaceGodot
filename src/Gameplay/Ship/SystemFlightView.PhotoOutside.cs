using DarkSpace.Core.Input;
using DarkSpace.Core.Photo;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using DarkSpace.UI.Net;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Фоторежим вне полёта внутри той же сцены: поверхность планеты (прогулка колобка) и интерьер
// корабля. Камера/фильтр/скриншот/альбом — общий слой PhotoSessionLayer, поэтому кадры станции,
// поверхности, интерьера и полёта попадают в одну галерею (AGENT §3.2: без новых сцен).
public partial class SystemFlightView : IPhotoSessionHost
{
    /// <summary>Имя борта на кадре интерьера (совпадает с подписью HUD прогулки).</summary>
    private const string OutsidePhotoShipName = "«УТРЕННЯЯ ЗВЕЗДА»";

    private PhotoSessionLayer? _outsidePhotoLayer;
    private PhotoSessionContext _outsidePhotoContext;
    private bool _outsidePhotoOpen;
    private Transform3D _outsidePhotoBase;

    /// <summary>Открыт ли фоторежим поверхности/интерьера (не полётный).</summary>
    private bool OutsidePhotoOpen => _outsidePhotoOpen;

    /// <inheritdoc />
    public Camera3D PhotoCamera => _outsidePhotoContext == PhotoSessionContext.ShipInterior && _interiorView is not null
        ? _interiorView.Camera
        : _camera;

    /// <inheritdoc />
    public Transform3D PhotoBaseTransform => _outsidePhotoBase;

    /// <inheritdoc />
    public Vector3 PhotoSubjectPosition
    {
        get
        {
            float focusHeight = PhotoSessionCatalog.CharacterFocusHeightMeters;
            if (_outsidePhotoContext == PhotoSessionContext.ShipInterior)
            {
                ShipInteriorView? interior = _interiorView;
                if (interior is null)
                {
                    return Vector3.Zero;
                }

                return interior.ToGlobal(interior.PlayerPosition + (Vector3.Up * focusHeight));
            }

            SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
            WalkerSnapshot walker = latest?.Expedition.Walker ?? default;
            var local = new Vector3((float)walker.X, (float)walker.Y, (float)walker.Z);
            Vector3 world = _surfaceWorld is not null && GodotObject.IsInstanceValid(_surfaceWorld)
                ? _surfaceWorld.ToGlobal(local)
                : local;
            return world + (Vector3.Up * focusHeight);
        }
    }

    /// <inheritdoc />
    public PhotoSessionScene PhotoScene
    {
        get
        {
            float fov = _camera is not null ? _camera.Fov : PhotoModeCatalog.DefaultFov;
            string system = _model is not null && _model.BodyCount > 0 ? _model.System.Name : string.Empty;
            if (_outsidePhotoContext == PhotoSessionContext.ShipInterior)
            {
                return new PhotoSessionScene(system, OutsidePhotoShipName, _worldSeed, fov);
            }

            SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
            int bodyIndex = latest?.Landing.BodyIndex ?? -1;
            string planet = bodyIndex >= 0 && _model is not null && bodyIndex < _model.BodyCount
                ? _model.Body(bodyIndex).Planet.Name
                : string.Empty;
            return new PhotoSessionScene(system, planet, _worldSeed, fov);
        }
    }

    /// <inheritdoc />
    public void SetPhotoHudVisible(bool visible)
    {
        if (_outsidePhotoContext == PhotoSessionContext.ShipInterior)
        {
            if (_interiorLayer is not null)
            {
                _interiorLayer.Visible = visible;
            }

            return;
        }

        if (_hudLayer is not null)
        {
            _hudLayer.Visible = visible;
        }
    }

    /// <summary>
    /// F10 на поверхности/в интерьере: открывает фотосессию поверх текущей непрерывной сцены.
    /// Полётный фоторежим (<see cref="_photoOpen"/>) сюда не вмешивается — у него своя камера
    /// и замороженный снимок мира.
    /// </summary>
    private void TryOpenOutsidePhoto()
    {
        if (_outsidePhotoOpen || _photoOpen || _leaving || _warp.IsTransitioning || _pauseOpen || _summaryOpen
            || _netDisconnected || AnyModalOpen() || WheelOpen || WheelGuardTimer > 0f || !Controls.AppFocused
            || !Controls.PressedOnce(InputAction.PhotoMode))
        {
            return;
        }

        PhotoSessionContext context;
        if (_interiorOpen)
        {
            if (_interiorModel.PanelOpen || _interiorModel.PauseOpen)
            {
                return;
            }

            context = PhotoSessionContext.ShipInterior;
        }
        else if (_surfaceWalking)
        {
            context = PhotoSessionContext.Surface;
        }
        else
        {
            return;
        }

        if (!PhotoSessionPolicy.CanOpen(context, BuildOutsidePhotoState(context)))
        {
            return;
        }

        Camera3D camera = context == PhotoSessionContext.ShipInterior && _interiorView is not null
            ? _interiorView.Camera
            : _camera;
        if (camera is null || !GodotObject.IsInstanceValid(camera))
        {
            return;
        }

        // База камеры фиксируется на момент входа: игрок в фоторежиме не ходит, кадр стабилен.
        _outsidePhotoBase = camera.GlobalTransform;
        _outsidePhotoContext = context;
        if (_outsidePhotoLayer is null)
        {
            _outsidePhotoLayer = new PhotoSessionLayer { Name = "OutsidePhotoLayer" };
            _outsidePhotoLayer.Closed += OnOutsidePhotoClosed;
            AddChild(_outsidePhotoLayer);
        }

        if (!_outsidePhotoLayer.Open(context, this, _netMode != NetSessionMode.Off))
        {
            return;
        }

        _outsidePhotoOpen = true;
        SyncHudOverlayPolicy();
        Log.Info("SystemFlightView", $"Фоторежим открыт вне полёта: {PhotoSessionCatalog.ContextTitle(context)}.");
    }

    /// <summary>Закрывает фоторежим поверхности/интерьера (выход, возврат в кокпит, пауза, смена).</summary>
    /// <param name="playSound">Проигрывать ли звук закрытия панели.</param>
    private void CloseOutsidePhoto(bool playSound = true)
    {
        if (_outsidePhotoLayer is null || !GodotObject.IsInstanceValid(_outsidePhotoLayer)
            || !_outsidePhotoLayer.IsOpen)
        {
            return;
        }

        _outsidePhotoLayer.Close(playSound);
    }

    private void OnOutsidePhotoClosed()
    {
        if (!_outsidePhotoOpen)
        {
            return;
        }

        _outsidePhotoOpen = false;
        SyncHudOverlayPolicy();
        Log.Info("SystemFlightView", "Фоторежим вне полёта закрыт: возврат к прогулке.");
    }

    private PhotoSessionState BuildOutsidePhotoState(PhotoSessionContext context)
    {
        SimulationSnapshot? latest = LatestSnapshot ?? _currSnapshot;
        bool interior = context == PhotoSessionContext.ShipInterior;
        return new PhotoSessionState
        {
            Leaving = _leaving,
            Transitioning = _warp.IsTransitioning,
            ModalOpen = AnyModalOpen() || _inventoryPanel.IsOpen,
            Paused = _pauseOpen || (interior && _interiorModel.PauseOpen),
            SummaryOpen = _summaryOpen,
            NetDisconnected = _netDisconnected,
            Destroyed = latest?.Destroyed ?? false,
            WheelOpen = WheelOpen || WheelGuardTimer > 0f,
            InputBlocked = interior && _interiorModel.PanelOpen,
            InFlight = !interior && !_surfaceWalking && Controls.In(InputContext.Flight),
            WalkingOnSurface = !interior && _surfaceWalking && latest?.Landing.Phase == LandingPhase.Landed,
            InInterior = interior && _interiorOpen && Controls.In(InputContext.ShipInterior),
            LandingFlight = latest?.Landing.Phase is LandingPhase.Descent or LandingPhase.Takeoff,
        };
    }
}