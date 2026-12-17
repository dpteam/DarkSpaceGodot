using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Реестр занятых названий и закреплённых имён сущностей (JSON schema 1).
/// </summary>
/// <remarks>
/// <para>
/// Реестр нужен для двух вещей: не выдавать двум разным постройкам одинаковое имя и
/// возвращать уже закреплённое имя при повторной генерации (стриминг, перезагрузка).
/// Сравнение имён и идентификаторов регистронезависимое через <see cref="StringComparer.OrdinalIgnoreCase"/>
/// без обращения к текущей культуре.
/// </para>
/// <para>
/// JSON сериализуется в camelCase с инвариантной культурой; перечисления — строками
/// (<see cref="JsonStringEnumConverter"/>). Схема версионируется отдельно от сейва мира и
/// golden-снимков. <see cref="FromJson"/> отвергает пустой/повреждённый JSON и чужую версию
/// схемы через <see cref="InvalidDataException"/>; <see cref="TryFromJson"/> не бросает.
/// </para>
/// </remarks>
public sealed class StructureNameRegistry
{
    /// <summary>Текущая версия схемы реестра названий.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    private readonly List<StructureNameEntry> _entries;
    private readonly ReadOnlyCollection<StructureNameEntry> _readOnlyEntries;
    private readonly Dictionary<string, StructureNameEntry> _byEntity;
    private readonly Dictionary<string, StructureNameEntry> _byName;

    /// <summary>Создаёт пустой реестр для указанного мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public StructureNameRegistry(ulong worldSeed)
    {
        WorldSeed = worldSeed;
        ContentVersion = StructureNameCatalog.ContentVersion;
        _entries = new List<StructureNameEntry>();
        _readOnlyEntries = _entries.AsReadOnly();
        _byEntity = new Dictionary<string, StructureNameEntry>(StringComparer.OrdinalIgnoreCase);
        _byName = new Dictionary<string, StructureNameEntry>(StringComparer.OrdinalIgnoreCase);
    }

    private StructureNameRegistry(ulong worldSeed, int contentVersion, List<StructureNameEntry> entries)
        : this(worldSeed)
    {
        ContentVersion = contentVersion;
        for (int i = 0; i < entries.Count && _entries.Count < StructureNamingLimits.MaxEntries; i++)
        {
            StructureNameEntry? entry = entries[i];
            if (entry is null)
            {
                continue;
            }

            string entityId = NormalizeEntityId(entry.EntityId);
            string name = NormalizeName(entry.Name);
            if (!IsValidEntityId(entityId) || !IsValidName(name))
            {
                continue;
            }

            if (!StructureKindInfo.IsDefined(entry.Kind) || !IsPatternDefined(entry.Pattern))
            {
                continue;
            }

            if (_byEntity.ContainsKey(entityId) || _byName.ContainsKey(name))
            {
                continue;
            }

            var accepted = new StructureNameEntry
            {
                EntityId = entityId,
                Kind = entry.Kind,
                Name = name,
                Pattern = entry.Pattern,
            };
            _entries.Add(accepted);
            _byEntity.Add(entityId, accepted);
            _byName.Add(name, accepted);
        }
    }

    /// <summary>Версия схемы JSON (всегда 1).</summary>
    public int SchemaVersion => CurrentSchemaVersion;

    /// <summary>Версия словарей и шаблонов, с которой создан реестр.</summary>
    public int ContentVersion { get; }

    /// <summary>Мировой сид вселенной, к которому относится реестр.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Число занятых записей.</summary>
    public int Count => _entries.Count;

    /// <summary>Записи реестра в порядке регистрации (только чтение).</summary>
    public IReadOnlyList<StructureNameEntry> Entries => _readOnlyEntries;

    /// <summary>Создаёт настройки сериализации схемы 1 (camelCase, строковые перечисления, комментарии/запятые).</summary>
    public static JsonSerializerOptions CreateOptions() => new()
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

    /// <summary>Возвращает закреплённую запись по идентификатору сущности.</summary>
    /// <param name="entityId">Идентификатор сущности.</param>
    /// <param name="entry">Найденная запись или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если сущность уже названа.</returns>
    public bool TryGet(string entityId, out StructureNameEntry? entry)
    {
        entry = null;
        string normalized = NormalizeEntityId(entityId);
        if (normalized.Length == 0)
        {
            return false;
        }

        return _byEntity.TryGetValue(normalized, out entry);
    }

    /// <summary>Возвращает запись по занятому имени.</summary>
    /// <param name="name">Отображаемое название.</param>
    /// <param name="entry">Найденная запись или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если имя уже занято.</returns>
    public bool TryGetByName(string name, out StructureNameEntry? entry)
    {
        entry = null;
        string normalized = NormalizeName(name);
        if (normalized.Length == 0)
        {
            return false;
        }

        return _byName.TryGetValue(normalized, out entry);
    }

    /// <summary>Проверяет, занято ли отображаемое имя (без учёта регистра).</summary>
    /// <param name="name">Проверяемое название.</param>
    public bool IsNameUsed(string name)
    {
        string normalized = NormalizeName(name);
        return normalized.Length > 0 && _byName.ContainsKey(normalized);
    }

