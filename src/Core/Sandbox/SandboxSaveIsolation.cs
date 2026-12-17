using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Sandbox;

/// <summary>Отдельное пространство имён и файлы слотов для песочных сохранений.</summary>
public static class SandboxSaveSpace
{
    /// <summary>Префикс пространства имён песочных сейвов.</summary>
    public const string Namespace = "sandbox";

    /// <summary>Префикс имени файла песочного слота.</summary>
    public const string SlotPrefix = "savegame-sandbox-";

    /// <summary>Расширение файлов слотов.</summary>
    public const string SlotExtension = ".json";

    /// <summary>Сколько песочных слотов доступно.</summary>
    public const int MaxSlots = 3;

    /// <summary>Имя файла песочного слота по номеру.</summary>
    /// <param name="index">Номер слота 1..<see cref="MaxSlots"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне диапазона.</exception>
    public static string FileNameFor(int index)
    {
        if (index < 1 || index > MaxSlots)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Номер песочного слота вне диапазона.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{SlotPrefix}{index}{SlotExtension}");
    }

    /// <summary>Короткое имя песочного слота для меню.</summary>
    /// <param name="index">Номер слота 1..<see cref="MaxSlots"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Номер вне диапазона.</exception>
    public static string DisplayNameFor(int index)
    {
        if (index < 1 || index > MaxSlots)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Номер песочного слота вне диапазона.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"ПЕСОЧНИЦА {index}");
    }

    /// <summary>Проверяет, относится ли имя файла к песочному пространству.</summary>
    /// <param name="fileName">Имя файла или путь.</param>
    public static bool IsSandboxSlot(string? fileName) => TryParseSlot(fileName, out _);

    /// <summary>Пытается разобрать имя файла песочного слота.</summary>
    /// <param name="fileName">Имя файла или путь.</param>
    /// <param name="index">Номер слота при успехе, иначе 0.</param>
    public static bool TryParseSlot(string? fileName, out int index)
    {
        index = 0;
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        string name = Path.GetFileName(fileName.Trim());
        if (!name.StartsWith(SlotPrefix, StringComparison.OrdinalIgnoreCase)
            || !name.EndsWith(SlotExtension, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string digits = name[SlotPrefix.Length..^SlotExtension.Length];
        if (!int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed)
            || parsed < 1
            || parsed > MaxSlots)
        {
            return false;
        }

        index = parsed;
        return true;
    }

    /// <summary>Возвращает нормализованное имя песочного слота или пустую строку.</summary>
    /// <param name="fileName">Имя файла или путь.</param>
    public static string NormalizeSlot(string? fileName)
        => TryParseSlot(fileName, out int index) ? FileNameFor(index) : string.Empty;
}

/// <summary>
/// Метка песочного сейва: отдельное пространство имён, сессия, мировой сид и время включения.
/// </summary>
/// <remarks>
/// Метка пишется рядом с песочным сейвом и не даёт смешать его с обычным прогрессом.
/// Обычный сейв имеет <see cref="IsSandbox"/> = <see langword="false"/> и пустые
/// <see cref="SessionId"/>/<see cref="Space"/>.
/// </remarks>
public sealed class SandboxSaveFlag
{
    /// <summary>Текущая версия схемы метки.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы метки.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Признак песочного сейва.</summary>
    public bool IsSandbox { get; set; }

    /// <summary>Идентификатор песочной сессии.</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Мировой сид, к которому относится сейв.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Игровое время включения песочницы, с.</summary>
    public long ActivatedAtSecond { get; set; }

    /// <summary>Пространство имён сейва (для песочницы — <see cref="SandboxSaveSpace.Namespace"/>).</summary>
    public string Space { get; set; } = string.Empty;

    /// <summary>Создаёт метку обычного сейва.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public static SandboxSaveFlag Normal(ulong worldSeed) => new()
    {
        IsSandbox = false,
        SessionId = string.Empty,
        WorldSeed = worldSeed,
        ActivatedAtSecond = 0L,
        Space = string.Empty,
    };

