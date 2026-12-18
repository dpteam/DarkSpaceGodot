using DarkSpace.Core.Cameras;

namespace DarkSpace.Gameplay.Cameras;

/// <summary>
/// Выбор вида «первое/третье лицо» на время сессии процесса: хаб станции и интерьер корабля
/// пересоздаются, а выбор игрока должен пережить повторный вход.
/// </summary>
/// <remarks>
/// Чистое состояние сессии (не прогресс мира) — на диск не пишется и в снимки симуляции не попадает.
/// Логика хранения проверяется unit-тестами на <see cref="WalkViewSession"/> без запуска движка.
/// </remarks>
public static class WalkViewPreferences
{
    private static readonly WalkViewSession Session = new();

    /// <summary>Возвращает сохранённый вид для пешей локации.</summary>
    /// <param name="location">Пешая локация (хаб станции, интерьер корабля).</param>
    public static WalkViewMode Recall(WalkViewLocation location) => Session.Recall(location);

    /// <summary>Запоминает текущий вид модели для пешей локации.</summary>
    /// <param name="location">Пешая локация.</param>
    /// <param name="model">Модель камеры, чей режим запоминается.</param>
    public static void Remember(WalkViewLocation location, WalkCameraModel model) => Session.Remember(location, model);

    /// <summary>Восстанавливает сохранённый вид в модели камеры.</summary>
    /// <param name="location">Пешая локация.</param>
    /// <param name="model">Модель камеры.</param>
    /// <returns><see langword="true"/>, если режим модели изменился.</returns>
    public static bool Restore(WalkViewLocation location, WalkCameraModel model) => Session.Restore(location, model);
}
