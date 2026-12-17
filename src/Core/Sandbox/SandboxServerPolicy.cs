using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace DarkSpace.Core.Sandbox;

/// <summary>Решение по комнате: можно ли открыть обычную или песочную комнату и сколько игроков.</summary>
/// <param name="Allowed">Комнату можно открыть.</param>
/// <param name="Reason">Причина отказа (<see cref="SandboxDenialReason.None"/> при разрешении).</param>
/// <param name="Kind">Вид комнаты.</param>
/// <param name="MaxPlayers">Лимит игроков в комнате.</param>
/// <param name="Message">Фраза для лобби/лога.</param>
public readonly record struct SandboxRoomDecision(
    bool Allowed,
    SandboxDenialReason Reason,
    SandboxRoomKind Kind,
    int MaxPlayers,
    string Message)
{
    /// <summary>Разрешение на комнату.</summary>
    /// <param name="kind">Вид комнаты.</param>
    /// <param name="maxPlayers">Лимит игроков.</param>
    public static SandboxRoomDecision Allow(SandboxRoomKind kind, int maxPlayers)
        => new(true, SandboxDenialReason.None, kind, maxPlayers, string.Empty);

    /// <summary>Отказ на комнату с причиной.</summary>
    /// <param name="reason">Причина.</param>
    /// <param name="kind">Вид комнаты.</param>
    /// <param name="message">Фраза для лобби/лога.</param>
    public static SandboxRoomDecision Deny(
        SandboxDenialReason reason,
        SandboxRoomKind kind,
        string message)
        => new(false, reason, kind, 0, message);
}

/// <summary>
/// Серверная политика песочницы: главный выключатель, допустимые роли, токен/белый список,
/// лимиты песочных комнат и правила по умолчанию.
/// </summary>
/// <remarks>
/// <para>
/// По умолчанию песочница <b>выключена</b> и клиенты не могут включать её сами.
/// Включать её может хост (владелец сервера) или администратор с токеном/местом в белом списке.
/// </para>
/// <para>
/// Политика — только данные: она не меняет сетевой протокол и снимок симуляции. Секрет
/// <see cref="AdminToken"/> не попадает в <see cref="ToJson"/> без явного разрешения и никогда
/// не пишется в журнал аудита.
/// </para>
/// </remarks>
public sealed class SandboxServerPolicy
{
    /// <summary>Текущая версия схемы серверной политики.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальная длина токена администратора.</summary>
    public const int MaxTokenLength = 256;

    /// <summary>Максимальное число песочных комнат на сервере.</summary>
    public const int MaxRoomsLimit = 64;

    /// <summary>Максимальное число игроков в одной песочной комнате.</summary>
    public const int MaxPlayersLimit = 16;

    /// <summary>Версия схемы политики.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Разрешена ли песочница на сервере (по умолчанию выключена).</summary>
    public bool Enabled { get; set; }

    /// <summary>Разрешена ли песочница в одиночной игре.</summary>
    public bool AllowSinglePlayer { get; set; } = true;

    /// <summary>Разрешены ли отдельные песочные комнаты на сервере.</summary>
    public bool AllowSandboxRooms { get; set; } = true;

    /// <summary>Разрешено ли клиентам самим включать песочницу (по умолчанию нет).</summary>
    public bool AllowClientSelfEnable { get; set; }

    /// <summary>Требовать ли причину включения/операции на сервере.</summary>
    public bool RequireReason { get; set; } = true;

    /// <summary>Требовать ли токен от хоста (по умолчанию хост доверенный).</summary>
    public bool RequireTokenForHost { get; set; }

    /// <summary>Требовать ли токен или белый список от удалённого администратора.</summary>
    public bool RequireAdminToken { get; set; } = true;

    /// <summary>Сколько песочных комнат разрешено одновременно.</summary>
    public int MaxSandboxRooms { get; set; } = 4;

    /// <summary>Сколько игроков разрешено в одной песочной комнате.</summary>
    public int MaxPlayersPerSandboxRoom { get; set; } = 4;

    /// <summary>Минимальная роль для удалённого включения песочницы.</summary>
    public PlayerRole MinimumServerRole { get; set; } = PlayerRole.Host;

    /// <summary>Токен администратора. Не выгружается в JSON без явного разрешения.</summary>
    public string AdminToken { get; set; } = string.Empty;

    /// <summary>Белый список идентификаторов игроков-администраторов.</summary>
    public List<int> AdminPlayerIds { get; set; } = new();

    /// <summary>Белый список имён администраторов (без учёта регистра).</summary>
    public List<string> AdminNames { get; set; } = new();