    /// <summary>Создаёт метку песочного сейва.</summary>
    /// <param name="sessionId">Идентификатор песочной сессии.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="activatedAtSecond">Игровое время включения, с.</param>
    public static SandboxSaveFlag Sandbox(
        string sessionId,
        ulong worldSeed,
        long activatedAtSecond) => new()
    {
        IsSandbox = true,
        SessionId = SandboxJson.NormalizeText(sessionId, SandboxJson.MaxSessionLength),
        WorldSeed = worldSeed,
        ActivatedAtSecond = Math.Max(0L, activatedAtSecond),
        Space = SandboxSaveSpace.Namespace,
    };

    /// <summary>Нормализует метку: чинит пространство имён, сессию и время.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        ActivatedAtSecond = Math.Max(0L, ActivatedAtSecond);
        SessionId = SandboxJson.NormalizeText(SessionId, SandboxJson.MaxSessionLength);
        Space = SandboxJson.NormalizeText(Space, 32);

        if (!IsSandbox)
        {
            SessionId = string.Empty;
            Space = string.Empty;
            ActivatedAtSecond = 0L;
            return;
        }

        Space = SandboxSaveSpace.Namespace;
    }

    /// <summary>Возвращает список проблем метки; пустой список означает корректность.</summary>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (IsSandbox)
        {
            if (!SandboxJson.IsHex32(SessionId))
            {
                issues.Add("У песочного сейва нет корректного идентификатора сессии.");
            }

            if (!string.Equals(Space, SandboxSaveSpace.Namespace, StringComparison.Ordinal))
            {
                issues.Add("Песочный сейв находится в чужом пространстве имён.");
            }
        }
        else
        {
            if (SessionId.Length > 0)
            {
                issues.Add("У обычного сейва не должно быть песочной сессии.");
            }

            if (Space.Length > 0)
            {
                issues.Add("У обычного сейва не должно быть песочного пространства имён.");
            }
        }

        return issues;
    }

    /// <summary>Создаёт глубокую копию метки.</summary>
    public SandboxSaveFlag Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        IsSandbox = IsSandbox,
        SessionId = SessionId,
        WorldSeed = WorldSeed,
        ActivatedAtSecond = ActivatedAtSecond,
        Space = Space,
    };

    /// <summary>Сериализует метку в JSON camelCase.</summary>
    /// <param name="flag">Метка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="flag"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SandboxSaveFlag flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return JsonSerializer.Serialize(flag.Clone(), SandboxJson.Options);
    }

    /// <summary>Разбирает и нормализует JSON метки песочного сейва.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static SandboxSaveFlag FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустая метка песочного сейва.");
        }

        try
        {
            SandboxSaveFlag? flag = JsonSerializer.Deserialize<SandboxSaveFlag>(json, SandboxJson.Options);
            if (flag is null)
            {
                throw new InvalidDataException("Метка песочного сейва не содержит состояния.");
            }

            if (flag.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы метки песочного сейва: {flag.SchemaVersion}."));
            }

            flag.Normalize();
            return flag;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Метка песочного сейва повреждена.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Метка песочного сейва имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON метки без исключения.</summary>
    /// <param name="json">JSON метки (может быть <see langword="null"/>).</param>
    /// <param name="flag">Нормализованная метка или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out SandboxSaveFlag? flag)
    {
        flag = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            flag = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }
}

/// <summary>
/// Правила изоляции прогресса: что из песочной сессии не попадает в обычный прогресс.
/// </summary>
/// <remarks>
/// Для песочницы все счётчики выключены (достижения, рейтинги, события, награды, сходки,
/// таблицы лидеров, сюжетные вехи). Для обычной игры включены все.
/// </remarks>
public sealed class SandboxProgressIsolation
{
    /// <summary>Учитывать ли достижения.</summary>
    public bool CountsAchievements { get; set; }

