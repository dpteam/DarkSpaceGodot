using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Cooking;

/// <summary>Сохраняемый запас готовой еды (DTO JSON).</summary>
public sealed class CookingGoodSave
{
    /// <summary>Идентификатор рецепта или эксперимента.</summary>
    public string? RecipeId { get; set; }

    /// <summary>Качество блюда.</summary>
    public CookingQuality Quality { get; set; }

    /// <summary>Количество порций.</summary>
    public int Quantity { get; set; }

    /// <summary>Свежесть 0..1.</summary>
    public double Freshness01 { get; set; }

    /// <summary>Место хранения.</summary>
    public StorageKind Storage { get; set; }

    /// <summary>Игровой час приготовления.</summary>
    public int CreatedAtHour { get; set; }

    /// <summary>Базовый срок хранения, часы.</summary>
    public double ShelfLifeHours { get; set; }
}

/// <summary>Сохраняемые счётчики кулинарии (DTO JSON).</summary>
public sealed class CookingStatsSave
{
    /// <summary>Приготовлено порций.</summary>
    public int CookedMeals { get; set; }

    /// <summary>Порций-шедевров.</summary>
    public int Masterpieces { get; set; }

    /// <summary>Порций «полной срани».</summary>
    public int Disasters { get; set; }

    /// <summary>Случаев отравления.</summary>
    public int Poisonings { get; set; }

    /// <summary>Израсходовано ингредиентов.</summary>
    public int IngredientsUsed { get; set; }

    /// <summary>Продано порций.</summary>
    public int MealsSold { get; set; }

    /// <summary>Выполнено контрактов.</summary>
    public int ContractsCompleted { get; set; }
}

/// <summary>Сохраняемое состояние кулинарии (DTO JSON, схема 1).</summary>
public sealed class CookingStateSave
{
    /// <summary>Версия схемы модуля.</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Известные рецепты.</summary>
    public List<string>? KnownRecipes { get; set; }

    /// <summary>Открытые эксперименты.</summary>
    public List<string>? DiscoveredExperiments { get; set; }

    /// <summary>Полученные достижения.</summary>
    public List<string>? Achievements { get; set; }

    /// <summary>Запасы готовой еды.</summary>
    public List<CookingGoodSave>? Goods { get; set; }

    /// <summary>Счётчики.</summary>
    public CookingStatsSave? Stats { get; set; }
}

/// <summary>
/// JSON-сериализация состояния кулинарии (camelCase, инвариантная культура, схема 1).
/// </summary>
/// <remarks>
/// Чтение строгое: версия схемы, перечисления, ссылки на рецепты/эксперименты/достижения и
/// дубликаты проверяются. <c>Try*</c> возвращает <see langword="false"/> вместо исключения.
/// </remarks>
public static class CookingJson
{
    /// <summary>Текущая версия схемы модуля кулинарии.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Сериализует состояние кулинарии в JSON.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Состояние равно <see langword="null"/>.</exception>
    public static string StateToJson(CookingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state.ToSaveState(), Options);
    }

    /// <summary>Разбирает состояние кулинарии из JSON со строгой проверкой.</summary>
    /// <param name="json">JSON, созданный <see cref="StateToJson"/>.</param>
    /// <exception cref="ArgumentNullException">JSON равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён или нарушает инварианты.</exception>
    public static CookingState StateFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON состояния кулинарии.");
        }

        try
        {
            CookingStateSave? save = JsonSerializer.Deserialize<CookingStateSave>(json, Options);
            if (save is null)
            {
                throw new InvalidDataException("JSON состояния кулинарии не содержит объекта.");
            }

            return CookingState.FromSaveState(save);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Повреждённый JSON состояния кулинарии.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Неподдерживаемый JSON состояния кулинарии.", ex);
        }
    }

    /// <summary>Пытается разобрать состояние кулинарии без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryStateFromJson(string? json, out CookingState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = StateFromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}