    /// <summary>Правила песочницы по умолчанию для новых сессий.</summary>
    public SandboxRules DefaultRules { get; set; } = SandboxRules.CreateDefault();

    /// <summary>Создаёт безопасную политику по умолчанию: песочница выключена.</summary>
    public static SandboxServerPolicy CreateDefault() => new();

    /// <summary>
    /// Проверяет, можно ли открыть комнату, как данные для лобби/хоста: без изменения
    /// сетевого протокола. Обычная комната разрешена всегда, песочная — по политике и лимиту.
    /// </summary>
    /// <param name="kind">Вид комнаты.</param>
    /// <param name="currentSandboxRooms">Сколько песочных комнат уже открыто.</param>
    public SandboxRoomDecision EvaluateRoom(SandboxRoomKind kind, int currentSandboxRooms)
    {
        if (!Enum.IsDefined(typeof(SandboxRoomKind), kind))
        {
            return SandboxRoomDecision.Deny(
                SandboxDenialReason.InvalidRequest,
                kind,
                "Неизвестный вид комнаты.");
        }

        if (kind == SandboxRoomKind.Normal)
        {
            return SandboxRoomDecision.Allow(kind, MaxPlayersPerSandboxRoom);
        }

        if (!Enabled)
        {
            return SandboxRoomDecision.Deny(
                SandboxDenialReason.ServerPolicyDisabled,
                kind,
                "Политика сервера выключает песочницу.");
        }

        if (!AllowSandboxRooms)
        {
            return SandboxRoomDecision.Deny(
                SandboxDenialReason.ServerPolicyNoSandboxRooms,
                kind,
                "Сервер не разрешает отдельные песочные комнаты.");
        }

        int rooms = currentSandboxRooms < 0 ? 0 : currentSandboxRooms;
        if (rooms >= MaxSandboxRooms)
        {
            return SandboxRoomDecision.Deny(
                SandboxDenialReason.ServerLimitReached,
                kind,
                "Достигнут лимит песочных комнат сервера.");
        }

        return SandboxRoomDecision.Allow(kind, MaxPlayersPerSandboxRoom);
    }

    /// <summary>Создаёт включённую серверную политику с токеном администратора.</summary>
    /// <param name="adminToken">Токен администратора (может быть пустым только при белом списке).</param>
    /// <param name="rules">Правила по умолчанию; <see langword="null"/> — пресет песочницы.</param>
    public static SandboxServerPolicy CreateSandboxServer(
        string adminToken,
        SandboxRules? rules = null)
    {
        var policy = new SandboxServerPolicy
        {
            Enabled = true,
            AdminToken = SandboxJson.NormalizeText(adminToken, MaxTokenLength),
            DefaultRules = (rules ?? SandboxRules.CreateDefault()).Sanitized(),
        };
        policy.Normalize();
        return policy;
    }

    /// <summary>Проверяет токен администратора без раннего выхода по символам.</summary>
    /// <param name="token">Предъявленный токен.</param>
    /// <returns><see langword="true"/>, если токен задан и совпадает.</returns>
    public bool MatchesToken(string? token)
    {
        if (string.IsNullOrEmpty(AdminToken) || string.IsNullOrEmpty(token))
        {
            return false;
        }

        int diff = AdminToken.Length ^ token.Length;
        int count = Math.Min(AdminToken.Length, token.Length);
        for (int i = 0; i < count; i++)
        {
            diff |= AdminToken[i] ^ token[i];
        }

        return diff == 0;
    }