    /// <summary>Учитывать ли рейтинги и рекорды.</summary>
    public bool CountsRatings { get; set; }

    /// <summary>Учитывать ли события мира и A-Life.</summary>
    public bool CountsEvents { get; set; }

    /// <summary>Учитывать ли награды и печати.</summary>
    public bool CountsRewards { get; set; }

    /// <summary>Учитывать ли недельные сходки.</summary>
    public bool CountsWeeklyGatherings { get; set; }

    /// <summary>Учитывать ли доски почёта и таблицы лидеров.</summary>
    public bool CountsLeaderboards { get; set; }

    /// <summary>Учитывать ли сюжетные вехи.</summary>
    public bool CountsStoryMilestones { get; set; }

    /// <summary>Полностью изолированный прогресс песочницы: ничего не учитывается.</summary>
    public static SandboxProgressIsolation Sandbox => new();

    /// <summary>Обычный прогресс: учитывается всё.</summary>
    public static SandboxProgressIsolation Normal => new()
    {
        CountsAchievements = true,
        CountsRatings = true,
        CountsEvents = true,
        CountsRewards = true,
        CountsWeeklyGatherings = true,
        CountsLeaderboards = true,
        CountsStoryMilestones = true,
    };

    /// <summary>Учитывается ли указанная прогресс-система.</summary>
    /// <param name="kind">Прогресс-система.</param>
    public bool Counts(SandboxProgressKind kind) => kind switch
    {
        SandboxProgressKind.Achievements => CountsAchievements,
        SandboxProgressKind.Ratings => CountsRatings,
        SandboxProgressKind.Events => CountsEvents,
        SandboxProgressKind.Rewards => CountsRewards,
        SandboxProgressKind.WeeklyGatherings => CountsWeeklyGatherings,
        SandboxProgressKind.Leaderboards => CountsLeaderboards,
        SandboxProgressKind.StoryMilestones => CountsStoryMilestones,
        _ => false,
    };

    /// <summary>Пояснение для UI: учитывается ли прогресс-система.</summary>
    /// <param name="kind">Прогресс-система.</param>
    public string Describe(SandboxProgressKind kind) => Counts(kind)
        ? "учитывается"
        : "не учитывается в песочнице";

    /// <summary>Истина, если ни одна прогресс-система не учитывается.</summary>
    [JsonIgnore]
    public bool IsFullyIsolated => !CountsAchievements
        && !CountsRatings
        && !CountsEvents
        && !CountsRewards
        && !CountsWeeklyGatherings
        && !CountsLeaderboards
        && !CountsStoryMilestones;

    /// <summary>Создаёт глубокую копию правил изоляции.</summary>
    public SandboxProgressIsolation Clone() => new()
    {
        CountsAchievements = CountsAchievements,
        CountsRatings = CountsRatings,
        CountsEvents = CountsEvents,
        CountsRewards = CountsRewards,
        CountsWeeklyGatherings = CountsWeeklyGatherings,
        CountsLeaderboards = CountsLeaderboards,
        CountsStoryMilestones = CountsStoryMilestones,
    };
}

/// <summary>Статус совместимости обычного и песочного сейвов.</summary>
public enum SandboxSaveCompatibilityStatus
{
    /// <summary>Оба сейва обычные.</summary>
    BothNormal = 0,

    /// <summary>Оба сейва песочные.</summary>
    BothSandbox = 1,

    /// <summary>Обычный сейв нельзя открыть в песочнице.</summary>
    NormalToSandboxForbidden = 2,

    /// <summary>Песочный сейв нельзя открыть в обычной игре.</summary>
    SandboxToNormalForbidden = 3,

    /// <summary>Песочная сессия другая, но продолжение допустимо.</summary>
    SandboxSessionChanged = 4,

    /// <summary>Мировой сид не совпадает.</summary>
    WorldSeedMismatch = 5,

