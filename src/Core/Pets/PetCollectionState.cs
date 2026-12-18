using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Pets;

/// <summary>Запись питомца в коллекции игрока (сохраняемые данные без runtime-позиции).</summary>
public sealed class OwnedPet
{
    /// <summary>Уникальный ненулевой сид экземпляра.</summary>
    public ulong InstanceSeed { get; set; }

    /// <summary>Ключ вида в <see cref="PetCatalog"/>.</summary>
    public string DefinitionKey { get; set; } = string.Empty;

    /// <summary>Имя питомца.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Суммарный опыт (уровень вычисляется из него).</summary>
    public int Experience { get; set; }

    /// <summary>Привязанность 0…100.</summary>
    public double Affection { get; set; } = PetRules.DefaultAffection;

    /// <summary>Голод 0…100.</summary>
    public double Hunger { get; set; } = PetRules.DefaultHunger;

    /// <summary>Настроение 0…100.</summary>
    public double Mood { get; set; } = PetRules.DefaultMood;

    /// <summary>Текущий уровень (производный от <see cref="Experience"/>).</summary>
    public int Level => PetProgression.LevelForExperience(Experience);

    /// <summary>Описание вида питомца или <see langword="null"/>, если ключ неизвестен.</summary>
    public PetDefinition? Definition => PetCatalog.Find(DefinitionKey);

    /// <summary>Доступна ли эволюция на текущем уровне.</summary>
    public bool CanEvolve => Definition is { } definition && PetProgression.CanEvolve(definition, Level);

    internal OwnedPet Clone() => new()
    {
        InstanceSeed = InstanceSeed,
        DefinitionKey = DefinitionKey,
        Name = Name,
        Experience = Experience,
        Affection = Affection,
        Hunger = Hunger,
        Mood = Mood,
    };
}

/// <summary>Итог начисления опыта питомцу.</summary>
/// <param name="InstanceSeed">Сид экземпляра.</param>
/// <param name="OldLevel">Уровень до начисления.</param>
/// <param name="NewLevel">Уровень после начисления.</param>
/// <param name="LevelsGained">Сколько уровней получено.</param>
/// <param name="CanEvolve">Доступна ли эволюция после начисления.</param>
public sealed record PetExperienceResult(
    ulong InstanceSeed,
    int OldLevel,
    int NewLevel,
    int LevelsGained,
    bool CanEvolve);

/// <summary>
/// Коллекция питомцев игрока: 1 активный питомец + запас в питомнике (до 8 мест), прокачка,
/// эволюция, привязанность/потребности и JSON-сохранение.
/// </summary>
/// <remarks>
/// <para>
/// Класс чистый и детерминированный. Лимиты: <see cref="MaxActiveCount"/> = 1 активный слот,
/// <see cref="MaxKennelCount"/> = 8 мест в питомнике, всего <see cref="MaxRosterCount"/> = 9 питомцев.
/// Активный питомец хранится по сиду экземпляра; сменить активного можно только на уже имеющегося.
/// </para>
/// <para>
/// JSON — camelCase, инвариантная культура, <c>schemaVersion = 1</c>, <c>catalogVersion = 1</c>.
/// При чтении битые/неизвестные записи отбрасываются, значения клампятся, уровень пересчитывается
/// из опыта. <see cref="ToJson"/> сначала вызывает <see cref="Normalize"/>, поэтому round-trip стабилен.
/// </para>
/// </remarks>
public sealed class PetCollectionState
{
    /// <summary>Текущая версия схемы JSON коллекции.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Сколько питомцев может быть активно одновременно (1).</summary>
    public const int MaxActiveCount = 1;

    /// <summary>Сколько питомцев помещается в питомник (запас, 8).</summary>
    public const int MaxKennelCount = 8;

    /// <summary>Общий лимит коллекции: 1 активный + 8 в питомнике (9).</summary>
    public const int MaxRosterCount = MaxActiveCount + MaxKennelCount;

    private const int MaxNameLength = 48;

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private readonly List<OwnedPet> _pets = new();
    private readonly ReadOnlyCollection<OwnedPet> _readOnlyPets;

    /// <summary>Создаёт пустую коллекцию питомцев.</summary>
    public PetCollectionState()
    {
        _readOnlyPets = _pets.AsReadOnly();
    }

