using DarkSpace.Core.Cameras;
using DarkSpace.Core.Input;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Cameras;
using DarkSpace.UI.Input;

namespace DarkSpace.Gameplay.Station;

// Вид от первого/третьего лица в хабе станции (Z / R3 / двойной тап): плавный переход без смены
// сцены, загрузок и кат-сцен (AGENT §3.2). Выбор запоминается на сессию в WalkViewSession и
// восстанавливается при повторном входе; подсказка HUD показывает текущий вид и клавишу.
public partial class StationHubView
{
    /// <summary>Наклон камеры при спавне (как раньше в <c>StationHubView</c>), радианы.</summary>
    private const float DefaultCameraPitch = 0.28f;

    // Камера хаба: профиль StationHub, режим восстанавливается из WalkViewPreferences при сборке.
    private HubCameraRig? _cameraRig;

    /// <summary>Выбран ли в хабе вид от первого лица (для подсказки HUD и подписи баннера).</summary>
    public bool IsFirstPerson => _cameraRig?.IsFirstPerson ?? false;

    /// <summary>
    /// Переключает вид от первого/третьего лица: плавный переход камеры, модель игрока скрывается
    /// в первом лице. Сцена, физика, взаимодействия и пауза не прерываются.
    /// </summary>
    public void ToggleView()
    {
        if (_cameraRig is null)
        {
            return;
        }

        _cameraRig.ToggleView();
        WalkViewPreferences.Remember(WalkViewLocation.StationHub, _cameraRig.Model);
        Controls.Vibrate(0.12f, 0.06f, 0.06f);
        ShowBanner(_cameraRig.IsFirstPerson
            ? "Вид: первое лицо · " + Controls.Glyph(InputAction.SurfaceView) + " — третье лицо"
            : "Вид: третье лицо · " + Controls.Glyph(InputAction.SurfaceView) + " — первое лицо");
        Log.Info("StationHub", $"Вид прогулки переключён: {_cameraRig.Mode}.");
    }
}
