using System;
using System.Collections.Generic;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Cooking;

/// <summary>
/// Детерминированный каталог рецептов готовки Phase 0 (14 рецептов, фиксированный порядок).
/// </summary>
/// <remarks>
/// Рецепты покрывают супы, основные блюда, десерты, напитки и консервы. Ссылки на ингредиенты
/// проверяются тестами; при изменении состава нужно повысить <see cref="ContentVersion"/>.
/// </remarks>
public static class CookingRecipeCatalog
{
    /// <summary>Версия каталога рецептов.</summary>
    public const int ContentVersion = 1;

    private static readonly CookingRecipe[] Recipes =
    [
        new CookingRecipe
        {
            Id = "recipe-field-stew",
            DisplayName = "Походная похлёбка",
            Description = "Корень, вода и соль. Всё, что нужно, чтобы поверить в завтра.",
            Category = CookingCategory.Soup,
            Stations = CookingStation.All,
            MinCookingSkill = 1,
            BaseTimeSeconds = 600.0,
            FuelUnits = 2.0,
            Difficulty01 = 0.20,
            OutputQuantity = 2,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 18.0,
            ShelfLifeHours = 24.0,
            CanPreserve = true,
            PoisonRisk01 = 0.02,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Plant, 2),
                new CookingRequirement(IngredientCategory.Water, 1),
                new CookingRequirement(IngredientCategory.Spice, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Похлёбка «Тёплый вакуум»", "Настолько хороша, что даже скафандр завидует.",
                    Effect(CookingEffectKind.Heal, 25.0, 0.0, "Здоровье +25."),
                    Effect(CookingEffectKind.Warmth, 15.0, 2.0, "Тепло разливается по телу."),
                    Effect(CookingEffectKind.Mood, 12.0, 2.0, "Настроение +12.")),
                Profile("Походная похлёбка", "Съедобно, сытно и почти не задаёт вопросов.",
                    Effect(CookingEffectKind.Heal, 15.0, 0.0, "Здоровье +15."),
                    Effect(CookingEffectKind.Mood, 5.0, 1.0, "Настроение +5.")),
                Profile("Походная жижа «Не спрашивай»", "Питательно. Наверное. Главное — не нюхать.",
                    Effect(CookingEffectKind.Debuff, 10.0, 2.0, "Тошнота: настроение −10."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Лучше бы вы этого не ели."))),
        },
        new CookingRecipe
        {
            Id = "recipe-charred-skewer",
            DisplayName = "Шашлык «Уголёк»",
            Description = "Мясо на огне. Степень прожарки определяется пожарной сигнализацией.",
            Category = CookingCategory.Main,
            Stations = CookingStation.Campfire,
            MinCookingSkill = 2,
            BaseTimeSeconds = 300.0,
            FuelUnits = 1.0,
            Difficulty01 = 0.25,
            OutputQuantity = 1,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 22.0,
            ShelfLifeHours = 12.0,
            CanPreserve = false,
            PoisonRisk01 = 0.05,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Meat, 1),
                new CookingRequirement(IngredientCategory.Spice, 2),
            ],
            QualityProfiles = Profiles(
                Profile("Шашлык «Уголёк»", "Идеальная корочка. Пожарный в восторге.",
                    Effect(CookingEffectKind.Heal, 20.0, 0.0, "Здоровье +20."),
                    Effect(CookingEffectKind.Buff, 10.0, 2.0, "Сытность +10."),
                    Effect(CookingEffectKind.Mood, 10.0, 2.0, "Настроение +10.")),
                Profile("Шашлык «Уголёк»", "Мясо, огонь и немного дыма. Нормально.",
                    Effect(CookingEffectKind.Heal, 12.0, 0.0, "Здоровье +12.")),
                Profile("Уголь «Уголёк»", "Снаружи уголь, внутри сюрприз. Сюрприз — тоже уголь.",
                    Effect(CookingEffectKind.Debuff, 8.0, 1.0, "Горечь во рту."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −8."))),
        },
        new CookingRecipe
        {
            Id = "recipe-mushroom-soup",
            DisplayName = "Суп из тёмных грибов",
            Description = "Грибы, вода и специи. Грибы не разговаривают, но внимательно слушают.",
            Category = CookingCategory.Soup,
            Stations = CookingStation.Campfire | CookingStation.ShipGalley | CookingStation.BaseKitchen,
            MinCookingSkill = 2,
            BaseTimeSeconds = 500.0,
            FuelUnits = 1.0,
            Difficulty01 = 0.30,
            OutputQuantity = 2,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 20.0,
            ShelfLifeHours = 18.0,
            CanPreserve = true,
            PoisonRisk01 = 0.08,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Mushroom, 2),
                new CookingRequirement(IngredientCategory.Water, 1),
                new CookingRequirement(IngredientCategory.Spice, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Грибной суп «Тихий лес»", "Вкус такой глубокий, что в нём можно заблудиться.",
                    Effect(CookingEffectKind.Heal, 22.0, 0.0, "Здоровье +22."),
                    Effect(CookingEffectKind.Buff, 8.0, 2.0, "Спокойствие +8."),
                    Effect(CookingEffectKind.Mood, 10.0, 2.0, "Настроение +10.")),
                Profile("Суп из тёмных грибов", "Согревает и не задаёт лишних вопросов.",
                    Effect(CookingEffectKind.Heal, 14.0, 0.0, "Здоровье +14.")),
                Profile("Грибная похлёбка «Не ешь»", "Грибы явно были против.",
                    Effect(CookingEffectKind.Debuff, 12.0, 2.0, "Лёгкое недомогание."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −12."))),
        },
        new CookingRecipe
        {
            Id = "recipe-fish-stew",
            DisplayName = "Уха «Глубина»",
            Description = "Рыба, вода и соль. Рыба всё ещё смотрит на вас с укором.",
            Category = CookingCategory.Soup,
            Stations = CookingStation.All,
            MinCookingSkill = 2,
            BaseTimeSeconds = 600.0,
            FuelUnits = 2.0,
            Difficulty01 = 0.30,
            OutputQuantity = 2,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 26.0,
            ShelfLifeHours = 16.0,
            CanPreserve = true,
            PoisonRisk01 = 0.04,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Fish, 2),
                new CookingRequirement(IngredientCategory.Water, 1),
                new CookingRequirement(IngredientCategory.Spice, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Уха «Глубина»", "Вкус океана, которого здесь никогда не было.",
                    Effect(CookingEffectKind.Heal, 24.0, 0.0, "Здоровье +24."),
                    Effect(CookingEffectKind.Buff, 10.0, 2.0, "Сытность +10."),
                    Effect(CookingEffectKind.Mood, 8.0, 2.0, "Настроение +8.")),
                Profile("Уха «Глубина»", "Тёплая, солёная и честная.",
                    Effect(CookingEffectKind.Heal, 16.0, 0.0, "Здоровье +16.")),
                Profile("Юшка «Мелководье»", "На вкус как аквариум, который давно не чистили.",
                    Effect(CookingEffectKind.Debuff, 10.0, 2.0, "Рыбный привкус."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −10."))),
        },
        new CookingRecipe
        {
            Id = "recipe-ice-dessert",
            DisplayName = "Ледяной десерт «Крио»",
            Description = "Лёд и сироп. Десерт, который одновременно еда и средство от перегрева.",
            Category = CookingCategory.Dessert,
            Stations = CookingStation.ShipGalley | CookingStation.StationKitchen | CookingStation.BaseKitchen,
            MinCookingSkill = 3,
            RequiredToolId = "freezer",
            BaseTimeSeconds = 900.0,
            FuelUnits = 2.0,
            Difficulty01 = 0.35,
            OutputQuantity = 2,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 30.0,
            ShelfLifeHours = 36.0,
            CanPreserve = false,
            PoisonRisk01 = 0.00,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Ice, 2),
                new CookingRequirement(IngredientCategory.Sweetener, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Десерт «Абсолютный ноль»", "Холодный, сладкий и неприлично вкусный.",
                    Effect(CookingEffectKind.Mood, 18.0, 2.0, "Настроение +18."),
                    Effect(CookingEffectKind.Warmth, 12.0, 1.0, "Приятная прохлада.")),
                Profile("Ледяной десерт «Крио»", "Сладко и холодно. Нормально.",
                    Effect(CookingEffectKind.Mood, 8.0, 1.0, "Настроение +8.")),
                Profile("Сладкая наледь", "Больше лёд, чем десерт. Меньше десерт, чем лёд.",
                    Effect(CookingEffectKind.Debuff, 8.0, 1.0, "Зубная боль."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −8."))),
        },
        new CookingRecipe
        {
            Id = "recipe-herbal-tea",
            DisplayName = "Криомятный чай",
            Description = "Напиток для тех, кто считает, что вода — это слишком просто.",
            Category = CookingCategory.Drink,
            Stations = CookingStation.All,
            MinCookingSkill = 1,
            RequiredToolId = "kettle",
            BaseTimeSeconds = 180.0,
            FuelUnits = 1.0,
            Difficulty01 = 0.10,
            OutputQuantity = 1,
            OutputItemId = ItemDefs.WaterId,
            BaseValueCredits = 12.0,
            ShelfLifeHours = 8.0,
            CanPreserve = false,
            PoisonRisk01 = 0.00,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Plant, 1, IngredientTag.Medicinal),
                new CookingRequirement(IngredientCategory.Water, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Чай «Ясный ум»", "Мысли становятся тихими. Даже те, которые спорят.",
                    Effect(CookingEffectKind.Heal, 10.0, 0.0, "Здоровье +10."),
                    Effect(CookingEffectKind.Buff, 12.0, 2.0, "Концентрация +12."),
                    Effect(CookingEffectKind.Mood, 8.0, 2.0, "Настроение +8.")),
                Profile("Криомятный чай", "Освежает и слегка отключает панику.",
                    Effect(CookingEffectKind.Heal, 5.0, 0.0, "Здоровье +5."),
                    Effect(CookingEffectKind.Mood, 4.0, 1.0, "Настроение +4.")),
                Profile("Тёплая трава", "Вода с травой. Трава обиделась.",
                    Effect(CookingEffectKind.Debuff, 5.0, 1.0, "Вяжущий привкус."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −5."))),
        },
        new CookingRecipe
        {
            Id = "recipe-emergency-paste",
            DisplayName = "Аварийная паста",
            Description = "Излишки, вода и оптимизм. Оптимизм не обязателен.",
            Category = CookingCategory.Main,
            Stations = CookingStation.All,
            MinCookingSkill = 1,
            BaseTimeSeconds = 120.0,
            FuelUnits = 0.0,
            Difficulty01 = 0.10,
            OutputQuantity = 1,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 5.0,
            ShelfLifeHours = 48.0,
            CanPreserve = true,
            PoisonRisk01 = 0.15,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Leftover, 1),
                new CookingRequirement(IngredientCategory.Water, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Паста «Второй шанс»", "Неожиданно съедобно. Неожиданно вкусно. Неожиданно.",
                    Effect(CookingEffectKind.Heal, 12.0, 0.0, "Здоровье +12."),
                    Effect(CookingEffectKind.Mood, 6.0, 1.0, "Настроение +6.")),
                Profile("Аварийная паста", "Еда. Технически.",
                    Effect(CookingEffectKind.Heal, 6.0, 0.0, "Здоровье +6.")),
                Profile("Паста «Не смотри на состав»", "Состав смотрит на вас в ответ.",
                    Effect(CookingEffectKind.Debuff, 10.0, 2.0, "Тошнота."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −10."))),
        },
        new CookingRecipe
        {
            Id = "recipe-protein-bar",
            DisplayName = "Белковый батончик",
            Description = "Зерно и сироп, спрессованные в форму надежды.",
            Category = CookingCategory.Main,
            Stations = CookingStation.ShipGalley | CookingStation.StationKitchen | CookingStation.BaseKitchen,
            MinCookingSkill = 2,
            BaseTimeSeconds = 300.0,
            FuelUnits = 1.0,
            Difficulty01 = 0.20,
            OutputQuantity = 3,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 14.0,
            ShelfLifeHours = 240.0,
            CanPreserve = true,
            PoisonRisk01 = 0.01,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Grain, 1),
                new CookingRequirement(IngredientCategory.Sweetener, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Батончик «Космический завтрак»", "Питательно, вкусно и почти не хрустит.",
                    Effect(CookingEffectKind.Heal, 16.0, 0.0, "Здоровье +16."),
                    Effect(CookingEffectKind.Buff, 8.0, 3.0, "Сытность +8.")),
                Profile("Белковый батончик", "Нормальный батончик. Нормально.",
                    Effect(CookingEffectKind.Heal, 9.0, 0.0, "Здоровье +9.")),
                Profile("Кирпич «Протеин»", "Источник белка, углеводов и сожалений.",
                    Effect(CookingEffectKind.Debuff, 6.0, 1.0, "Тяжесть в желудке."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −6."))),
        },
        new CookingRecipe
        {
            Id = "recipe-canned-stew",
            DisplayName = "Консервы «Долгий рейс»",
            Description = "Тушёнка в банке. Единственная еда, которая переживёт вас.",
            Category = CookingCategory.Preserve,
            Stations = CookingStation.StationKitchen | CookingStation.BaseKitchen,
            MinCookingSkill = 4,
            RequiredToolId = "pressure-canner",
            BaseTimeSeconds = 1_800.0,
            FuelUnits = 4.0,
            Difficulty01 = 0.50,
            OutputQuantity = 3,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 45.0,
            ShelfLifeHours = 720.0,
            CanPreserve = true,
            PoisonRisk01 = 0.03,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Plant, 2),
                new CookingRequirement(IngredientCategory.Meat, 1),
                new CookingRequirement(IngredientCategory.Water, 1),
                new CookingRequirement(IngredientCategory.Spice, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Консервы «Долгий рейс»", "Можно хранить годами. Можно есть. Можно даже с удовольствием.",
                    Effect(CookingEffectKind.Heal, 28.0, 0.0, "Здоровье +28."),
                    Effect(CookingEffectKind.Buff, 12.0, 4.0, "Сытность +12.")),
                Profile("Консервы «Долгий рейс»", "Надёжно, как отчёт о прибыли.",
                    Effect(CookingEffectKind.Heal, 18.0, 0.0, "Здоровье +18.")),
                Profile("Банка «Сюрприз»", "Внутри что-то есть. Это уже хорошо.",
                    Effect(CookingEffectKind.Debuff, 10.0, 2.0, "Сомнительный вкус."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −10."))),
        },
        new CookingRecipe
        {
            Id = "recipe-alien-salad",
            DisplayName = "Салат «Ксенобиология»",
            Description = "Чужой гриб, ягода и специя. Лаборатория не одобряет, но наука требует.",
            Category = CookingCategory.Experimental,
            Stations = CookingStation.ShipGalley | CookingStation.StationKitchen | CookingStation.BaseKitchen,
            MinCookingSkill = 5,
            BaseTimeSeconds = 420.0,
            FuelUnits = 1.0,
            Difficulty01 = 0.65,
            OutputQuantity = 2,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 55.0,
            ShelfLifeHours = 6.0,
            CanPreserve = false,
            PoisonRisk01 = 0.45,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Mushroom, 1, IngredientTag.Alien),
                new CookingRequirement(IngredientCategory.Plant, 1),
                new CookingRequirement(IngredientCategory.Spice, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Салат «Ксенобиология»", "Вкус чужой планеты. В хорошем смысле. Наверное.",
                    Effect(CookingEffectKind.Heal, 20.0, 0.0, "Здоровье +20."),
                    Effect(CookingEffectKind.Buff, 15.0, 3.0, "Сопротивление токсинам +15."),
                    Effect(CookingEffectKind.Mood, 14.0, 2.0, "Настроение +14.")),
                Profile("Салат «Ксенобиология»", "Съедобно, познавательно и слегка нервно.",
                    Effect(CookingEffectKind.Heal, 12.0, 0.0, "Здоровье +12."),
                    Effect(CookingEffectKind.Mood, 4.0, 1.0, "Настроение +4.")),
                Profile("Салат «Не для людей»", "Организм выражает протест. Громко.",
                    Effect(CookingEffectKind.Debuff, 15.0, 3.0, "Тошнота и слабость."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −15."))),
        },
        new CookingRecipe
        {
            Id = "recipe-nutrient-gel",
            DisplayName = "Питательный гель",
            Description = "Белковая паста и вода. Внешне — гель, внутренне — тоже гель.",
            Category = CookingCategory.Main,
            Stations = CookingStation.StationKitchen | CookingStation.BaseKitchen,
            MinCookingSkill = 3,
            RequiredToolId = "lab-mixer",
            BaseTimeSeconds = 600.0,
            FuelUnits = 2.0,
            Difficulty01 = 0.35,
            OutputQuantity = 2,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 32.0,
            ShelfLifeHours = 96.0,
            CanPreserve = true,
            PoisonRisk01 = 0.02,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Synthetic, 1),
                new CookingRequirement(IngredientCategory.Water, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Гель «Идеальный баланс»", "Все нутриенты на месте. Даже совесть.",
                    Effect(CookingEffectKind.Heal, 18.0, 0.0, "Здоровье +18."),
                    Effect(CookingEffectKind.Buff, 12.0, 3.0, "Регенерация +12.")),
                Profile("Питательный гель", "Полезно. Безвкусно. Честно.",
                    Effect(CookingEffectKind.Heal, 10.0, 0.0, "Здоровье +10.")),
                Profile("Гель «Серая масса»", "Технически питательно. Эмоционально — нет.",
                    Effect(CookingEffectKind.Debuff, 7.0, 2.0, "Апатия."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −7."))),
        },
        new CookingRecipe
        {
            Id = "recipe-sweet-bun",
            DisplayName = "Сладкая булочка «Комфорт»",
            Description = "Зерно, сироп и лёд. Маленькая радость в не самом радостном месте.",
            Category = CookingCategory.Dessert,
            Stations = CookingStation.ShipGalley | CookingStation.StationKitchen | CookingStation.BaseKitchen,
            MinCookingSkill = 2,
            BaseTimeSeconds = 700.0,
            FuelUnits = 2.0,
            Difficulty01 = 0.30,
            OutputQuantity = 2,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 24.0,
            ShelfLifeHours = 24.0,
            CanPreserve = false,
            PoisonRisk01 = 0.00,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Grain, 1),
                new CookingRequirement(IngredientCategory.Sweetener, 1),
                new CookingRequirement(IngredientCategory.Ice, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Булочка «Комфорт»", "Тёплая, сладкая и совершенно несправедливо вкусная.",
                    Effect(CookingEffectKind.Mood, 16.0, 2.0, "Настроение +16."),
                    Effect(CookingEffectKind.Heal, 8.0, 0.0, "Здоровье +8.")),
                Profile("Сладкая булочка «Комфорт»", "Сладко. Полезно для настроения.",
                    Effect(CookingEffectKind.Mood, 8.0, 1.0, "Настроение +8.")),
                Profile("Сладкий камень", "Булочка передумала быть булочкой.",
                    Effect(CookingEffectKind.Debuff, 5.0, 1.0, "Тяжесть."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −5."))),
        },
        new CookingRecipe
        {
            Id = "recipe-ration-reheat",
            DisplayName = "Разогретый рацион",
            Description = "Сухой рацион и вода. Кулинария на минималках.",
            Category = CookingCategory.Main,
            Stations = CookingStation.All,
            MinCookingSkill = 1,
            BaseTimeSeconds = 120.0,
            FuelUnits = 1.0,
            Difficulty01 = 0.05,
            OutputQuantity = 1,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 8.0,
            ShelfLifeHours = 48.0,
            CanPreserve = true,
            PoisonRisk01 = 0.01,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Leftover, 1, IngredientTag.Synthetic),
                new CookingRequirement(IngredientCategory.Water, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Рацион «Почти домашний»", "Тёплый, мягкий и почти напоминает еду.",
                    Effect(CookingEffectKind.Heal, 10.0, 0.0, "Здоровье +10."),
                    Effect(CookingEffectKind.Mood, 4.0, 1.0, "Настроение +4.")),
                Profile("Разогретый рацион", "Рацион. Разогретый. Всё.",
                    Effect(CookingEffectKind.Heal, 6.0, 0.0, "Здоровье +6.")),
                Profile("Тёплая картонка", "Рацион решил не разогреваться. Взаимно.",
                    Effect(CookingEffectKind.Debuff, 4.0, 1.0, "Сухость во рту."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −4."))),
        },
        new CookingRecipe
        {
            Id = "recipe-toxic-brew",
            DisplayName = "Токсичный отвар «Эксперимент»",
            Description = "Токсичная железа, вода и специя. Не еда, а научный подвиг.",
            Category = CookingCategory.Experimental,
            Stations = CookingStation.All,
            MinCookingSkill = 6,
            BaseTimeSeconds = 900.0,
            FuelUnits = 3.0,
            Difficulty01 = 0.85,
            OutputQuantity = 1,
            OutputItemId = ItemDefs.PlantFoodId,
            BaseValueCredits = 70.0,
            ShelfLifeHours = 4.0,
            CanPreserve = false,
            PoisonRisk01 = 0.90,
            Requirements =
            [
                new CookingRequirement(IngredientCategory.Toxin, 1),
                new CookingRequirement(IngredientCategory.Water, 1),
                new CookingRequirement(IngredientCategory.Spice, 1),
            ],
            QualityProfiles = Profiles(
                Profile("Отвар «Очищенный яд»", "Яд, который почему-то лечит. Наука в шоке.",
                    Effect(CookingEffectKind.Heal, 30.0, 0.0, "Здоровье +30."),
                    Effect(CookingEffectKind.Buff, 20.0, 3.0, "Сопротивление токсинам +20."),
                    Effect(CookingEffectKind.Mood, 10.0, 2.0, "Настроение +10.")),
                Profile("Токсичный отвар «Эксперимент»", "Пить можно. Один раз. Наверное.",
                    Effect(CookingEffectKind.Heal, 8.0, 0.0, "Здоровье +8."),
                    Effect(CookingEffectKind.Debuff, 8.0, 2.0, "Покалывание в пальцах.")),
                Profile("Отвар «Не пей»", "Название — единственная инструкция.",
                    Effect(CookingEffectKind.Poison, 25.0, 3.0, "Сильное отравление."),
                    Effect(CookingEffectKind.Mood, 0.0, 1.0, "Настроение −20."))),
        },
    ];

    /// <summary>Все рецепты в фиксированном порядке.</summary>
    public static IReadOnlyList<CookingRecipe> All => Recipes;

    /// <summary>Количество рецептов.</summary>
    public static int Count => Recipes.Length;

    /// <summary>Ищет рецепт по идентификатору.</summary>
    /// <param name="id">Идентификатор.</param>
    public static CookingRecipe? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < Recipes.Length; i++)
        {
            if (string.Equals(Recipes[i].Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Recipes[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет целостность каталога и возвращает список проблем.</summary>
    public static IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (CookingRecipe recipe in Recipes)
        {
            if (!ids.Add(recipe.Id))
            {
                issues.Add($"Повторяющийся id рецепта: {recipe.Id}.");
            }

            if (recipe.Stations == CookingStation.None)
            {
                issues.Add($"Рецепт {recipe.Id} не имеет станции.");
            }

            if (recipe.MinCookingSkill < 1 || recipe.MinCookingSkill > 10)
            {
                issues.Add($"Рецепт {recipe.Id} имеет навык вне 1..10.");
            }

            if (!double.IsFinite(recipe.BaseTimeSeconds) || recipe.BaseTimeSeconds <= 0.0)
            {
                issues.Add($"Рецепт {recipe.Id} имеет некорректное время.");
            }

            if (!double.IsFinite(recipe.FuelUnits) || recipe.FuelUnits < 0.0)
            {
                issues.Add($"Рецепт {recipe.Id} имеет некорректное топливо.");
            }

            if (!double.IsFinite(recipe.Difficulty01) || recipe.Difficulty01 < 0.0 || recipe.Difficulty01 > 1.0)
            {
                issues.Add($"Рецепт {recipe.Id} имеет сложность вне 0..1.");
            }

            if (recipe.OutputQuantity <= 0)
            {
                issues.Add($"Рецепт {recipe.Id} имеет неположительный выход.");
            }

            if (!double.IsFinite(recipe.ShelfLifeHours) || recipe.ShelfLifeHours <= 0.0)
            {
                issues.Add($"Рецепт {recipe.Id} имеет некорректный срок хранения.");
            }

            if (recipe.Requirements.Count == 0)
            {
                issues.Add($"Рецепт {recipe.Id} не имеет требований.");
            }

            foreach (CookingRequirement requirement in recipe.Requirements)
            {
                if (requirement.MinQuantity <= 0)
                {
                    issues.Add($"Рецепт {recipe.Id} имеет неположительное требование {requirement.Category}.");
                }
            }

            if (string.IsNullOrWhiteSpace(recipe.QualityProfiles.Masterpiece.Name)
                || string.IsNullOrWhiteSpace(recipe.QualityProfiles.Normal.Name)
                || string.IsNullOrWhiteSpace(recipe.QualityProfiles.Disaster.Name))
            {
                issues.Add($"Рецепт {recipe.Id} имеет пустое название качества.");
            }
        }

        return issues;
    }

    private static CookingQualityProfiles Profiles(
        CookingQualityProfile masterpiece,
        CookingQualityProfile normal,
        CookingQualityProfile disaster)
        => new(masterpiece, normal, disaster);

    private static CookingQualityProfile Profile(
        string name,
        string description,
        params CookingEffect[] effects)
        => new(name, description, effects);

    private static CookingEffect Effect(
        CookingEffectKind kind,
        double magnitude,
        double durationHours,
        string text)
        => new(kind, magnitude, durationHours, text);
}