    /// <summary>Запрос/метка некорректны.</summary>
    Unknown = 6,
}

/// <summary>Решение о совместимости сейва с песочницей.</summary>
/// <param name="CanLoad">Можно ли загрузить сейв.</param>
/// <param name="RequiresSeparateSlot">Нужен ли отдельный песочный слот.</param>
/// <param name="Status">Статус совместимости.</param>
/// <param name="Message">Фраза для игрока.</param>
public readonly record struct SandboxSaveCompatibilityDecision(
    bool CanLoad,
    bool RequiresSeparateSlot,
    SandboxSaveCompatibilityStatus Status,
    string Message);

/// <summary>Чистые правила смешивания обычных и песочных сейвов.</summary>
public static class SandboxSaveRules
{
    /// <summary>Проверяет, можно ли загрузить сейв с данной меткой в выбранном режиме.</summary>
    /// <param name="stored">Метка сохранённого сейва; <see langword="null"/> трактуется как обычный сейв.</param>
    /// <param name="requestedMode">Запрошенный режим песочницы.</param>
    /// <param name="requestedWorldSeed">Мировой сид текущей сессии.</param>
    /// <param name="requestedSessionId">Идентификатор текущей песочной сессии (необязательно).</param>
    public static SandboxSaveCompatibilityDecision Evaluate(
        SandboxSaveFlag? stored,
        SandboxMode requestedMode,
        ulong requestedWorldSeed,
        string? requestedSessionId = null)
    {
        if (!SandboxJson.IsValidMode(requestedMode))
        {
            return new SandboxSaveCompatibilityDecision(
                false,
                false,
                SandboxSaveCompatibilityStatus.Unknown,
                "Неизвестный режим загрузки: выберите обычную игру или песочницу.");
        }

        bool storedSandbox = stored is { IsSandbox: true };
        if (requestedMode == SandboxMode.On && !storedSandbox)
        {
            return new SandboxSaveCompatibilityDecision(
                false,
                true,
                SandboxSaveCompatibilityStatus.NormalToSandboxForbidden,
                "Обычный сейв нельзя открыть в песочнице: начните отдельный песочный слот.");
        }

        if (requestedMode == SandboxMode.Off && storedSandbox)
        {
            return new SandboxSaveCompatibilityDecision(
                false,
                true,
                SandboxSaveCompatibilityStatus.SandboxToNormalForbidden,
                "Песочный сейв нельзя открыть в обычной игре: прогресс изолирован.");
        }

        if (requestedMode == SandboxMode.Off)
        {
            return new SandboxSaveCompatibilityDecision(
                true,
                false,
                SandboxSaveCompatibilityStatus.BothNormal,
                string.Empty);
        }

        // Дальше оба сейва песочные: проверяем мир и сессию.
        if (stored is null)
        {
            return new SandboxSaveCompatibilityDecision(
                false,
                true,
                SandboxSaveCompatibilityStatus.Unknown,
                "У сейва нет метки песочницы: продолжение невозможно.");
        }

        if (stored.WorldSeed != requestedWorldSeed)
        {
            return new SandboxSaveCompatibilityDecision(
                false,
                true,
                SandboxSaveCompatibilityStatus.WorldSeedMismatch,
                "Мировой сид песочного сейва не совпадает с текущим миром.");
        }

        string requested = SandboxJson.NormalizeText(requestedSessionId, SandboxJson.MaxSessionLength);
        if (requested.Length > 0 && !string.Equals(stored.SessionId, requested, StringComparison.Ordinal))
        {
            return new SandboxSaveCompatibilityDecision(
                true,
                false,
                SandboxSaveCompatibilityStatus.SandboxSessionChanged,
                "Продолжение другой песочной сессии: прогресс остаётся изолированным.");
        }

        return new SandboxSaveCompatibilityDecision(
            true,
            false,
            SandboxSaveCompatibilityStatus.BothSandbox,
            string.Empty);
    }
}