    /// <summary>Проверяет, закреплено ли имя за сущностью.</summary>
    /// <param name="entityId">Идентификатор сущности.</param>
    public bool IsEntityRegistered(string entityId)
    {
        string normalized = NormalizeEntityId(entityId);
        return normalized.Length > 0 && _byEntity.ContainsKey(normalized);
    }

    /// <summary>
    /// Пытается закрепить новое уникальное имя за сущностью.
    /// </summary>
    /// <param name="entityId">Идентификатор сущности (нормализуется обрезкой пробелов).</param>
    /// <param name="kind">Вид постройки.</param>
    /// <param name="name">Отображаемое название.</param>
    /// <param name="pattern">Шаблон названия.</param>
    /// <returns>
    /// <see langword="true"/>, если запись добавлена; <see langword="false"/> при пустом/слишком
    /// длинном идентификаторе или имени, неизвестном виде/шаблоне, переполнении реестра или
    /// конфликте идентификатора либо имени.
    /// </returns>
    public bool TryRegister(string entityId, StructureKind kind, string name, StructureNamePattern pattern)
    {
        if (_entries.Count >= StructureNamingLimits.MaxEntries)
        {
            return false;
        }

        string normalizedId = NormalizeEntityId(entityId);
        string normalizedName = NormalizeName(name);
        if (!IsValidEntityId(normalizedId) || !IsValidName(normalizedName))
        {
            return false;
        }

        if (!StructureKindInfo.IsDefined(kind) || !IsPatternDefined(pattern))
        {
            return false;
        }

        if (_byEntity.ContainsKey(normalizedId) || _byName.ContainsKey(normalizedName))
        {
            return false;
        }

        var entry = new StructureNameEntry
        {
            EntityId = normalizedId,
            Kind = kind,
            Name = normalizedName,
            Pattern = pattern,
        };
        _entries.Add(entry);
        _byEntity.Add(normalizedId, entry);
        _byName.Add(normalizedName, entry);
        return true;
    }

    /// <summary>Очищает реестр, сохраняя мировой сид.</summary>
    public void Clear()
    {
        _entries.Clear();
        _byEntity.Clear();
        _byName.Clear();
    }

    /// <summary>Сериализует реестр в JSON схемы 1.</summary>
    public string ToJson()
    {
        var document = new RegistryDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            WorldSeed = WorldSeed,
            Entries = new List<StructureNameEntry>(_entries),
        };
        return JsonSerializer.Serialize(document, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON реестра схемы 1.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static StructureNameRegistry FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON реестра названий.");
        }

        try
        {
            RegistryDocument? document = JsonSerializer.Deserialize<RegistryDocument>(json, JsonOptions);
            if (document is null)
            {
                throw new InvalidDataException("JSON реестра названий не содержит объекта.");
            }

            if (document.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы реестра названий: {document.SchemaVersion}."));
            }

            int contentVersion = document.ContentVersion <= 0
                ? StructureNameCatalog.ContentVersion
                : Math.Min(document.ContentVersion, 1000);
            return new StructureNameRegistry(
                document.WorldSeed,
                contentVersion,
                document.Entries ?? new List<StructureNameEntry>());
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON реестра названий повреждён.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("JSON реестра названий имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON реестра без исключения.</summary>
    /// <param name="json">JSON реестра.</param>
    /// <param name="registry">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out StructureNameRegistry? registry)
    {
        registry = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            registry = FromJson(json);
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

    /// <summary>Нормализует идентификатор сущности: обрезает пробелы по краям.</summary>
    internal static string NormalizeEntityId(string? entityId)
        => entityId is null ? string.Empty : entityId.Trim();

    /// <summary>Нормализует отображаемое имя: обрезает края и схлопывает внутренние пробелы.</summary>
    internal static string NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string trimmed = name.Trim();
        var builder = new System.Text.StringBuilder(trimmed.Length);
        bool previousSpace = false;
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsWhiteSpace(c))
            {
                if (!previousSpace)
                {
                    builder.Append(' ');
                    previousSpace = true;
                }
            }
            else
            {
                builder.Append(c);
                previousSpace = false;
            }
        }

        return builder.ToString();
    }

    internal static bool IsPatternDefined(StructureNamePattern pattern)
    {
        for (int i = 0; i < StructureNameCatalog.Patterns.Count; i++)
        {
            if (StructureNameCatalog.Patterns[i].Pattern == pattern)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsValidEntityId(string entityId)
        => entityId.Length > 0 && entityId.Length <= StructureNamingLimits.MaxEntityIdLength;

    private static bool IsValidName(string name)
        => name.Length >= StructureNamingLimits.MinDisplayLength
            && name.Length <= StructureNamingLimits.MaxDisplayLength;

    private sealed class RegistryDocument
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;

        public int ContentVersion { get; set; } = StructureNameCatalog.ContentVersion;

        public ulong WorldSeed { get; set; }

        public List<StructureNameEntry>? Entries { get; set; } = new();
    }
}
