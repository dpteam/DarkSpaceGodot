namespace DarkSpace.Core.UI;

/// <summary>
/// Честные подписи и подсказки для кнопки «Продолжить» в главном меню.
/// </summary>
/// <remarks>
/// «Продолжить» загружает сохранённый мир (его сид) и открывает станцию заново:
/// прогресс рейса, кредиты и трюм не восстанавливаются. Поэтому кнопка явно говорит,
/// что продолжается именно сид мира, а без сохранения показывает, что сейва нет и
/// действие недоступно. Логика чистая и покрыта unit-тестами.
/// </remarks>
public static class MenuContinueLabel
{
    /// <summary>Подпись кнопки, когда сохранённый мир найден.</summary>
    public const string WithSave = "Продолжить (сид мира)";

    /// <summary>Подпись недоступной кнопки, когда сохранения нет.</summary>
    public const string WithoutSave = "Продолжить (нет сейва)";

    /// <summary>Подсказка кнопки при наличии сохранения.</summary>
    public const string WithSaveTooltip =
        "Загрузит сохранённый мир (сид) и откроет станцию. Прогресс рейса и кредиты не восстанавливаются.";

    /// <summary>Подсказка недоступной кнопки без сохранения.</summary>
    public const string WithoutSaveTooltip =
        "Сохранённый мир не найден. Начните «Новую игру» или сыграйте по сети.";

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
