using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Pets;

/// <summary>
/// Детерминированный runtime активного питомца: мост между сохранённой коллекцией и
/// <see cref="PetAiModel"/>. Хранит позицию/режим/кулдауны/потребности, принимает команды
/// игрока и умеет сериализоваться для сохранения/восстановления.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от движка и не содержит скрытой случайности: одинаковые состояние,
/// контекст и команда всегда дают одинаковый результат. Шаг выполняется через
/// <see cref="PetAiModel.Step"/>; команда применяется отдельным шагом с нулевым <c>dt</c>,
/// чтобы HUD получил мгновенный ответ, не двигая питомца и не «съедая» кадр симуляции.
/// </para>
/// <para>
/// Питомец — часть бесшовного мира: позиция хранится в локальных координатах якоря сцены
/// (станция/поверхность/док), а не в отдельной сцене; LOD/стриминг остаются за представлением.
/// </para>
/// </remarks>
public sealed class PetRuntime
{
    /// <summary>Текущая версия схемы JSON-снимка runtime.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Рекомендуемый фиксированный шаг симуляции питомца, секунды (30 Гц).</summary>
    public const double FixedStepSeconds = 1.0 / 30.0;

    /// <summary>Максимальное количество шагов, которое имеет смысл догонять за кадр.</summary>
    public const int MaxCatchUpSteps = 8;

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private readonly PetDefinition _definition;
    private readonly PetState _state;
    private PetCommandResult? _lastCommandResult;

    private PetRuntime(PetDefinition definition, PetState state)
    {
        _definition = definition;
        _state = state;
    }

    /// <summary>Описание вида активного питомца.</summary>
    public PetDefinition Definition => _definition;

    /// <summary>Изменяемое состояние питомца (позиция, режим, кулдауны, потребности).</summary>
    public PetState State => _state;

    /// <summary>Имя питомца для HUD.</summary>
    public string Name => _state.Name;

    /// <summary>Идентификатор экземпляра питомца.</summary>
    public string PetId => _state.PetId;

    /// <summary>Сид экземпляра (0 — служебный питомец).</summary>
    public ulong InstanceSeed => _state.InstanceSeed;

    /// <summary>Ключ вида в <see cref="PetCatalog"/>.</summary>
    public string DefinitionKey => _definition.Key;

    /// <summary>Текущий уровень питомца.</summary>
    public int Level => _state.Level;

    /// <summary>Текущий режим поведения.</summary>
    public PetAiMode Mode => _state.Mode;

    /// <summary>Позиция в локальных координатах якоря сцены, метры.</summary>
    public Vector3D Position => _state.Position;

    /// <summary>Последний результат команды (<see langword="null"/> до первой команды).</summary>
    public PetCommandResult? LastCommandResult => _lastCommandResult;

    /// <summary>Последнее сообщение команды/события для HUD (пустая строка, если ещё не было).</summary>
    public string LastMessage { get; private set; } = string.Empty;

    /// <summary>Доля здоровья 0…1.</summary>
    public double HealthFraction => _state.HealthFraction(_definition);

    /// <summary>Доля настроения 0…1.</summary>
    public double MoodFraction => Math.Clamp(_state.Mood / PetRules.MaxNeed, 0.0, 1.0);

    /// <summary>Подпись настроения («счастлив», «доволен», …).</summary>
    public string MoodLabel => PetNaming.MoodLabel(_state.Mood);

    /// <summary>Подпись режима поведения.</summary>
    public string ModeLabel => PetNaming.ModeLabel(_state.Mode);

    /// <summary>Питомец без сознания (здоровье 0).</summary>
    public bool IsDowned => _state.Mode == PetAiMode.Downed;

    /// <summary>Остаток кулдауна особой способности, секунды.</summary>
    public double SpecialCooldownRemaining => _state.SpecialCooldownRemaining;

    /// <summary>Есть ли у вида особая способность.</summary>
    public bool HasSpecial => _definition.SpecialAbility is not null;

    /// <summary>Готова ли особая способность к применению (есть, не на кулдауне, питомец в сознании).</summary>
    public bool SpecialReady
        => HasSpecial && !IsDowned && _state.SpecialCooldownRemaining <= 0.0;

