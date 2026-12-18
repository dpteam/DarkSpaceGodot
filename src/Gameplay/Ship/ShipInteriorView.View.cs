using DarkSpace.Core.Cameras;
using DarkSpace.Core.Input;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay.Cameras;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.Gameplay.Ship;

// Вид от первого/третьего лица в интерьере корабля (Z / R3 / двойной тап): тот же плавный переход,
// что на поверхности планеты и в хабе станции. Без смены сцены, загрузок и кат-сцен (AGENT §3.2).
// Выбор запоминается на сессию и восстанавливается при повторном входе в интерьер.
public partial class ShipInteriorView
{
    /// <summary>Наклон камеры при спавне (как раньше в <c>ShipInteriorView</c>), радианы.</summary>
    private const float DefaultCameraPitch = 0.24f;

    // Интерьер создаётся заново на каждую прогулку, поэтому выбор вида живёт в WalkViewPreferences.
    private ShipInteriorCameraRig? _cameraRig;

    /// <summary>Выбран ли вид от первого лица (режим, а не доля перехода).</summary>
    public bool IsFirstPerson => _cameraRig?.IsFirstPerson ?? false;

    /// <summary>Камера интерьера (та же, что в прогулке): фоторежим ставит её без смены сцены.</summary>
    public Camera3D Camera => _camera;

    /// <summary>
    /// Переключает вид от первого/третьего лица: плавный переход камеры, модель игрока скрывается
    /// в первом лице. Коллизии, двери, взаимодействия и пауза продолжают работать как раньше.
    /// </summary>
    /// <returns><see langword="true"/>, если режим изменился (для тоста HUD).</returns>
    public bool ToggleView()
    {
        if (_cameraRig is null)
        {
            return false;
        }

        _cameraRig.ToggleView();
        WalkViewPreferences.Remember(WalkViewLocation.ShipInterior, _cameraRig.Model);
        Log.Info("ShipInterior", $"Вид прогулки переключён: {_cameraRig.Mode}.");
        return true;
    }

    /// <summary>Добавляет смещение касания к обзору (тач-эквивалент мыши).</summary>
    /// <param name="relative">Смещение пальца в пикселях за кадр.</param>
    public void AddTouchLook(Vector2 relative)
    {
        if (!_active || _inputBlocked || _cameraRig is null || !Controls.In(InputContext.ShipInterior))
        {
            return;
        }

        var settings = Controls.Settings;
        _cameraRig.ApplyTouchLook(relative, settings.LookSensitivity, settings.InvertLookY);
    }

    /// <summary>
    /// Регистрирует касание экрана: второй тап подряд переключает вид (тач-эквивалент Z/R3).
    /// </summary>
    /// <returns><see langword="true"/>, если касание переключило вид.</returns>
    public bool RegisterTouchTap()
    {
        if (!_active || _inputBlocked || _cameraRig is null || !Controls.In(InputContext.ShipInterior))
        {
            return false;
        }

        return _cameraRig.RegisterTap() && ToggleView();
    }
}
