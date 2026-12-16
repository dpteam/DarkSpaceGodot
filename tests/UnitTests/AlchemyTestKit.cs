using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Alchemy;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие помощники тестов алхимии (без продакшн-кода).</summary>
internal static class AlchemyTestKit
{
    public const ulong WorldSeed = 0xA1C4E7_55112233UL;

    private static readonly JsonSerializerOptions SaveJsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Окружение, гарантированно проходящее условия правила (максимальные энергия и чистота).</summary>
    public static AlchemyEnvironment OptimalEnvironment(AlchemyRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        double temperature = rule.HasFiniteTemperatureRange
            ? (rule.MinTemperatureK + rule.MaxTemperatureK) * 0.5
            : Math.Min(AlchemyLimits.MaxTemperatureK, rule.MinTemperatureK + 100.0);
        temperature = Math.Clamp(temperature, AlchemyLimits.MinTemperatureK, AlchemyLimits.MaxTemperatureK);
        return new AlchemyEnvironment
        {
            TemperatureK = temperature,
            PressureKPa = Math.Max(AlchemyLimits.StandardPressureKPa, rule.MinPressureKPa),
            Energy01 = 1.0,
            Purity01 = 1.0,
            CatalystId = rule.CatalystId,
        };
    }

    /// <summary>Окружение, проходящее условия рецепта (с учётом его ужесточений).</summary>
    public static AlchemyEnvironment OptimalEnvironment(AlchemyRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        AlchemyRule rule = AlchemyRuleCatalog.FindById(recipe.RuleId)
            ?? throw new InvalidOperationException($"Рецепт {recipe.Id} ссылается на неизвестное правило.");
        double minTemp = recipe.MinTemperatureK ?? rule.MinTemperatureK;
        double maxTemp = recipe.MaxTemperatureK ?? rule.MaxTemperatureK;
        double temperature = double.IsFinite(maxTemp) ? (minTemp + maxTemp) * 0.5 : minTemp + 100.0;
        temperature = Math.Clamp(temperature, AlchemyLimits.MinTemperatureK, AlchemyLimits.MaxTemperatureK);
        double minPressure = Math.Max(rule.MinPressureKPa, recipe.MinPressureKPa ?? rule.MinPressureKPa);
        return new AlchemyEnvironment
        {
            TemperatureK = temperature,
            PressureKPa = Math.Max(AlchemyLimits.StandardPressureKPa, minPressure),
            Energy01 = 1.0,
            Purity01 = 1.0,
            CatalystId = string.IsNullOrWhiteSpace(recipe.CatalystId) ? rule.CatalystId : recipe.CatalystId,
        };
    }

    /// <summary>Доступные реагенты под рецепт (с запасом ×10).</summary>
    public static Dictionary<AlchemyElement, int> AvailableFor(AlchemyRecipe recipe, int multiplier = 10)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var available = new Dictionary<AlchemyElement, int>();
        for (int i = 0; i < recipe.Ingredients.Count; i++)
        {
            AlchemyIngredient ingredient = recipe.Ingredients[i];
            available[ingredient.Element] = available.TryGetValue(ingredient.Element, out int current)
                ? current + (ingredient.Count * multiplier)
                : ingredient.Count * multiplier;
        }

