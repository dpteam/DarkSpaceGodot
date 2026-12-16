using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// JSON-сериализация процедурных ресурсов, их снимков и состояния алхимии.
/// </summary>
/// <remarks>
/// <para>
/// Формат: camelCase, инвариантная культура, перечисления — строками camelCase, 64-битные
/// идентификаторы — hex-строками (16 символов), чтобы JSON оставался точным в JavaScript и
/// других рантаймах без 64-битных чисел. Комментарии и висячие запятые при чтении допускаются,
/// числа читаются из строк.
/// </para>
/// <para>
/// Чтение строгое: проверяются версия схемы, версии контента/правил, длины строк, допустимость
/// перечислений, диапазоны чисел, соответствие результата сочетанию стихий, машинный идентификатор,
/// эффекты, ссылки на предметы инвентаря и целостность состояния. Любое нарушение —
/// <see cref="InvalidDataException"/>; <c>Try*</c> возвращает <see langword="false"/> без исключений.
/// </para>
/// </remarks>
public static class AlchemyJson
{
    /// <summary>Текущая версия схемы модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Сериализует процедурный ресурс в JSON camelCase.</summary>
    /// <param name="resource">Ресурс.</param>
    /// <exception cref="ArgumentNullException">Ресурс равен <see langword="null"/>.</exception>
    /// <exception cref="AlchemyException">Ресурс содержит некорректные данные.</exception>
    public static string ResourceToJson(ProceduralResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        return JsonSerializer.Serialize(ResourceToSave(resource), JsonOptions);
    }

