using System;

namespace DarkSpace.Core.Cameras;

/// <summary>Пешая локация, для которой запоминается выбранный вид (1-е/3-е лицо).</summary>
public enum WalkViewLocation
{
    /// <summary>Свободная прогулка по орбитальной станции.</summary>
    StationHub = 0,

    /// <summary>Прогулка внутри корабля (отсеки «Утренней Звезды»).</summary>
    ShipInterior = 1,
}

/// <summary>
/// Выбор игрока «первое/третье лицо» на время сессии: запоминает режим для каждой пешей локации,
/// чтобы после выхода из хаба/интерьера и повторного входа вид не сбрасывался.
/// </summary>
/// <remarks>
/// Класс чистый (без Godot и без статического состояния): представление держит один экземпляр
/// на сессию. Сохранение в файл не выполняется — это выбор сессии, а не прогресс мира.
/// </remarks>
public sealed class WalkViewSession
{
    private readonly WalkViewMode[] _modes;

    /// <summary>Создаёт сессию с видом от третьего лица во всех локациях.</summary>
    public WalkViewSession()
    {
        _modes = new WalkViewMode[Enum.GetValues<WalkViewLocation>().Length];
        Array.Fill(_modes, WalkViewMode.ThirdPerson);
    }

    /// <summary>Возвращает сохранённый вид для локации.</summary>
    /// <param name="location">Пешая локация.</param>
    public WalkViewMode Recall(WalkViewLocation location) => _modes[Index(location)];

    /// <summary>Запоминает текущий вид модели для локации.</summary>
    /// <param name="location">Пешая локация.</param>
    /// <param name="model">Модель камеры, чей <see cref="WalkCameraModel.Mode"/> запоминается.</param>
    public void Remember(WalkViewLocation location, WalkCameraModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _modes[Index(location)] = model.Mode;
    }

    /// <summary>Восстанавливает сохранённый вид в модели (например, при входе в прогулку).</summary>
    /// <param name="location">Пешая локация.</param>
    /// <param name="model">Модель камеры.</param>
    /// <returns><see langword="true"/>, если режим модели изменился.</returns>
    public bool Restore(WalkViewLocation location, WalkCameraModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        return model.SetView(_modes[Index(location)]);
    }

    private static int Index(WalkViewLocation location)
    {
        if (!Enum.IsDefined(location))
        {
            throw new ArgumentOutOfRangeException(nameof(location));
        }

        return (int)location;
    }
}