    /// <summary>Версия схемы коллекции (после нормализации — <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Сид активного питомца (0 — активный не выбран).</summary>
    public ulong ActiveInstanceSeed { get; private set; }

    /// <summary>
    /// Призван ли активный питомец в мир (виден рядом с игроком). По умолчанию — нет:
    /// питомца сначала покупают в станционном питомнике, затем призывают клавишей вызова.
    /// </summary>
    public bool IsSummoned { get; private set; }

    /// <summary>Все питомцы коллекции в порядке добавления.</summary>
    public IReadOnlyList<OwnedPet> Pets => _readOnlyPets;

    /// <summary>Сколько питомцев в коллекции.</summary>
    public int Count => _pets.Count;

    /// <summary>Активный питомец или <see langword="null"/>.</summary>
    public OwnedPet? ActivePet => ActiveInstanceSeed == 0 ? null : Find(ActiveInstanceSeed);

    /// <summary>Сколько питомцев сейчас активно (0 или 1).</summary>
    public int ActiveCount => ActivePet is null ? 0 : 1;

    /// <summary>Сколько питомцев в питомнике (запас, без активного).</summary>
    public int KennelCount => Count - ActiveCount;

    /// <summary>Заполнена ли коллекция до предела.</summary>
    public bool IsFull => _pets.Count >= MaxRosterCount;

    /// <summary>Находит питомца коллекции по сиду экземпляра.</summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    public OwnedPet? Find(ulong instanceSeed)
    {
        if (instanceSeed == 0)
        {
            return null;
        }

        foreach (OwnedPet pet in _pets)
        {
            if (pet.InstanceSeed == instanceSeed)
            {
                return pet;
            }
        }

        return null;
    }

    /// <summary>
    /// Добавляет питомца из предложения. Первый добавленный питомец автоматически становится активным.
    /// </summary>
    /// <param name="offer">Предложение получения питомца.</param>
    /// <returns>Итог добавления.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="offer"/> равен <see langword="null"/>.</exception>
    public PetAcquireOutcome Acquire(PetAcquisitionOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        if (offer.InstanceSeed == 0)
        {
            return PetAcquireOutcome.Invalid;
        }

        PetDefinition? definition = PetCatalog.Find(offer.DefinitionKey);
        if (definition is null)
        {
            return PetAcquireOutcome.Unknown;
        }

        if (Find(offer.InstanceSeed) is not null)
        {
            return PetAcquireOutcome.AlreadyOwned;
        }

        if (_pets.Count >= MaxRosterCount)
        {
            return PetAcquireOutcome.RosterFull;
        }

        var pet = new OwnedPet
        {
            InstanceSeed = offer.InstanceSeed,
            DefinitionKey = definition.Key,
            Name = NormalizeName(offer.PetName, definition),
            Experience = 0,
            Affection = PetRules.DefaultAffection,
            Hunger = PetRules.DefaultHunger,
            Mood = PetRules.DefaultMood,
        };
        _pets.Add(pet);
        if (ActiveInstanceSeed == 0)
        {
            ActiveInstanceSeed = pet.InstanceSeed;
        }

        return PetAcquireOutcome.Acquired;
    }

    /// <summary>Делает имеющегося питомца активным (активным может быть только один).</summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <returns><see langword="true"/>, если питомец найден и активный изменён.</returns>
    public bool TrySetActive(ulong instanceSeed)
    {
        if (Find(instanceSeed) is null)
        {
            return false;
        }

        if (ActiveInstanceSeed == instanceSeed)
        {
            return false;
        }

        ActiveInstanceSeed = instanceSeed;
        return true;
    }

    /// <summary>Снимает активного питомца (если он был).</summary>
    /// <returns><see langword="true"/>, если активный был снят.</returns>
    public bool ClearActive()
    {
        if (ActiveInstanceSeed == 0)
        {
            return false;
        }

        ActiveInstanceSeed = 0;
        IsSummoned = false;
        return true;
    }

    /// <summary>
    /// Призывает или убирает активного питомца. Без активного питомца призыв невозможен.
    /// </summary>
    /// <param name="summoned"><see langword="true"/> — призвать, <see langword="false"/> — убрать.</param>
    /// <returns><see langword="true"/>, если состояние призыва изменилось.</returns>
    public bool TrySetSummoned(bool summoned)
    {
        if (summoned && ActivePet is null)
        {
            IsSummoned = false;
            return false;
        }

        if (IsSummoned == summoned)
        {
            return false;
        }

        IsSummoned = summoned;
        return true;
    }