        return available;
    }

    /// <summary>Строковое представление ресурса для сравнения детерминизма.</summary>
    public static string FormatResource(ProceduralResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        var parts = new List<string>
        {
            resource.Id.ToString("x16", CultureInfo.InvariantCulture),
            resource.Seed.ToString("x16", CultureInfo.InvariantCulture),
            resource.Name,
            resource.Slug,
            resource.ResultElement.ToString(),
            resource.School.ToString(),
            resource.Rarity.ToString(),
            resource.Form.ToString(),
            ((int)resource.Tags).ToString(CultureInfo.InvariantCulture),
            resource.UnitValue.ToString("R", CultureInfo.InvariantCulture),
            resource.DensityKgPerM3.ToString("R", CultureInfo.InvariantCulture),
            resource.Stability01.ToString("R", CultureInfo.InvariantCulture),
            resource.Potency01.ToString("R", CultureInfo.InvariantCulture),
            resource.Purity01.ToString("R", CultureInfo.InvariantCulture),
            resource.HexColor,
            resource.Origin.ToString(),
            resource.Biome?.ToString() ?? "-",
            resource.OriginDetail,
            resource.CompatibleItemId.ToString(CultureInfo.InvariantCulture),
            resource.InventoryKind.ToString(),
            resource.UnitWeightKg.ToString("R", CultureInfo.InvariantCulture),
            resource.StackLimit.ToString(CultureInfo.InvariantCulture),
            resource.Description,
        };
        for (int i = 0; i < resource.Elements.Count; i++)
        {
            parts.Add("e:" + resource.Elements[i]);
        }

        for (int i = 0; i < resource.Effects.Count; i++)
        {
            AlchemyEffect effect = resource.Effects[i];
            parts.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"fx:{effect.Kind}:{effect.Magnitude01:R}:{effect.Text}"));
        }

        return string.Join("|", parts);
    }

    /// <summary>Строковое представление результата опыта для сравнения детерминизма.</summary>
    public static string FormatResult(AlchemyResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var parts = new List<string>
        {
            result.IsSuccess.ToString(),
            result.Outcome.ToString(),
            result.ErrorCode.ToString(),
            result.RuleId ?? "-",
            result.RecipeId ?? "-",
            result.OutputElement?.ToString() ?? "-",
            result.OutputQuality01.ToString("R", CultureInfo.InvariantCulture),
            result.OutputQuantity.ToString(CultureInfo.InvariantCulture),
            result.Risk01.ToString("R", CultureInfo.InvariantCulture),
            result.RollBasisPoints.ToString(CultureInfo.InvariantCulture),
            result.ExplosionPressureKPa.ToString("R", CultureInfo.InvariantCulture),
            result.Message,
        };
        parts.Add("se:" + string.Join(",", result.SideEffectIds));
        foreach (KeyValuePair<AlchemyElement, int> pair in result.Consumed)
        {
            parts.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"c:{pair.Key}={pair.Value}"));
        }

        parts.Add("m:" + string.Join(",", result.MissingElements));
        return string.Join("|", parts);
    }

    /// <summary>Сериализует DTO ресурса тестовыми опциями (для проверки битых данных).</summary>
    public static string SerializeSave(AlchemyResourceSave save)
        => JsonSerializer.Serialize(save, SaveJsonOptions);

    /// <summary>Сериализует DTO состояния тестовыми опциями.</summary>
    public static string SerializeState(AlchemySaveState save)
        => JsonSerializer.Serialize(save, SaveJsonOptions);

    /// <summary>Создаёт изменяемую копию DTO ресурса из валидного ресурса.</summary>
    public static AlchemyResourceSave ToSave(ProceduralResource resource)
        => AlchemyJson.ResourceToSave(resource);

    /// <summary>Проверяет, что машинный идентификатор состоит из допустимых символов.</summary>
    public static bool IsValidSlugChar(char c)
        => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';

    /// <summary>Проверяет, что имя состоит из русских букв (включая ё), пробелов и заглавной первой буквы.</summary>
    public static bool IsValidRussianName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        if (!char.IsUpper(name[0]))
        {
            return false;
        }

        bool previousSpace = false;
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (c == ' ')
            {
                if (i == 0 || i == name.Length - 1 || previousSpace)
                {
                    return false;
                }

                previousSpace = true;
                continue;
            }

            previousSpace = false;
            bool russian = c is >= 'А' and <= 'Я' or >= 'а' and <= 'я' or 'Ё' or 'ё';
            if (!russian)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Находит корень репозитория по DarkSpace.sln.</summary>
    public static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}