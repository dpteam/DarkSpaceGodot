using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.MathCore;

/// <summary>
/// Сохраняемое состояние математического ядра: версия набора, выбранные константы,
/// открытые головоломки и найденные резонансные ключи.
/// </summary>
/// <remarks>
/// <para>
/// JSON — camelCase, <c>System.Text.Json</c>, инвариантная культура, без дат, ГПСЧ и
/// платформенно-зависимых значений. Схема версионируется (<see cref="CurrentSchemaVersion"/>);
/// версия каталога констант входит в состояние и в производные сиды.
/// </para>
/// <para>
/// Чтение строгое: неверная версия, неизвестный идентификатор, дубликат или превышение лимита
/// дают <see cref="InvalidDataException"/>. Для мягкого восстановления повреждённых данных
/// предназначен <see cref="Clamped"/>, который удаляет неизвестные идентификаторы и дубликаты.
/// </para>
/// </remarks>
public sealed class MathCoreState
{
    /// <summary>Текущая версия схемы JSON модуля.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число выбранных констант.</summary>
    public const int MaxSelectedConstants = 64;

    /// <summary>Максимальное число открытых головоломок.</summary>
    public const int MaxDiscoveredPuzzles = 512;

    /// <summary>Максимальное число найденных резонансных ключей.</summary>
    public const int MaxResonanceKeys = 64;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.Strict,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
    };

    /// <summary>Версия схемы состояния.</summary>
    [JsonRequired]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия каталога математических констант.</summary>
    [JsonRequired]
    public int CatalogVersion { get; set; } = MathConstantCatalog.CatalogVersion;

    /// <summary>Идентификаторы выбранных (открытых) констант.</summary>
    [JsonRequired]
    public List<string>? SelectedConstants { get; set; } = new();

    /// <summary>Идентификаторы решённых головоломок.</summary>
    [JsonRequired]
    public List<string>? DiscoveredPuzzles { get; set; } = new();

    /// <summary>Идентификаторы найденных резонансных ключей.</summary>
    [JsonRequired]
    public List<string>? ResonanceKeys { get; set; } = new();

    /// <summary>Создаёт пустое состояние с текущими версиями схемы и каталога.</summary>
    /// <returns>Новое состояние без выбранных элементов.</returns>
    public static MathCoreState CreateDefault() => new();

    /// <summary>
    /// Мягко нормализует состояние: канонизирует идентификаторы, удаляет неизвестные и дубликаты,
    /// применяет лимиты и выставляет текущие версии.
    /// </summary>
    /// <returns>Новое нормализованное состояние.</returns>
    public MathCoreState Clamped()
    {
        return new MathCoreState
        {
            SchemaVersion = CurrentSchemaVersion,
            CatalogVersion = MathConstantCatalog.CatalogVersion,
            SelectedConstants = NormalizeIds<MathConstantDefinition>(
                SelectedConstants,
                MathConstantCatalog.TryGet,
                MaxSelectedConstants),
            DiscoveredPuzzles = NormalizeIds<MathPuzzleDefinition>(
                DiscoveredPuzzles,
                MathPuzzleCatalog.TryGet,
                MaxDiscoveredPuzzles),
            ResonanceKeys = NormalizeIds<ArchitectKeyDefinition>(
                ResonanceKeys,
                MathResonanceCatalog.TryGet,
                MaxResonanceKeys),
        };
    }

    /// <summary>Проверяет состояние и бросает исключение при повреждённых данных.</summary>
    /// <exception cref="InvalidDataException">Если версии, списки или идентификаторы некорректны.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы математического ядра: {SchemaVersion}.");
        }

        if (CatalogVersion != MathConstantCatalog.CatalogVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия каталога констант: {CatalogVersion}.");
        }

        ValidateIds<MathConstantDefinition>(SelectedConstants, "SelectedConstants", MaxSelectedConstants, MathConstantCatalog.TryGet);
        ValidateIds<MathPuzzleDefinition>(DiscoveredPuzzles, "DiscoveredPuzzles", MaxDiscoveredPuzzles, MathPuzzleCatalog.TryGet);
        ValidateIds<ArchitectKeyDefinition>(ResonanceKeys, "ResonanceKeys", MaxResonanceKeys, MathResonanceCatalog.TryGet);
    }

    /// <summary>Сериализует состояние в детерминированный JSON camelCase.</summary>
    /// <param name="state">Состояние.</param>
    /// <returns>JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние не прошло проверку.</exception>
    public static string ToJson(MathCoreState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Validate();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в детерминированный JSON camelCase.</summary>
    /// <returns>JSON-строка.</returns>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON и строго проверяет состояние.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(MathCoreState)"/>.</param>
    /// <returns>Валидное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или нарушает инварианты.</exception>
    public static MathCoreState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON состояния математического ядра.");
        }

        MathCoreState? state;
        try
        {
            state = JsonSerializer.Deserialize<MathCoreState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Повреждённый JSON состояния математического ядра.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException(
                "Неподдерживаемая структура JSON состояния математического ядра.",
                ex);
        }

        if (state is null)
        {
            throw new InvalidDataException("JSON не содержит состояния математического ядра.");
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать состояние без исключения.</summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если JSON корректен.</returns>
    public static bool TryFromJson(string? json, out MathCoreState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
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

    private static void ValidateIds<T>(
        List<string>? ids,
        string field,
        int limit,
        TryResolve<T> resolver)
        where T : class
    {
        if (ids is null)
        {
            throw new InvalidDataException($"Поле {field} отсутствует.");
        }

        if (ids.Count > limit)
        {
            throw new InvalidDataException($"Поле {field} превышает лимит {limit}.");
        }

        var seen = new List<string>();
        for (int i = 0; i < ids.Count; i++)
        {
            string? id = ids[i];
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new InvalidDataException($"Поле {field} содержит пустой идентификатор.");
            }

            if (!resolver(id, out T? resolved) || resolved is null)
            {
                throw new InvalidDataException($"Поле {field} содержит неизвестный идентификатор «{id}».");
            }

            for (int j = 0; j < seen.Count; j++)
            {
                if (string.Equals(seen[j], id, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Поле {field} содержит дубликат «{id}».");
                }
            }

            seen.Add(id);
        }
    }

    private static List<string> NormalizeIds<T>(
        List<string>? ids,
        TryResolve<T> resolver,
        int limit)
        where T : class
    {
        var result = new List<string>();
        if (ids is null)
        {
            return result;
        }

        for (int i = 0; i < ids.Count && result.Count < limit; i++)
        {
            string? id = ids[i];
            if (string.IsNullOrWhiteSpace(id) || !resolver(id, out T? resolved) || resolved is null)
            {
                continue;
            }

            string canonical = GetCanonicalId(resolved);
            bool duplicate = false;
            for (int j = 0; j < result.Count; j++)
            {
                if (string.Equals(result[j], canonical, StringComparison.OrdinalIgnoreCase))
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                result.Add(canonical);
            }
        }

        return result;
    }

    private static string GetCanonicalId<T>(T value)
        where T : class
        => value switch
        {
            MathConstantDefinition constant => constant.Id,
            MathPuzzleDefinition puzzle => puzzle.Id,
            ArchitectKeyDefinition key => key.Id,
            _ => string.Empty,
        };

    private delegate bool TryResolve<T>(string? id, out T? value)
        where T : class;
}