    /// <summary>Проверяет, входит ли игрок в белый список администраторов по id или имени.</summary>
    /// <param name="playerId">Идентификатор игрока (0 — неизвестен).</param>
    /// <param name="name">Имя игрока (может быть пустым).</param>
    public bool IsAdminAllowlisted(int playerId, string? name)
    {
        if (playerId > 0 && AdminPlayerIds.Contains(playerId))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string trimmed = name.Trim();
        for (int i = 0; i < AdminNames.Count; i++)
        {
            if (string.Equals(AdminNames[i], trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Создаёт глубокую копию политики.</summary>
    public SandboxServerPolicy Clone()
    {
        var copy = new SandboxServerPolicy
        {
            SchemaVersion = SchemaVersion,
            Enabled = Enabled,
            AllowSinglePlayer = AllowSinglePlayer,
            AllowSandboxRooms = AllowSandboxRooms,
            AllowClientSelfEnable = AllowClientSelfEnable,
            RequireReason = RequireReason,
            RequireTokenForHost = RequireTokenForHost,
            RequireAdminToken = RequireAdminToken,
            MaxSandboxRooms = MaxSandboxRooms,
            MaxPlayersPerSandboxRoom = MaxPlayersPerSandboxRoom,
            MinimumServerRole = MinimumServerRole,
            AdminToken = AdminToken,
            AdminPlayerIds = new List<int>(AdminPlayerIds),
            AdminNames = new List<string>(AdminNames),
            DefaultRules = DefaultRules.Clone(),
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует политику: клампы лимитов, чистка списков, обрезка токена.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        MaxSandboxRooms = SandboxJson.Clamp(MaxSandboxRooms, 1, MaxRoomsLimit);
        MaxPlayersPerSandboxRoom = SandboxJson.Clamp(MaxPlayersPerSandboxRoom, 1, MaxPlayersLimit);
        if (!SandboxJson.IsValidRole(MinimumServerRole))
        {
            MinimumServerRole = PlayerRole.Host;
        }

        AdminToken = SandboxJson.NormalizeText(AdminToken, MaxTokenLength);
        AdminPlayerIds ??= new List<int>();
        AdminNames ??= new List<string>();
        DefaultRules ??= SandboxRules.CreateDefault();
        DefaultRules.Normalize();

        var ids = new List<int>();
        var seenIds = new HashSet<int>();
        for (int i = 0; i < AdminPlayerIds.Count; i++)
        {
            int id = AdminPlayerIds[i];
            if (id > 0 && seenIds.Add(id))
            {
                ids.Add(id);
            }
        }

        AdminPlayerIds = ids;

        var names = new List<string>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < AdminNames.Count; i++)
        {
            string name = SandboxJson.NormalizeText(AdminNames[i], SandboxJson.MaxActorLength);
            if (name.Length > 0 && seenNames.Add(name))
            {
                names.Add(name);
            }
        }

        AdminNames = names;
    }

    /// <summary>Возвращает список проблем политики; пустой список означает корректность.</summary>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();

        if (MaxSandboxRooms < 1 || MaxSandboxRooms > MaxRoomsLimit)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Лимит песочных комнат вне диапазона 1–{MaxRoomsLimit}."));
        }

        if (MaxPlayersPerSandboxRoom < 1 || MaxPlayersPerSandboxRoom > MaxPlayersLimit)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Лимит игроков в песочной комнате вне диапазона 1–{MaxPlayersLimit}."));
        }

        if (!SandboxJson.IsValidRole(MinimumServerRole))
        {
            issues.Add("Неизвестная минимальная роль сервера.");
        }

        if (AdminToken.Length > MaxTokenLength)
        {
            issues.Add("Токен администратора слишком длинный.");
        }

        if (Enabled
            && RequireAdminToken
            && string.IsNullOrEmpty(AdminToken)
            && AdminPlayerIds.Count == 0
            && AdminNames.Count == 0)
        {
            issues.Add("Включённая песочница без токена и белого списка: удалённые администраторы недоступны.");
        }

        if (DefaultRules is null)
        {
            issues.Add("Правила песочницы по умолчанию отсутствуют.");
        }
        else
        {
            issues.AddRange(DefaultRules.Validate());
        }

        return issues;
    }

    /// <summary>Сериализует политику в JSON; по умолчанию секрет не выгружается.</summary>
    /// <param name="policy">Политика.</param>
    /// <param name="includeSecret">Включить ли токен администратора в JSON.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="policy"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SandboxServerPolicy policy, bool includeSecret = false)
    {
        ArgumentNullException.ThrowIfNull(policy);
        SandboxServerPolicy snapshot = policy.Clone();
        if (!includeSecret)
        {
            snapshot.AdminToken = string.Empty;
        }

        return JsonSerializer.Serialize(snapshot, SandboxJson.Options);
    }

    /// <summary>Разбирает и нормализует JSON серверной политики.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/> (токен может отсутствовать).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static SandboxServerPolicy FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустая серверная политика песочницы.");
        }

        try
        {
            SandboxServerPolicy? policy = JsonSerializer.Deserialize<SandboxServerPolicy>(
                json,
                SandboxJson.Options);
            if (policy is null)
            {
                throw new InvalidDataException("Серверная политика песочницы не содержит состояния.");
            }

            if (policy.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы серверной политики песочницы: {policy.SchemaVersion}."));
            }

            policy.Normalize();
            return policy;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Серверная политика песочницы повреждена.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException(
                "Серверная политика песочницы имеет неподдерживаемый формат.",
                ex);
        }
    }

    /// <summary>Пытается разобрать JSON серверной политики без исключения.</summary>
    /// <param name="json">JSON политики (может быть <see langword="null"/>).</param>
    /// <param name="policy">Нормализованная политика или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out SandboxServerPolicy? policy)
    {
        policy = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            policy = FromJson(json);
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