    /// <summary>Разбирает и строго проверяет процедурный ресурс из JSON.</summary>
    /// <param name="json">JSON, созданный <see cref="ResourceToJson"/>.</param>
    /// <exception cref="ArgumentNullException">JSON равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пустой, повреждён или нарушает инварианты.</exception>
    public static ProceduralResource ResourceFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        AlchemyResourceSave save = Deserialize<AlchemyResourceSave>(json, "процедурного ресурса");
        return ResourceFromSave(save);
    }

    /// <summary>Пытается разобрать ресурс без исключения.</summary>
    /// <param name="json">JSON ресурса.</param>
    /// <param name="resource">Результат или <see langword="null"/>.</param>
    public static bool TryResourceFromJson(string? json, out ProceduralResource? resource)
    {
        resource = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            resource = ResourceFromJson(json);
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
        catch (AlchemyException)
        {
            return false;
        }
    }

    /// <summary>Сериализует снимок ресурса в JSON camelCase.</summary>
    /// <param name="snapshot">Снимок.</param>
    public static string SnapshotToJson(AlchemyResourceSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return ResourceToJson(snapshot.ToResource());
    }

    /// <summary>Разбирает снимок ресурса из JSON со строгой проверкой.</summary>
    /// <param name="json">JSON, созданный <see cref="SnapshotToJson"/>.</param>
    public static AlchemyResourceSnapshot SnapshotFromJson(string json)
        => ResourceFromJson(json).ToSnapshot();

    /// <summary>Пытается разобрать снимок ресурса без исключения.</summary>
    /// <param name="json">JSON снимка.</param>
    /// <param name="snapshot">Результат или <see langword="null"/>.</param>
    public static bool TrySnapshotFromJson(string? json, out AlchemyResourceSnapshot? snapshot)
    {
        snapshot = null;
        if (!TryResourceFromJson(json, out ProceduralResource? resource) || resource is null)
        {
            return false;
        }

        snapshot = resource.ToSnapshot();
        return true;
    }

    /// <summary>Сериализует состояние алхимии в JSON camelCase (списки отсортированы).</summary>
    /// <param name="state">Состояние.</param>
    public static string StateToJson(AlchemyState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state.ToSaveState(), JsonOptions);
    }

    /// <summary>Разбирает состояние алхимии из JSON со строгой проверкой.</summary>
    /// <param name="json">JSON, созданный <see cref="StateToJson"/>.</param>
    /// <exception cref="InvalidDataException">JSON повреждён или данные противоречивы.</exception>
    public static AlchemyState StateFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        AlchemySaveState save = Deserialize<AlchemySaveState>(json, "состояния алхимии");
        try
        {
            return AlchemyState.FromSaveState(save);
        }
        catch (AlchemyException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    /// <summary>Пытается разобрать состояние алхимии без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryStateFromJson(string? json, out AlchemyState? state)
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

    /// <summary>Преобразует ресурс в сохраняемую модель с клампами чисел.</summary>
    /// <param name="resource">Ресурс.</param>
    /// <exception cref="ArgumentNullException">Ресурс равен <see langword="null"/>.</exception>
    /// <exception cref="AlchemyException">Ресурс содержит неизвестную стихию или некорректное имя.</exception>
    public static AlchemyResourceSave ResourceToSave(ProceduralResource resource)
    {
        ArgumentNullException.ThrowIfNull(resource);
        string name = RequireTextForWrite(resource.Name, "Name", AlchemyLimits.MinNameLength, AlchemyLimits.MaxNameLength);
        string originDetail = RequireTextForWrite(
            resource.OriginDetail,
            "OriginDetail",
            1,
            AlchemyLimits.MaxOriginDetailLength);
        string description = RequireTextForWrite(
            resource.Description,
            "Description",
            1,
            AlchemyLimits.MaxDescriptionLength);
        string slug = string.IsNullOrWhiteSpace(resource.Slug)
            ? ProceduralResourceGenerator.CreateSlug(resource.Elements, resource.Id)
            : resource.Slug;
        var elements = new List<string>(resource.Elements.Count);
        for (int i = 0; i < resource.Elements.Count; i++)
        {
            elements.Add(ElementCatalog.Get(resource.Elements[i]).Id);
        }

        var effects = new List<AlchemyEffectSave>(resource.Effects.Count);
        for (int i = 0; i < resource.Effects.Count; i++)
        {
            AlchemyEffect effect = resource.Effects[i];
            effects.Add(new AlchemyEffectSave
            {
                Kind = effect.Kind,
                Magnitude01 = AlchemyLimits.Clamp01(effect.Magnitude01),
                Text = Truncate(effect.Text, AlchemyLimits.MaxEffectTextLength),
            });
        }

        return new AlchemyResourceSave
        {
            Id = ToHex(resource.Id),
            Seed = ToHex(resource.Seed),
            Name = name,
            Slug = slug,
            Elements = elements,
            ResultElement = ElementCatalog.Get(resource.ResultElement).Id,
            School = resource.School,
            Rarity = resource.Rarity,
            Form = resource.Form,
            Tags = (int)resource.Tags,
            Effects = effects,
            UnitValue = AlchemyLimits.ClampValue(resource.UnitValue),
            DensityKgPerM3 = AlchemyLimits.ClampDensity(resource.DensityKgPerM3),
            Stability01 = AlchemyLimits.Clamp01(resource.Stability01),
            Potency01 = AlchemyLimits.Clamp01(resource.Potency01),
            Purity01 = AlchemyLimits.Clamp01(resource.Purity01),
            HexColor = NormalizeHexColor(resource.HexColor),
            Origin = resource.Origin,
            Biome = resource.Biome,
            OriginDetail = originDetail,
            CompatibleItemId = resource.CompatibleItemId,
            InventoryKind = resource.InventoryKind,
            UnitWeightKg = Math.Clamp(
                resource.UnitWeightKg,
                AlchemyLimits.MinUnitWeightKg,
                AlchemyLimits.MaxUnitWeightKg),
            StackLimit = Math.Clamp(resource.StackLimit, 1, AlchemyLimits.MaxStack),
            Description = description,
        };
    }

    /// <summary>Восстанавливает ресурс из сохраняемой модели со строгой проверкой.</summary>
    /// <param name="save">Сохраняемая модель.</param>
    /// <exception cref="ArgumentNullException">Модель равна <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Данные повреждены или нарушают инварианты.</exception>
    public static ProceduralResource ResourceFromSave(AlchemyResourceSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        ulong id = RequireHex(save.Id, "Id");
        ulong seed = RequireHex(save.Seed, "Seed");
        string name = RequireText(save.Name, "Name", AlchemyLimits.MinNameLength, AlchemyLimits.MaxNameLength);
        string originDetail = RequireText(
            save.OriginDetail,
            "OriginDetail",
            1,
            AlchemyLimits.MaxOriginDetailLength);
        string description = RequireText(
            save.Description,
            "Description",
            1,
            AlchemyLimits.MaxDescriptionLength);

        if (save.Elements is null
            || save.Elements.Count < AlchemyLimits.MinElements
            || save.Elements.Count > AlchemyLimits.MaxElements)
        {
            throw new InvalidDataException("Некорректное число стихий в ресурсе.");
        }

        var elements = new List<AlchemyElement>(save.Elements.Count);
        var seenElements = new HashSet<AlchemyElement>();
        for (int i = 0; i < save.Elements.Count; i++)
        {
            ElementDef? definition = ElementCatalog.FindById(save.Elements[i]);
            if (definition is null)
            {
                throw new InvalidDataException("Неизвестная стихия в ресурсе.");
            }

            if (!seenElements.Add(definition.Element))
            {
                throw new InvalidDataException("Дублирующаяся стихия в ресурсе.");
            }

            elements.Add(definition.Element);
        }

        ElementDef? resultDefinition = ElementCatalog.FindById(save.ResultElement);
        if (resultDefinition is null)
        {
            throw new InvalidDataException("Неизвестная стихия-результат в ресурсе.");
        }

        ElementCombination? combination = ElementCatalog.GetCombination(elements[0], elements[1]);
        if (combination is null || combination.Result != resultDefinition.Element)
        {
            throw new InvalidDataException("Стихия-результат не соответствует сочетанию первых двух стихий.");
        }

        if (!Enum.IsDefined(save.School)
            || !Enum.IsDefined(save.Rarity)
            || !Enum.IsDefined(save.Form)
            || !Enum.IsDefined(save.Origin)
            || !Enum.IsDefined(save.InventoryKind))
        {
            throw new InvalidDataException("Неизвестное перечисление в ресурсе.");
        }

        if (save.Biome is { } biome && !Enum.IsDefined(biome))
        {
            throw new InvalidDataException("Неизвестный биом в ресурсе.");
        }

        if (save.Tags <= 0 || (save.Tags & ~AlchemyLimits.AllTagsMask) != 0)
        {
            throw new InvalidDataException("Некорректная маска тегов ресурса.");
        }

        string slug = RequireText(save.Slug, "Slug", 1, AlchemyLimits.MaxSlugLength);
        string expectedSlug = ProceduralResourceGenerator.CreateSlug(elements, id);
        if (!string.Equals(slug, expectedSlug, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Машинный идентификатор ресурса не соответствует стихиям и id.");
        }

        AlchemyEffect[] effects = ReadEffects(save.Effects);
        RequireFinite(save.UnitValue, "UnitValue");
        RequireFinite(save.DensityKgPerM3, "DensityKgPerM3");
        RequireFinite(save.Stability01, "Stability01");
        RequireFinite(save.Potency01, "Potency01");
        RequireFinite(save.Purity01, "Purity01");
        RequireFinite(save.UnitWeightKg, "UnitWeightKg");
        if (save.UnitValue < AlchemyLimits.MinUnitValue || save.UnitValue > AlchemyLimits.MaxUnitValue)
        {
            throw new InvalidDataException("Ценность ресурса вне допустимого диапазона.");
        }

        if (save.DensityKgPerM3 < AlchemyLimits.MinDensityKgPerM3
            || save.DensityKgPerM3 > AlchemyLimits.MaxDensityKgPerM3)
        {
            throw new InvalidDataException("Плотность ресурса вне допустимого диапазона.");
        }

        if (!IsFraction(save.Stability01) || !IsFraction(save.Potency01) || !IsFraction(save.Purity01))
        {
            throw new InvalidDataException("Доли ресурса должны быть в диапазоне 0..1.");
        }

        if (save.UnitWeightKg < AlchemyLimits.MinUnitWeightKg || save.UnitWeightKg > AlchemyLimits.MaxUnitWeightKg)
        {
            throw new InvalidDataException("Вес единицы ресурса вне допустимого диапазона.");
        }

        if (save.StackLimit < 1 || save.StackLimit > AlchemyLimits.MaxStack)
        {
            throw new InvalidDataException("Лимит стека ресурса вне допустимого диапазона.");
        }

        if (!IsHexColor(save.HexColor))
        {
            throw new InvalidDataException("Некорректный цвет ресурса.");
        }

        if (save.CompatibleItemId < 0)
        {
            throw new InvalidDataException("Отрицательный идентификатор совместимого предмета.");
        }

        if (save.CompatibleItemId > 0 && !ItemDefs.TryGet(save.CompatibleItemId, out _))
        {
            throw new InvalidDataException("Неизвестный совместимый предмет ресурса.");
        }

        return new ProceduralResource
        {
            Id = id,
            Seed = seed,
            Name = name,
            Slug = slug,
            Elements = elements,
            ResultElement = resultDefinition.Element,
            School = save.School,
            Rarity = save.Rarity,
            Form = save.Form,
            Tags = (ElementTag)save.Tags,
            Effects = effects,
            UnitValue = save.UnitValue,
            DensityKgPerM3 = save.DensityKgPerM3,
            Stability01 = save.Stability01,
            Potency01 = save.Potency01,
            Purity01 = save.Purity01,
            HexColor = NormalizeHexColor(save.HexColor),
            Origin = save.Origin,
            Biome = save.Biome,
            OriginDetail = originDetail,
            CompatibleItemId = save.CompatibleItemId,
            InventoryKind = save.InventoryKind,
            UnitWeightKg = save.UnitWeightKg,
            StackLimit = save.StackLimit,
            Description = description,
        };
    }

    private static AlchemyEffect[] ReadEffects(List<AlchemyEffectSave>? effects)
    {
        if (effects is null || effects.Count < 1 || effects.Count > AlchemyLimits.MaxEffects)
        {
            throw new InvalidDataException("Некорректное число эффектов ресурса.");
        }

        var result = new AlchemyEffect[effects.Count];
        var seen = new HashSet<AlchemyEffectKind>();
        for (int i = 0; i < effects.Count; i++)
        {
            AlchemyEffectSave? effect = effects[i];
            if (effect is null || !Enum.IsDefined(effect.Kind) || effect.Kind == AlchemyEffectKind.None)
            {
                throw new InvalidDataException("Неизвестный эффект ресурса.");
            }

            if (!seen.Add(effect.Kind))
            {
                throw new InvalidDataException("Дублирующийся эффект ресурса.");
            }

            RequireFinite(effect.Magnitude01, "Effect.Magnitude01");
            if (!IsFraction(effect.Magnitude01))
            {
                throw new InvalidDataException("Сила эффекта вне диапазона 0..1.");
            }

            string text = RequireText(effect.Text, "Effect.Text", 1, AlchemyLimits.MaxEffectTextLength);
            result[i] = new AlchemyEffect(effect.Kind, effect.Magnitude01, text);
        }

        return result;
    }

    private static T Deserialize<T>(string json, string what)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Пустой JSON {what}."));
        }

        T? value;
        try
        {
            value = JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"JSON {what} повреждён."),
                ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"JSON {what} имеет неподдерживаемый формат."),
                ex);
        }

        return value ?? throw new InvalidDataException(
            string.Create(CultureInfo.InvariantCulture, $"JSON {what} не содержит данных."));
    }

    private static ulong RequireHex(string? value, string field)
    {
        if (value is null || value.Length != 16)
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Поле {field} должно быть hex-строкой из 16 символов."));
        }

        if (!ulong.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong result))
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Поле {field} содержит некорректный hex."));
        }

        return result;
    }

    private static string ToHex(ulong value) => value.ToString("x16", CultureInfo.InvariantCulture);

    private static string RequireText(string? value, string field, int minLength, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Поле {field} не должно быть пустым."));
        }

        if (value.Length < minLength || value.Length > maxLength)
        {
            throw new InvalidDataException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Длина поля {field} должна быть {minLength}..{maxLength}."));
        }

        if (!string.Equals(value, value.Trim(), StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Поле {field} не должно иметь пробелов по краям."));
        }

        return value;
    }

    private static string RequireTextForWrite(string value, string field, int minLength, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length < minLength || value.Length > maxLength)
        {
            throw new AlchemyException(
                AlchemyErrorCode.InvalidInput,
                string.Create(CultureInfo.InvariantCulture, $"Поле {field} некорректно для записи."));
        }

        return value;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Эффект";
        }

        return value.Length <= maxLength ? value : value[..maxLength].TrimEnd();
    }

    private static void RequireFinite(double value, string field)
    {
        if (!double.IsFinite(value))
        {
            throw new InvalidDataException(
                string.Create(CultureInfo.InvariantCulture, $"Неконечное значение поля {field}."));
        }
    }

    private static bool IsFraction(double value) => value >= 0.0 && value <= 1.0;

    private static bool IsHexColor(string? value)
    {
        if (value is null || value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < value.Length; i++)
        {
            char c = value[i];
            bool digit = c is >= '0' and <= '9';
            bool upper = c is >= 'A' and <= 'F';
            bool lower = c is >= 'a' and <= 'f';
            if (!digit && !upper && !lower)
            {
                return false;
            }
        }

        return true;
    }

    private static string NormalizeHexColor(string? value)
    {
        if (value is null || !IsHexColor(value))
        {
            return "#FFFFFF";
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"#{char.ToUpperInvariant(value[1])}{char.ToUpperInvariant(value[2])}" +
            $"{char.ToUpperInvariant(value[3])}{char.ToUpperInvariant(value[4])}" +
            $"{char.ToUpperInvariant(value[5])}{char.ToUpperInvariant(value[6])}");
    }
}