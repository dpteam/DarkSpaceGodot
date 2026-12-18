using DarkSpace.Core.Cameras;
using DarkSpace.Gameplay.Cameras;
using Godot;

namespace DarkSpace.Gameplay.Station;

/// <summary>
/// Камера прогулки по орбитальной станции: третье лицо за плечом «колобка» с плавным переходом
/// в первое лицо (Z / R3), как на поверхности планеты.
/// </summary>
/// <remarks>
/// Общая механика — в <see cref="WalkCameraRig"/>; здесь только профиль хаба
/// (<see cref="WalkCameraProfile.StationHub"/>): дистанция 3.3 м, плечо 0.36 м, высота глаз 1.62 м.
/// Переключение вида не меняет сцену, не грузит уровень и не прерывает взаимодействия.
/// </remarks>
public sealed class HubCameraRig : WalkCameraRig
{
    /// <summary>Создаёт камеру для хаба станции.</summary>
    /// <param name="camera">Камера хаба (<c>HubCamera</c>).</param>
    /// <param name="playerBody">Корень модели игрока, скрываемый в первом лице.</param>
    public HubCameraRig(Camera3D camera, Node3D? playerBody)
        : base(camera, WalkCameraProfile.StationHub, playerBody)
    {
    }
}
