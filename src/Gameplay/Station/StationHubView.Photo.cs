using DarkSpace.Core.Input;
using DarkSpace.Core.Photo;
using DarkSpace.Core.UI;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.UI.Gameplay;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Station;

// Фоторежим хаба станции (F10): та же PS1-панель, фильтры, позы, рамки и общая галерея, что в
// полёте, но камера облетает колобка прямо в непрерывной сцене станции — без новых сцен,
// загрузок и телепортов (AGENT §3.2). HUD хаба скрывается на время кадра.
public partial class StationHubView : IPhotoSessionHost
{
    private PhotoSessionLayer? _photoSession;
    private Transform3D _photoBaseTransform;

    /// <summary>Открыт ли фоторежим станции.</summary>
    public bool PhotoSessionOpen => _photoSession?.IsOpen ?? false;

    /// <inheritdoc />
    public Camera3D PhotoCamera => _camera;

    /// <inheritdoc />
    public Transform3D PhotoBaseTransform => _photoBaseTransform;

    /// <inheritdoc />
    public Vector3 PhotoSubjectPosition => _player is null
        ? Vector3.Zero
        : _player.GlobalPosition + (Vector3.Up * PhotoSessionCatalog.CharacterFocusHeightMeters);

    /// <inheritdoc />
    public PhotoSessionScene PhotoScene
    {
        get
        {
            float fov = _camera is not null ? _camera.Fov : PhotoModeCatalog.DefaultFov;
            return new PhotoSessionScene(null, "«" + DisplayStationName + "»", _worldSeed, fov);
        }
    }

    /// <inheritdoc />
    public void SetPhotoHudVisible(bool visible)
    {
        if (_hudLayer is not null)
        {
            _hudLayer.Visible = visible;
        }
    }

    /// <summary>
    /// Пробует открыть фоторежим станции по F10. Возвращает <see langword="false"/>, если сцена
    /// не в прогулке, идёт модальная панель/старт корабля или нет камеры.
    /// </summary>
    private bool TryOpenPhotoSession()
    {
        if (PhotoSessionOpen || _camera is null || _player is null
            || !PhotoSessionPolicy.CanOpen(PhotoSessionContext.StationHub, BuildPhotoSessionState()))
        {
            return false;
        }

        _photoBaseTransform = _camera.GlobalTransform;
        if (_photoSession is null)
        {
            _photoSession = new PhotoSessionLayer { Name = "PhotoSessionLayer" };
            AddChild(_photoSession);
        }

        if (!_photoSession.Open(PhotoSessionContext.StationHub, this, networked: false))
        {
            return false;
        }

        Log.Info("StationHub", $"Фоторежим открыт на станции «{_stationName}».");
        return true;
    }

    /// <summary>Закрывает фоторежим станции (обычный выход, старт корабля, отмена прогулки, снятие хаба).</summary>
    public void DismissPhotoSession()
    {
        if (_photoSession is null || !_photoSession.IsOpen)
        {
            return;
        }

        _photoSession.Dismiss();
        Log.Info("StationHub", "Фоторежим станции закрыт: возврат к прогулке.");
    }

    private PhotoSessionState BuildPhotoSessionState() => new()
    {
        Leaving = !IsPlaying || _phase == HubPhase.Done,
        Transitioning = _phase == HubPhase.Launch,
        ModalOpen = _guideOpen,
        WheelOpen = EmoteWheelOpen,
        InputBlocked = _inputBlocked,
        InHubRoam = _phase == HubPhase.Roam && Controls.In(InputContext.StationRoam),
    };
}