    /// <summary>Убирает питомца из коллекции; если он был активным, активный слот освобождается.</summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <returns><see langword="true"/>, если питомец был удалён.</returns>
    public bool TryRelease(ulong instanceSeed)
    {
        for (int i = 0; i < _pets.Count; i++)
        {
            if (_pets[i].InstanceSeed == instanceSeed)
            {
                _pets.RemoveAt(i);
                if (ActiveInstanceSeed == instanceSeed)
                {
                    ActiveInstanceSeed = 0;
                    IsSummoned = false;
                }

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Начисляет опыт питомцу и пересчитывает уровень (опыт клампится порогом максимального уровня).
    /// </summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <param name="amount">Сколько опыта добавить (≤ 0 игнорируется).</param>
    /// <returns>Итог начисления или <see langword="null"/>, если питомец не найден.</returns>
    public PetExperienceResult? AddExperience(ulong instanceSeed, int amount)
    {
        OwnedPet? pet = Find(instanceSeed);
        if (pet is null)
        {
            return null;
        }

        int oldLevel = pet.Level;
        if (amount > 0)
        {
            long next = (long)pet.Experience + amount;
            pet.Experience = (int)Math.Min(PetProgression.MaxExperience, next);
        }
        else if (pet.Experience < 0)
        {
            pet.Experience = 0;
        }

        int newLevel = pet.Level;
        bool canEvolve = pet.Definition is { } definition && PetProgression.CanEvolve(definition, newLevel);
        return new PetExperienceResult(instanceSeed, oldLevel, newLevel, newLevel - oldLevel, canEvolve);
    }

    /// <summary>Пытается эволюционировать питомца, если уровень достиг порога вида.</summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <returns>Итог эволюции.</returns>
    public PetEvolutionOutcome TryEvolve(ulong instanceSeed)
    {
        OwnedPet? pet = Find(instanceSeed);
        if (pet is null)
        {
            return PetEvolutionOutcome.Unknown;
        }

        PetDefinition? definition = PetCatalog.Find(pet.DefinitionKey);
        if (definition is null)
        {
            return PetEvolutionOutcome.Unknown;
        }

        if (definition.EvolutionKey is null)
        {
            return PetEvolutionOutcome.NoEvolution;
        }

        if (pet.Level < definition.EvolutionLevel)
        {
            return PetEvolutionOutcome.NotEligible;
        }

        PetDefinition? evolved = PetCatalog.Find(definition.EvolutionKey);
        if (evolved is null)
        {
            return PetEvolutionOutcome.NoEvolution;
        }

        pet.DefinitionKey = evolved.Key;
        return PetEvolutionOutcome.Evolved;
    }

    /// <summary>Создаёт runtime-состояние питомца коллекции (полное здоровье, потребности из записи).</summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <param name="position">Начальная позиция.</param>
    /// <returns>Состояние питомца или <see langword="null"/>, если питомец/вид не найден.</returns>
    public PetState? CreateStateFor(ulong instanceSeed, Vector3D position = default)
    {
        OwnedPet? pet = Find(instanceSeed);
        if (pet is null)
        {
            return null;
        }

        PetDefinition? definition = PetCatalog.Find(pet.DefinitionKey);
        if (definition is null)
        {
            return null;
        }

        PetState state = PetAiModel.CreateState(definition, pet.Level, pet.InstanceSeed, pet.Name, position);
        state.Affection = pet.Affection;
        state.Hunger = pet.Hunger;
        state.Mood = pet.Mood;
        state.Clamp(definition);
        return state;
    }

    /// <summary>Создаёт runtime-состояние активного питомца.</summary>
    /// <param name="position">Начальная позиция.</param>
    /// <returns>Состояние или <see langword="null"/>, если активный не выбран.</returns>
    public PetState? CreateActiveState(Vector3D position = default)
        => ActiveInstanceSeed == 0 ? null : CreateStateFor(ActiveInstanceSeed, position);

    /// <summary>Сохраняет потребности и привязанность из runtime-состояния в запись коллекции.</summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <param name="state">Состояние питомца.</param>
    /// <returns><see langword="true"/>, если запись найдена и обновлена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public bool SyncNeeds(ulong instanceSeed, PetState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        OwnedPet? pet = Find(instanceSeed);
        if (pet is null)
        {
            return false;
        }

        PetDefinition? definition = PetCatalog.Find(pet.DefinitionKey);
        if (definition is null)
        {
            return false;
        }

        state.Clamp(definition);
        pet.Affection = state.Affection;
        pet.Hunger = state.Hunger;
        pet.Mood = state.Mood;
        return true;
    }

    /// <summary>Возвращает глубокую копию коллекции.</summary>
    public PetCollectionState Clone()
    {
        var copy = new PetCollectionState
        {
            SchemaVersion = SchemaVersion,
            ActiveInstanceSeed = ActiveInstanceSeed,
            IsSummoned = IsSummoned,
        };
        foreach (OwnedPet pet in _pets)
        {
            copy._pets.Add(pet.Clone());
        }

        return copy;
    }

    /// <summary>
    /// Нормализует коллекцию: убирает неизвестные виды, дубликаты и записи с нулевым сидом,
    /// обрезает имена, клампит опыт и потребности, ограничивает размер питомника и очищает
    /// активного питомца, если его больше нет.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        var seen = new HashSet<ulong>();
        var normalized = new List<OwnedPet>(Math.Min(_pets.Count, MaxRosterCount));
        foreach (OwnedPet pet in _pets)
        {
            if (pet is null || pet.InstanceSeed == 0 || !seen.Add(pet.InstanceSeed))
            {
                continue;
            }

            PetDefinition? definition = PetCatalog.Find(pet.DefinitionKey);
            if (definition is null)
            {
                continue;
            }

            pet.DefinitionKey = definition.Key;
            pet.Name = NormalizeName(pet.Name, definition);
            pet.Experience = Math.Clamp(pet.Experience, 0, PetProgression.MaxExperience);
            pet.Affection = ClampNeed(pet.Affection, PetRules.DefaultAffection);
            pet.Hunger = ClampNeed(pet.Hunger, PetRules.DefaultHunger);
            pet.Mood = ClampNeed(pet.Mood, PetRules.DefaultMood);
            normalized.Add(pet);
            if (normalized.Count >= MaxRosterCount)
            {
                break;
            }
        }

        _pets.Clear();
        _pets.AddRange(normalized);
        if (ActiveInstanceSeed != 0 && Find(ActiveInstanceSeed) is null)
        {
            ActiveInstanceSeed = 0;
        }

        if (ActiveInstanceSeed == 0)
        {
            IsSummoned = false;
        }
    }

    /// <summary>Сериализует коллекцию в отформатированный camelCase JSON (инвариантная культура).</summary>
    public string ToJson()
    {
        Normalize();
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", CurrentSchemaVersion);
            writer.WriteNumber("catalogVersion", PetCatalog.CatalogVersion);
            writer.WriteNumber("activeInstanceSeed", ActiveInstanceSeed);
            writer.WriteBoolean("summoned", IsSummoned);
            writer.WriteStartArray("pets");
            foreach (OwnedPet pet in _pets)
            {
                writer.WriteStartObject();
                writer.WriteNumber("instanceSeed", pet.InstanceSeed);
                writer.WriteString("definitionKey", pet.DefinitionKey);
                writer.WriteString("name", pet.Name);
                writer.WriteNumber("level", pet.Level);
                writer.WriteNumber("experience", pet.Experience);
                writer.WriteNumber("affection", pet.Affection);
                writer.WriteNumber("hunger", pet.Hunger);
                writer.WriteNumber("mood", pet.Mood);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Разбирает JSON коллекции. Битый JSON или несовместимая версия схемы возвращают
    /// <see langword="false"/> и пустую коллекцию; мусорные записи отбрасываются, значения клампятся.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="state">Разобранная нормализованная коллекция (при ошибке — пустая).</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out PetCollectionState state)
    {
        state = new PetCollectionState();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json, ReadOptions);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (!TryReadSchemaVersion(root, out int schemaVersion)
                || schemaVersion < 1
                || schemaVersion > CurrentSchemaVersion)
            {
                return false;
            }

            var parsed = new PetCollectionState
            {
                SchemaVersion = CurrentSchemaVersion,
            };
            ulong activeSeed = ReadUInt64(root, "activeInstanceSeed", 0);
            if (root.TryGetProperty("pets", out JsonElement pets) && pets.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement entry in pets.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    ulong instanceSeed = ReadUInt64(entry, "instanceSeed", 0);
                    string definitionKey = ReadString(entry, "definitionKey");
                    if (instanceSeed == 0 || PetCatalog.Find(definitionKey) is null)
                    {
                        continue;
                    }

                    var pet = new OwnedPet
                    {
                        InstanceSeed = instanceSeed,
                        DefinitionKey = definitionKey,
                        Name = ReadString(entry, "name"),
                        Experience = ReadInt(entry, "experience", 0),
                        Affection = ReadDouble(entry, "affection", PetRules.DefaultAffection),
                        Hunger = ReadDouble(entry, "hunger", PetRules.DefaultHunger),
                        Mood = ReadDouble(entry, "mood", PetRules.DefaultMood),
                    };
                    parsed._pets.Add(pet);
                }
            }

            parsed.ActiveInstanceSeed = activeSeed;
            parsed.IsSummoned = ReadBool(root, "summoned", false);
            parsed.Normalize();
            state = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException
            or NotSupportedException
            or InvalidOperationException
            or ArgumentException)
        {
            LogBroken();
            return false;
        }
    }

