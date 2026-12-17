using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Cooking;

/// <summary>Результат приготовления блюда или эксперимента.</summary>
/// <param name="Success">Успешно ли приготовлено.</param>
/// <param name="Failure">Код отказа (None при успехе).</param>
/// <param name="Quality">Качество блюда.</param>
/// <param name="Score01">Итоговый балл 0..1.</param>
/// <param name="Name">Название блюда для выбранного качества.</param>
/// <param name="Description">Описание с юмором.</param>
/// <param name="Quantity">Количество порций.</param>
/// <param name="OutputItemId">Идентификатор предмета результата.</param>
/// <param name="Effects">Эффекты блюда (включая отравление).</param>
/// <param name="Poisoned">Отравлено ли блюдо.</param>
/// <param name="Consumed">Израсходованные ингредиенты.</param>
/// <param name="SpoiledIngredients">Сколько испорченных порций ушло в котёл.</param>
/// <param name="FuelSpent">Потраченное топливо.</param>
/// <param name="ElapsedSeconds">Время приготовления.</param>
/// <param name="ShelfLifeHours">Начальный срок хранения результата.</param>
/// <param name="Message">Короткое сообщение для ленты/журнала.</param>
public sealed record CookingResult(
    bool Success,
    CookingFailureCode Failure,
    CookingQuality Quality,
    double Score01,
    string Name,
    string Description,
    int Quantity,
    int OutputItemId,
    IReadOnlyList<CookingEffect> Effects,
    bool Poisoned,
    IReadOnlyList<CookingIngredient> Consumed,
    int SpoiledIngredients,
    double FuelSpent,
    double ElapsedSeconds,
    double ShelfLifeHours,
    string Message)
{
    /// <summary>Создаёт результат отказа без побочных эффектов.</summary>
    /// <param name="failure">Код отказа.</param>
    public static CookingResult Failed(CookingFailureCode failure) => new(
        false,
        failure,
        CookingQuality.Disaster,
        0.0,
        string.Empty,
        string.Empty,
        0,
        0,
        Array.Empty<CookingEffect>(),
        false,
        Array.Empty<CookingIngredient>(),
        0,
        0.0,
        0.0,
        0.0,
        string.Empty);
}