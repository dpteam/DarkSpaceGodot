using DarkSpace.Core.Photo;
using Godot;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Сцена-владелец фотосессии: даёт камеру, точку фокуса, подпись места и умеет спрятать/вернуть
/// свой HUD. Реализуется тонкими partial-адаптерами (станция/поверхность/интерьер) — общий код
/// камеры, фильтров, скриншота и альбома живёт в <see cref="PhotoSessionLayer"/>.
/// </summary>
public interface IPhotoSessionHost
{
    /// <summary>Камера, которой управляет фоторежим (та же, что и в обычной прогулке).</summary>
    Camera3D PhotoCamera { get; }

    /// <summary>Поза камеры до входа в фоторежим (стабильная база для свободного обзора).</summary>
    Transform3D PhotoBaseTransform { get; }

    /// <summary>Точка фокуса орбиты в мировых координатах (голова/центр субъекта).</summary>
    Vector3 PhotoSubjectPosition { get; }

    /// <summary>Система, ориентир, сид мира и базовый FOV для метаданных кадра.</summary>
    PhotoSessionScene PhotoScene { get; }

    /// <summary>Скрыть/вернуть игровой HUD на время фотосессии.</summary>
    void SetPhotoHudVisible(bool visible);
}