    /// <summary>Разбирает JSON коллекции или бросает исключение при повреждённых данных.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static PetCollectionState FromJson(string? json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (!TryFromJson(json, out PetCollectionState state))
        {
            throw new InvalidDataException("Повреждённые или несовместимые данные коллекции питомцев.");
        }

        return state;
    }

    private static string NormalizeName(string? name, PetDefinition definition)
    {
        string trimmed = string.IsNullOrWhiteSpace(name) ? definition.Title : name.Trim();
        return trimmed.Length > MaxNameLength ? trimmed[..MaxNameLength] : trimmed;
    }

    private static double ClampNeed(double value, double fallback)
    {
        if (!double.IsFinite(value))
        {
            return fallback;
        }

        return Math.Clamp(value, 0.0, PetRules.MaxNeed);
    }

    private static void LogBroken()
        => DarkSpace.Core.Utils.Logging.Log.Warning("CombatPets", "Коллекция питомцев повреждена, данные проигнорированы.");

    private static bool TryReadSchemaVersion(JsonElement root, out int version)
    {
        version = CurrentSchemaVersion;
        if (!root.TryGetProperty("schemaVersion", out JsonElement element))
        {
            return true;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number when element.TryGetInt32(out int number):
                version = number;
                return true;
            case JsonValueKind.String when int.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int parsed):
                version = parsed;
                return true;
            default:
                return false;
        }
    }

    private static string ReadString(JsonElement root, string propertyName)
        => root.TryGetProperty(propertyName, out JsonElement element) && element.ValueKind == JsonValueKind.String
            ? element.GetString() ?? string.Empty
            : string.Empty;

    private static ulong ReadUInt64(JsonElement root, string propertyName, ulong fallback)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element))
        {
            return fallback;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number when element.TryGetUInt64(out ulong number):
                return number;
            case JsonValueKind.String when ulong.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out ulong parsed):
                return parsed;
            default:
                return fallback;
        }
    }

    private static int ReadInt(JsonElement root, string propertyName, int fallback)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element))
        {
            return fallback;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number when element.TryGetInt32(out int number):
                return number;
            case JsonValueKind.String when int.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int parsed):
                return parsed;
            default:
                return fallback;
        }
    }

    private static bool ReadBool(JsonElement root, string propertyName, bool fallback)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element))
        {
            return fallback;
        }

        return element.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when element.TryGetInt32(out int number) => number != 0,
            JsonValueKind.String when bool.TryParse(element.GetString(), out bool parsed) => parsed,
            _ => fallback,
        };
    }

    private static double ReadDouble(JsonElement root, string propertyName, double fallback)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement element))
        {
            return fallback;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number when element.TryGetDouble(out double number):
                return number;
            case JsonValueKind.String when double.TryParse(
                element.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed):
                return parsed;
            default:
                return fallback;
        }
    }
}