    /// <summary>Доля оставшегося кулдауна особой способности 0…1 (0 — готово).</summary>
    public double SpecialCooldownFraction
    {
        get
        {
            double total = _definition.Stats.SpecialCooldownSeconds;
            if (!HasSpecial || total <= 0.0)
            {
                return 0.0;
            }

            return Math.Clamp(_state.SpecialCooldownRemaining / total, 0.0, 1.0);
        }
    }

    /// <summary>Создаёт runtime для вида с чистым состоянием (полное здоровье, стартовые потребности).</summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="level">Уровень (клампится 1…<see cref="PetProgression.MaxLevel"/>).</param>
    /// <param name="instanceSeed">Сид экземпляра (0 — служебный питомец).</param>
    /// <param name="name">Имя; пусто — детерминированное имя по сиду/виду.</param>
    /// <param name="position">Начальная позиция в локальных координатах якоря.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static PetRuntime Create(
        PetDefinition definition,
        int level = 1,
        ulong instanceSeed = 0,
        string? name = null,
        Vector3D position = default)
    {
        ArgumentNullException.ThrowIfNull(definition);
        string resolved = PetNaming.ResolveName(definition, instanceSeed, name);
        PetState state = PetAiModel.CreateState(definition, level, instanceSeed, resolved, position);
        return new PetRuntime(definition, state);
    }

    /// <summary>Создаёт runtime из записи коллекции (потребности и привязанность берутся из записи).</summary>
    /// <param name="pet">Запись питомца.</param>
    /// <param name="position">Начальная позиция в локальных координатах якоря.</param>
    /// <returns>Runtime или <see langword="null"/>, если вид записи неизвестен каталогу.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="pet"/> равен <see langword="null"/>.</exception>
    public static PetRuntime? CreateFor(OwnedPet pet, Vector3D position = default)
    {
        ArgumentNullException.ThrowIfNull(pet);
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
        return new PetRuntime(definition, state);
    }

    /// <summary>Создаёт runtime активного питомца коллекции.</summary>
    /// <param name="collection">Коллекция питомцев.</param>
    /// <param name="position">Начальная позиция в локальных координатах якоря.</param>
    /// <returns>Runtime или <see langword="null"/>, если активный питомец не выбран/не найден.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="collection"/> равен <see langword="null"/>.</exception>
    public static PetRuntime? ForActive(PetCollectionState collection, Vector3D position = default)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.ActivePet is { } active ? CreateFor(active, position) : null;
    }

    /// <summary>
    /// Применяет команду игрока отдельным шагом с нулевым <c>dt</c> (мгновенный ответ без движения).
    /// Неизвестное значение перечисления отклоняется как <see cref="PetRejectReason.InvalidCommand"/>.
    /// </summary>
    /// <param name="command">Команда питомцу.</param>
    /// <param name="context">Окружение: хозяин, угрозы, препятствия, наличие еды.</param>
    /// <param name="targetId">Явная цель для <see cref="PetCommand.Attack"/> (0 — выбрать ближайшую).</param>
    /// <returns>Результат команды с русским сообщением.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public PetCommandResult Command(PetCommand command, PetContext context, int targetId = 0)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!Enum.IsDefined(command))
        {
            PetCommandResult invalid = PetCommandResult.Rejected(
                PetRejectReason.InvalidCommand,
                $"{_state.Name}: неизвестная команда.");
            _lastCommandResult = invalid;
            LastMessage = invalid.Message;
            return invalid;
        }

        PetContext commandContext = CloneContext(context, command, targetId);
        PetStepResult step = PetAiModel.Step(_state, commandContext, 0.0);
        PetCommandResult result = step.CommandResult
            ?? PetCommandResult.Rejected(PetRejectReason.InvalidCommand, $"{_state.Name}: команда не принята.");
        _lastCommandResult = result;
        LastMessage = result.Message;
        return result;
    }

    /// <summary>
    /// Выполняет один детерминированный шаг поведения. Команды сюда не передаются: они
    /// применяются через <see cref="Command"/>, а шаг только продолжает текущий режим.
    /// </summary>
    /// <param name="context">Окружение: хозяин, угрозы, препятствия, наличие еды.</param>
    /// <param name="dt">Шаг времени, секунды (клампится 0…<see cref="PetRules.MaxStepDt"/>).</param>
    /// <returns>Результат шага с событиями/эффектами для HUD и боевой интеграции.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public PetStepResult Step(PetContext context, double dt)
    {
        ArgumentNullException.ThrowIfNull(context);
        PetContext stepContext = CloneContext(context, command: null, targetId: 0);
        PetStepResult step = PetAiModel.Step(_state, stepContext, dt);
        if (step.Events.Count > 0)
        {
            LastMessage = step.Events[step.Events.Count - 1].Message;
        }

        return step;
    }

    /// <summary>Возвращает копию runtime (для тестов и сохранения без гонок с симуляцией).</summary>
    public PetRuntime Clone()
        => new(_definition, _state.Clone());

    /// <summary>Синхронизирует потребности/привязанность runtime в запись коллекции.</summary>
    /// <param name="collection">Коллекция питомцев.</param>
    /// <returns><see langword="true"/>, если запись найдена и обновлена.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="collection"/> равен <see langword="null"/>.</exception>
    public bool SyncTo(PetCollectionState collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.SyncNeeds(_state.InstanceSeed, _state);
    }

    /// <summary>Сериализует runtime в отформатированный camelCase JSON (инвариантная культура).</summary>
    public string ToJson()
    {
        _state.Clamp(_definition);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", CurrentSchemaVersion);
            writer.WriteString("definitionKey", _definition.Key);
            writer.WriteNumber("instanceSeed", _state.InstanceSeed);
            writer.WriteString("name", _state.Name);
            writer.WriteNumber("tick", _state.Tick);
            writer.WriteNumber("level", _state.Level);
            writer.WriteNumber("health", _state.Health);
            writer.WriteString("mode", _state.Mode.ToString());
            writer.WriteNumber("targetId", _state.TargetId);
            WriteVector(writer, "position", _state.Position);
            WriteVector(writer, "velocity", _state.Velocity);
            writer.WriteNumber("basicCooldown", _state.BasicCooldownRemaining);
            writer.WriteNumber("specialCooldown", _state.SpecialCooldownRemaining);
            writer.WriteNumber("decoySeconds", _state.DecoySecondsRemaining);
            writer.WriteNumber("fleeCooldown", _state.FleeCooldownRemaining);
            writer.WriteNumber("hunger", _state.Hunger);
            writer.WriteNumber("fatigue", _state.Fatigue);
            writer.WriteNumber("mood", _state.Mood);
            writer.WriteNumber("affection", _state.Affection);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Разбирает JSON-снимок runtime. Битый JSON, неизвестная версия схемы или неизвестный вид
    /// возвращают <see langword="false"/> и <see langword="null"/>; значения клампятся.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="runtime">Восстановленный runtime (при ошибке — <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если снимок успешно разобран.</returns>
    public static bool TryFromJson(string? json, out PetRuntime? runtime)
    {
        runtime = null;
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

            string definitionKey = ReadString(root, "definitionKey");
            PetDefinition? definition = PetCatalog.Find(definitionKey);
            if (definition is null)
            {
                return false;
            }

            ulong instanceSeed = ReadUInt64(root, "instanceSeed", 0UL);
            int level = Math.Clamp(ReadInt(root, "level", 1), 1, PetProgression.MaxLevel);
            string name = PetNaming.ResolveName(definition, instanceSeed, ReadString(root, "name"));
            PetState state = PetAiModel.CreateState(definition, level, instanceSeed, name);
            state.Tick = Math.Max(0L, ReadLong(root, "tick", 0L));
            state.Health = ReadDouble(root, "health", state.Health);
            state.Mode = ReadMode(root);
            state.TargetId = Math.Max(0, ReadInt(root, "targetId", 0));
            state.Position = ReadVector(root, "position", Vector3D.Zero);
            state.Velocity = ReadVector(root, "velocity", Vector3D.Zero);
            state.BasicCooldownRemaining = ReadDouble(root, "basicCooldown", 0.0);
            state.SpecialCooldownRemaining = ReadDouble(root, "specialCooldown", 0.0);
            state.DecoySecondsRemaining = ReadDouble(root, "decoySeconds", 0.0);
            state.FleeCooldownRemaining = ReadDouble(root, "fleeCooldown", 0.0);
            state.Hunger = ReadDouble(root, "hunger", PetRules.DefaultHunger);
            state.Fatigue = ReadDouble(root, "fatigue", PetRules.DefaultFatigue);
            state.Mood = ReadDouble(root, "mood", PetRules.DefaultMood);
            state.Affection = ReadDouble(root, "affection", PetRules.DefaultAffection);
            state.Clamp(definition);
            runtime = new PetRuntime(definition, state);
            return true;
        }
        catch (Exception ex) when (ex is JsonException
            or NotSupportedException
            or InvalidOperationException
            or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Разбирает JSON-снимок runtime или бросает исключение при повреждённых данных.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <returns>Восстановленный runtime.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static PetRuntime FromJson(string? json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (!TryFromJson(json, out PetRuntime? runtime) || runtime is null)
        {
            throw new InvalidDataException("Повреждённые или несовместимые данные runtime питомца.");
        }

        return runtime;
    }

    private PetContext CloneContext(PetContext source, PetCommand? command, int targetId) => new()
    {
        OwnerId = source.OwnerId,
        OwnerPosition = source.OwnerPosition,
        OwnerHealthFraction = source.OwnerHealthFraction,
        Command = command,
        CommandTargetId = targetId,
        FoodAvailable = source.FoodAvailable,
        OtherPetsNearOwner = source.OtherPetsNearOwner,
        Hostiles = source.Hostiles,
        Obstacles = source.Obstacles,
    };

    private static void WriteVector(Utf8JsonWriter writer, string name, Vector3D value)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("x", double.IsFinite(value.X) ? value.X : 0.0);
        writer.WriteNumber("y", double.IsFinite(value.Y) ? value.Y : 0.0);
        writer.WriteNumber("z", double.IsFinite(value.Z) ? value.Z : 0.0);
        writer.WriteEndObject();
    }

    private static Vector3D ReadVector(JsonElement root, string name, Vector3D fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement element) || element.ValueKind != JsonValueKind.Object)
        {
            return fallback;
        }

        return new Vector3D(
            ReadDouble(element, "x", fallback.X),
            ReadDouble(element, "y", fallback.Y),
            ReadDouble(element, "z", fallback.Z));
    }

    private static bool TryReadSchemaVersion(JsonElement root, out int version)
    {
        version = 0;
        if (!root.TryGetProperty("schemaVersion", out JsonElement element))
        {
            return false;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                return element.TryGetInt32(out version);
            case JsonValueKind.String:
                return int.TryParse(
                    element.GetString(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out version);
            default:
                return false;
        }
    }

    private static PetAiMode ReadMode(JsonElement root)
    {
        string text = ReadString(root, "mode");
        return Enum.TryParse(text, ignoreCase: true, out PetAiMode mode) && Enum.IsDefined(mode)
            ? mode
            : PetAiMode.Follow;
    }

    private static string ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement element) || element.ValueKind != JsonValueKind.String)
        {
            return string.Empty;
        }

        return element.GetString() ?? string.Empty;
    }

    private static int ReadInt(JsonElement root, string name, int fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement element))
        {
            return fallback;
        }

        return element.ValueKind switch
        {
            JsonValueKind.Number when element.TryGetInt32(out int number) => number,
            JsonValueKind.String when int.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out int parsed) => parsed,
            _ => fallback,
        };
    }

    private static long ReadLong(JsonElement root, string name, long fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement element))
        {
            return fallback;
        }

        return element.ValueKind switch
        {
            JsonValueKind.Number when element.TryGetInt64(out long number) => number,
            JsonValueKind.String when long.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out long parsed) => parsed,
            _ => fallback,
        };
    }

    private static ulong ReadUInt64(JsonElement root, string name, ulong fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement element))
        {
            return fallback;
        }

        return element.ValueKind switch
        {
            JsonValueKind.Number when element.TryGetUInt64(out ulong number) => number,
            JsonValueKind.String when ulong.TryParse(
                element.GetString(),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out ulong parsed) => parsed,
            _ => fallback,
        };
    }

    private static double ReadDouble(JsonElement root, string name, double fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement element))
        {
            return fallback;
        }

        return element.ValueKind switch
        {
            JsonValueKind.Number when element.TryGetDouble(out double number) && double.IsFinite(number) => number,
            JsonValueKind.String when double.TryParse(
                element.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed) && double.IsFinite(parsed) => parsed,
            _ => fallback,
        };
    }
}