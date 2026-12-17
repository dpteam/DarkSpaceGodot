using System;
using System.Collections.Generic;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Cooking;

/// <summary>
/// Экспериментальная готовка: набор ингредиентов без точного рецепта.
/// </summary>
/// <remarks>
/// Эксперимент принимает от <see cref="MinIngredients"/> до <see cref="MaxIngredients"/> порций
/// из разрешённых категорий. Результат всегда «экспериментальный»: качество считается по тем же
/// правилам, но риск отравления выше, а название зависит от качества.
/// </remarks>
public sealed record CookingExperiment
{
    /// <summary>Стабильный идентификатор эксперимента.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Название эксперимента.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Лорное описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Допустимые станции.</summary>
    public CookingStation Stations { get; init; }

    /// <summary>Минимальный уровень кулинарии.</summary>
    public int MinCookingSkill { get; init; } = 1;

    /// <summary>Обязательный инструмент или <see langword="null"/>.</summary>
    public string? RequiredToolId { get; init; }

    /// <summary>Базовое время, секунды.</summary>
    public double BaseTimeSeconds { get; init; } = 600.0;

    /// <summary>Расход топлива.</summary>
    public double FuelUnits { get; init; }

    /// <summary>Минимум порций ингредиентов.</summary>
    public int MinIngredients { get; init; } = 2;

    /// <summary>Максимум порций ингредиентов.</summary>
    public int MaxIngredients { get; init; } = 5;

    /// <summary>Разрешённые категории ингредиентов.</summary>
    public IReadOnlyList<IngredientCategory> AllowedCategories { get; init; } = Array.Empty<IngredientCategory>();

    /// <summary>Сложность 0..1.</summary>
    public double Difficulty01 { get; init; } = 0.5;

    /// <summary>Выход порций.</summary>
    public int OutputQuantity { get; init; } = 1;

    /// <summary>Идентификатор предмета результата.</summary>
    public int OutputItemId { get; init; }

    /// <summary>Базовая цена порции.</summary>
    public double BaseValueCredits { get; init; }

    /// <summary>Срок хранения результата, часы.</summary>
    public double ShelfLifeHours { get; init; } = 12.0;

    /// <summary>Риск отравления 0..1.</summary>
    public double PoisonRisk01 { get; init; }

    /// <summary>Профили качества.</summary>
    public CookingQualityProfiles QualityProfiles { get; init; } = new(
        new CookingQualityProfile("Эксперимент", "Пусто.", Array.Empty<CookingEffect>()),
        new CookingQualityProfile("Эксперимент", "Пусто.", Array.Empty<CookingEffect>()),
        new CookingQualityProfile("Срань", "Пусто.", Array.Empty<CookingEffect>()));

    /// <summary>Допускает ли эксперимент станцию.</summary>
    /// <param name="station">Станция.</param>
    public bool AllowsStation(CookingStation station)
        => station != CookingStation.None && (Stations & station) != 0;

