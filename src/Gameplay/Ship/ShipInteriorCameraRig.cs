using DarkSpace.Core.Cameras;
using DarkSpace.Gameplay.Cameras;
using Godot;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Камера прогулки по интерьеру корабля «Утренняя Звезда»: третье лицо за плечом с плавным
/// переходом в первое лицо (Z / R3), как на поверхности планеты и в хабе станции.
/// </summary>
/// <remarks>
/// Общая механика — в <see cref="WalkCameraRig"/>; здесь только профиль интерьера
/// (<see cref="WalkCameraProfile.ShipInterior"/>): дистанция 3.1 м, плечо 0.34 м, высота глаз 1.62 м.
/// Камера остаётся в тех же координатах отсеков, поэтому двери, коллизии и взаимодействия
/// не меняются при переключении вида.
/// </remarks>
public sealed class ShipInteriorCameraRig : WalkCameraRig
{
    /// <summary>Создаёт камеру для интерьера корабля.</summary>
    /// <param name="camera">Камера интерьера (<c>InteriorCamera</c>).</param>
    /// <param name="playerBody">Корень модели игрока, скрываемый в первом лице.</param>
    public ShipInteriorCameraRig(Camera3D camera, Node3D? playerBody)
        : base(camera, WalkCameraProfile.ShipInterior, playerBody)
    {
    }
}
