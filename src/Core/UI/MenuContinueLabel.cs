namespace DarkSpace.Core.UI;

/// <summary>
/// Честные подписи и подсказки для кнопки «Продолжить» в главном меню.
/// </summary>
/// <remarks>
/// «Продолжить» открывает станцию сохранённого мира с кошельком и снаряжением пилота.
/// Контракт и торговый рейс начинаются заново.
/// </remarks>
public static class MenuContinueLabel
{
    /// <summary>Подпись кнопки, когда сохранённый мир найден.</summary>
    public const string WithSave = "Продолжить со станции";

    /// <summary>Подпись недоступной кнопки, когда сохранения нет.</summary>
    public const string WithoutSave = "Продолжить (нет сейва)";

    /// <summary>Подсказка кнопки при наличии сохранения.</summary>
    public const string WithSaveTooltip =
        "На станции вернутся рюкзак, склад, скафандр и кредиты из сохранения.\n" +
        "Контракт, торговые товары и положение корабля не восстанавливаются.";

    /// <summary>Подсказка недоступной кнопки без сохранения.</summary>
    public const string WithoutSaveTooltip =
        "Сохранённый мир не найден. В одиночной игре вернитесь с вылазки на корабль.";

    /// <summary>Подпись кнопки загрузки списка слотов.</summary>
    public const string LoadSlots = "Загрузить";

    /// <summary>Подсказка кнопки загрузки: список ручных, быстрых и автослотов.</summary>
    public const string LoadSlotsTooltip =
        "Ручные слоты, быстрое сохранение и автосейвы с датой, системой, станцией и кредитами.\n" +
        "Загрузка возвращает к выбранному слоту; текущая смена не сохраняется.";

    /// <summary>Текст кнопки по наличию сохранения.</summary>
    /// <param name="saveExists">Есть ли файл сохранения.</param>
    /// <returns>Подпись кнопки.</returns>
    public static string ButtonText(bool saveExists) => saveExists ? WithSave : WithoutSave;

    /// <summary>Всплывающая подсказка кнопки по наличию сохранения.</summary>
    /// <param name="saveExists">Есть ли файл сохранения.</param>
    /// <returns>Текст подсказки.</returns>
    public static string Tooltip(bool saveExists) => saveExists ? WithSaveTooltip : WithoutSaveTooltip;

    /// <summary>Доступна ли кнопка «Продолжить».</summary>
    /// <param name="saveExists">Есть ли файл сохранения.</param>
    /// <returns><see langword="true"/>, если сохранение найдено.</returns>
    public static bool IsEnabled(bool saveExists) => saveExists;
}