    /// <summary>Допускает ли эксперимент категорию ингредиента.</summary>
    /// <param name="category">Категория.</param>
    public bool AllowsCategory(IngredientCategory category)
    {
        for (int i = 0; i < AllowedCategories.Count; i++)
        {
            if (AllowedCategories[i] == category)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Возвращает профиль качества.</summary>
    /// <param name="quality">Качество.</param>
    public CookingQualityProfile ProfileFor(CookingQuality quality) => QualityProfiles.For(quality);
}

/// <summary>Каталог экспериментов Phase 0.</summary>
public static class CookingExperimentCatalog
{
    /// <summary>Версия каталога экспериментов.</summary>
    public const int ContentVersion = 1;

    private static readonly CookingExperiment[] Experiments =
    [
        new CookingExperiment
        {
            Id = "experiment-blind-pot",
            DisplayName = "Котёл «Что у нас есть»",
            Description = "Сложить всё съедобное в котёл и надеяться на лучшее. Надежда — не ингредиент, но помогает.",
            Stations = CookingStation.All,
            MinCookingSkill = 1,
            BaseTimeSeconds = 600.0,
            FuelUnits = 2.0,
            MinIngredients = 2,
            MaxIngredients = 5,
            AllowedCategories =
            [
                IngredientCategory.Plant,
                IngredientCategory.Meat,
                IngredientCategory.Fish,
                IngredientCategory.Mushroom,
                IngredientCategory.Grain,
                IngredientCategory.Leftover,
            ],
            Difficulty01 = 0.50,
            OutputQuantity = 1,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 16.0,
            ShelfLifeHours = 12.0,
            PoisonRisk01 = 0.25,
            QualityProfiles = new CookingQualityProfiles(
                new CookingQualityProfile("Котёл «Внезапный шедевр»", "Никто не знает, что это, но все просят добавки.",
                    [
                        new CookingEffect(CookingEffectKind.Heal, 18.0, 0.0, "Здоровье +18."),
                        new CookingEffect(CookingEffectKind.Mood, 10.0, 2.0, "Настроение +10."),
                    ]),
                new CookingQualityProfile("Котёл «Что у нас есть»", "Съедобно. Следующий вопрос?",
                    [
                        new CookingEffect(CookingEffectKind.Heal, 8.0, 0.0, "Здоровье +8."),
                    ]),
                new CookingQualityProfile("Котёл «Не открывай»", "Внутри что-то шевелится. Это не ингредиент.",
                    [
                        new CookingEffect(CookingEffectKind.Debuff, 12.0, 2.0, "Тошнота."),
                        new CookingEffect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −12."),
                    ])),
        },
        new CookingExperiment
        {
            Id = "experiment-alien-fusion",
            DisplayName = "Чужой фьюжн",
            Description = "Смешать чужую биологию с чем-нибудь земным. Земное может не выжить.",
            Stations = CookingStation.ShipGalley | CookingStation.StationKitchen | CookingStation.BaseKitchen,
            MinCookingSkill = 4,
            RequiredToolId = "containment-kit",
            BaseTimeSeconds = 1_200.0,
            FuelUnits = 3.0,
            MinIngredients = 2,
            MaxIngredients = 4,
            AllowedCategories =
            [
                IngredientCategory.Mushroom,
                IngredientCategory.Plant,
                IngredientCategory.Toxin,
                IngredientCategory.Sweetener,
            ],
            Difficulty01 = 0.70,
            OutputQuantity = 1,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 60.0,
            ShelfLifeHours = 6.0,
            PoisonRisk01 = 0.55,
            QualityProfiles = new CookingQualityProfiles(
                new CookingQualityProfile("Фьюжн «Ксеногурман»", "Вкус, ради которого стоило рискнуть. Наверное.",
                    [
                        new CookingEffect(CookingEffectKind.Heal, 22.0, 0.0, "Здоровье +22."),
                        new CookingEffect(CookingEffectKind.Buff, 18.0, 3.0, "Сопротивление токсинам +18."),
                        new CookingEffect(CookingEffectKind.Mood, 12.0, 2.0, "Настроение +12."),
                    ]),
                new CookingQualityProfile("Чужой фьюжн", "Интересно. Съедобно. Не повторять.",
                    [
                        new CookingEffect(CookingEffectKind.Heal, 10.0, 0.0, "Здоровье +10."),
                        new CookingEffect(CookingEffectKind.Debuff, 6.0, 1.0, "Лёгкое покалывание."),
                    ]),
                new CookingQualityProfile("Фьюжн «Ошибка природы»", "Природа подаёт в суд.",
                    [
                        new CookingEffect(CookingEffectKind.Poison, 20.0, 3.0, "Отравление."),
                        new CookingEffect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −18."),
                    ])),
        },
    ];

    /// <summary>Все эксперименты в фиксированном порядке.</summary>
    public static IReadOnlyList<CookingExperiment> All => Experiments;

    /// <summary>Количество экспериментов.</summary>
    public static int Count => Experiments.Length;

    /// <summary>Ищет эксперимент по идентификатору.</summary>
    /// <param name="id">Идентификатор.</param>
    public static CookingExperiment? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Experiments.Length; i++)
        {
            if (string.Equals(Experiments[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Experiments[i];
            }
        }

        return null;
    }
}