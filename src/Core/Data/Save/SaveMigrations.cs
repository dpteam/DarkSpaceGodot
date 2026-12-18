using DarkSpace.Core.ShipMarket;

namespace DarkSpace.Core.Data.Save;

/// <summary>
/// Миграции схемы сохранений между версиями.
/// </summary>
/// <remarks>
/// При изменении структуры <see cref="SaveGame"/> увеличивайте <see cref="SaveGame.CurrentVersion"/>
/// и добавляйте сюда шаг миграции со старой версии на новую. Миграции применяются последовательно.
/// </remarks>
public static class SaveMigrations
{
    /// <summary>
    /// Приводит сохранение к актуальной версии схемы.
    /// </summary>
    /// <param name="save">Загруженное сохранение.</param>
    /// <returns>То же сохранение, обновлённое до <see cref="SaveGame.CurrentVersion"/>.</returns>
    /// <exception cref="System.ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="SaveCorruptedException">Если версия или данные для продолжения игры недопустимы.</exception>
    public static SaveGame Migrate(SaveGame save)
    {
        System.ArgumentNullException.ThrowIfNull(save);

        if (save.Version > SaveGame.CurrentVersion)
        {
            throw new SaveCorruptedException(
                $"Сохранение версии {save.Version} новее поддерживаемой ({SaveGame.CurrentVersion}). " +
                "Обновите игру или удалите сохранение.");
        }

        if (save.Version < 2)
        {
            // В v1 словарь Player.Inventory с произвольными именами не участвовал в игре.
            // Сохраняем его без потерь, стартовый комплект создаст симуляция при запуске.
            save.Expedition = null;
            save.Version = 2;
        }

        if (!double.IsFinite(save.Player.Credits) || save.Player.Credits < 0)
        {
            throw new SaveCorruptedException("Недопустимый баланс пилота.");
        }

        // Метаданные слотов добавлены аддитивно: чиним только невозможные значения, схему не меняем.
        if (!double.IsFinite(save.Metadata.Credits)
            || save.Metadata.Credits < 0
            || (save.Metadata.Credits == 0 && save.Player.Credits > 0))
        {
            save.Metadata.Credits = save.Player.Credits;
        }

        if (save.Metadata.PlanetIndex < -1)
        {
            save.Metadata.PlanetIndex = -1;
        }

        // Аддитивный блок гаража верфи: несовместимая схема не ломает загрузку сохранения —
        // гараж отбрасывается и восстановится как пустой/из legacy-файла.
        if (save.Shipyard is { } shipyard && shipyard.SchemaVersion != ShipMarketSaveState.CurrentSchemaVersion)
        {
            save.Shipyard = null;
        }

        // Блок старта (SaveGame.StartSetup) добавлен аддитивно: старый сейв без него читается
        // как обычная игра. Повреждённый/будущий JSON отбрасывается при восстановлении плана
        // (StartSetupPersistence.RestorePlan), а не здесь — сейв важнее режима.

        save.Expedition?.Validate();
        return save;
    }
}
