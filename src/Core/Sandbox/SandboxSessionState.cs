using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Sandbox;

/// <summary>Детерминированное создание идентификаторов песочных сессий.</summary>
public static class SandboxSessionIds
{
    private const string SessionTag = "sandbox-session";
    private const string TimeTag = "sandbox-session-time";

    /// <summary>
    /// Создаёт 32-символьный hex-идентификатор из мирового сида, актора и игрового времени.
    /// Одинаковые входы всегда дают одинаковый идентификатор.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="actorId">Идентификатор актора.</param>
    /// <param name="activatedAtSecond">Игровое время включения, с.</param>
    public static string Create(ulong worldSeed, string? actorId, long activatedAtSecond)
    {
        ulong actorSeed = SeedHelper.FromString(SandboxJson.NormalizeText(actorId, SandboxJson.MaxActorLength));
        ulong timeSeed = unchecked((ulong)Math.Max(0L, activatedAtSecond));
        ulong first = SeedHelper.Combine(worldSeed, SessionTag, actorSeed);
        ulong second = SeedHelper.Combine(worldSeed, TimeTag, timeSeed);
        return SandboxJson.Hex16(first) + SandboxJson.Hex16(second);
    }

    /// <summary>Проверяет формат идентификатора песочной сессии.</summary>
    /// <param name="sessionId">Идентификатор.</param>
    public static bool IsValid(string? sessionId) => SandboxJson.IsHex32(sessionId);
}

/// <summary>
/// Состояние песочной сессии: активна ли она, кем и когда включена, с какими правилами,
/// меткой сейва и изоляцией прогресса.
/// </summary>
/// <remarks>
/// <para>
/// JSON schema 1 (camelCase, инвариантная культура). Схема 0 читается как legacy-состояние
/// и мигрирует в 1; более новые версии отвергаются. При загрузке <see cref="Normalize"/>
/// чинит режим/флаги, генерирует детерминированный идентификатор сессии, восстанавливает
/// метку песочного сейва и принудительно включает полную изоляцию прогресса.
/// </para>
/// <para>
/// Класс не зависит от движка, сети и системных часов: время передаётся вызывающим слоем.
/// </para>
/// </remarks>
public sealed class SandboxSessionState
{
    /// <summary>Текущая версия схемы состояния песочной сессии.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Режим песочницы.</summary>
    public SandboxMode Mode { get; set; } = SandboxMode.Off;

    /// <summary>Активна ли песочница (согласовано с <see cref="Mode"/>).</summary>
    public bool Active { get; set; }

    /// <summary>Мировой сид сессии.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Идентификатор песочной сессии.</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Идентификатор игрока, включившего песочницу.</summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>Имя игрока, включившего песочницу.</summary>
    public string ActorName { get; set; } = string.Empty;

    /// <summary>Роль игрока, включившего песочницу.</summary>
    public PlayerRole ActorRole { get; set; }

    /// <summary>Игровое время включения, с.</summary>
    public long ActivatedAtSecond { get; set; }

    /// <summary>Игровое время выключения, с (0 — ещё активна).</summary>
    public long DeactivatedAtSecond { get; set; }

    /// <summary>Причина включения/выключения.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>Правила и лимиты сессии.</summary>
    public SandboxRules Rules { get; set; } = SandboxRules.CreateDefault();

    /// <summary>Метка песочного сейва.</summary>
    public SandboxSaveFlag SaveFlag { get; set; } = new();

    /// <summary>Правила изоляции прогресса (в песочнице всё выключено).</summary>
    public SandboxProgressIsolation Isolation { get; set; } = SandboxProgressIsolation.Sandbox;

    /// <summary>Сессия авторизована сервером/хостом (а не только локально).</summary>
    public bool ServerAuthorized { get; set; }

    /// <summary>Код песочной комнаты (пусто в одиночной игре).</summary>
    public string RoomCode { get; set; } = string.Empty;

    /// <summary>Создаёт выключенное состояние для мира.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    public static SandboxSessionState CreateDisabled(ulong worldSeed) => new()
    {
        Mode = SandboxMode.Off,
        Active = false,
        WorldSeed = worldSeed,
        SaveFlag = SandboxSaveFlag.Normal(worldSeed),
        Isolation = SandboxProgressIsolation.Normal.Clone(),
        Rules = SandboxRules.None.Clone(),
    };

    /// <summary>Создаёт включённое состояние песочной сессии.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="authority">Кто включает песочницу.</param>
    /// <param name="rules">Правила; <see langword="null"/> — пресет по умолчанию.</param>
    /// <param name="activatedAtSecond">Игровое время включения, с.</param>
    /// <param name="reason">Причина включения.</param>
    /// <param name="serverAuthorized">Сессия подтверждена сервером/хостом.</param>
    /// <param name="roomCode">Код песочной комнаты (пусто в одиночной игре).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="authority"/> равен <see langword="null"/>.</exception>
    public static SandboxSessionState CreateActivated(
        ulong worldSeed,
        SandboxAuthority authority,
        SandboxRules? rules,
        long activatedAtSecond,
        string reason,
        bool serverAuthorized,
        string roomCode = "")
    {
        ArgumentNullException.ThrowIfNull(authority);

        long second = Math.Max(0L, activatedAtSecond);
        string actorId = SandboxJson.NormalizeText(authority.ActorId, SandboxJson.MaxActorLength);
        string sessionId = SandboxSessionIds.Create(worldSeed, actorId, second);
        SandboxRules normalizedRules = (rules ?? SandboxRules.CreateDefault()).Sanitized();

        var session = new SandboxSessionState
        {
            Mode = SandboxMode.On,
            Active = true,
            WorldSeed = worldSeed,
            SessionId = sessionId,
            ActorId = actorId,
            ActorName = SandboxJson.NormalizeText(authority.ActorName, SandboxJson.MaxActorLength),
            ActorRole = SandboxJson.IsValidRole(authority.Role) ? authority.Role : PlayerRole.Player,
            ActivatedAtSecond = second,
            DeactivatedAtSecond = 0L,
            Reason = SandboxJson.NormalizeText(reason, SandboxJson.MaxReasonLength),
            Rules = normalizedRules,
            SaveFlag = SandboxSaveFlag.Sandbox(sessionId, worldSeed, second),
            Isolation = SandboxProgressIsolation.Sandbox.Clone(),
            ServerAuthorized = serverAuthorized,
            RoomCode = SandboxJson.NormalizeText(roomCode, 16),
        };
        session.Normalize();
        return session;
    }

    /// <summary>Создаёт глубокую копию состояния.</summary>
    public SandboxSessionState Clone()
    {
        var copy = new SandboxSessionState
        {
            SchemaVersion = SchemaVersion,
            Mode = Mode,
            Active = Active,
            WorldSeed = WorldSeed,
            SessionId = SessionId,
            ActorId = ActorId,
            ActorName = ActorName,
            ActorRole = ActorRole,
            ActivatedAtSecond = ActivatedAtSecond,
            DeactivatedAtSecond = DeactivatedAtSecond,
            Reason = Reason,
            Rules = (Rules ?? SandboxRules.None).Clone(),
            SaveFlag = (SaveFlag ?? new SandboxSaveFlag()).Clone(),
            Isolation = (Isolation ?? SandboxProgressIsolation.Sandbox).Clone(),
            ServerAuthorized = ServerAuthorized,
            RoomCode = RoomCode,
        };
        copy.Normalize();
        return copy;
    }

    /// <summary>
    /// Нормализует состояние: согласует режим и флаг активности, чинит идентификатор сессии,
    /// восстанавливает метку сейва и принудительно включает изоляцию прогресса.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        if (!SandboxJson.IsValidMode(Mode))
        {
            Mode = SandboxMode.Off;
        }

        Active = Mode == SandboxMode.On;
        ActivatedAtSecond = Math.Max(0L, ActivatedAtSecond);
        DeactivatedAtSecond = Math.Max(0L, DeactivatedAtSecond);
        SessionId = SandboxJson.NormalizeText(SessionId, SandboxJson.MaxSessionLength);
        ActorId = SandboxJson.NormalizeText(ActorId, SandboxJson.MaxActorLength);
        ActorName = SandboxJson.NormalizeText(ActorName, SandboxJson.MaxActorLength);
        if (!SandboxJson.IsValidRole(ActorRole))
        {
            ActorRole = PlayerRole.Player;
        }

        Reason = SandboxJson.NormalizeText(Reason, SandboxJson.MaxReasonLength);
        RoomCode = SandboxJson.NormalizeText(RoomCode, 16);
        Rules ??= SandboxRules.CreateDefault();
        Rules.Normalize();
        SaveFlag ??= new SandboxSaveFlag();

        if (!Active)
        {
            if (DeactivatedAtSecond > 0L && DeactivatedAtSecond < ActivatedAtSecond)
            {
                DeactivatedAtSecond = ActivatedAtSecond;
            }

            SaveFlag = SandboxSaveFlag.Normal(WorldSeed);
            Isolation = SandboxProgressIsolation.Normal.Clone();
            return;
        }

        if (!SandboxSessionIds.IsValid(SessionId))
        {
            SessionId = SandboxSessionIds.Create(WorldSeed, ActorId, ActivatedAtSecond);
        }

        DeactivatedAtSecond = 0L;
        SaveFlag.IsSandbox = true;
        SaveFlag.SessionId = SessionId;
        SaveFlag.WorldSeed = WorldSeed;
        SaveFlag.ActivatedAtSecond = ActivatedAtSecond;
        SaveFlag.Space = SandboxSaveSpace.Namespace;
        SaveFlag.Normalize();
        Isolation = SandboxProgressIsolation.Sandbox.Clone();
    }

    /// <summary>Возвращает список проблем состояния; пустой список означает корректность.</summary>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();

        if (Mode != SandboxMode.On && Mode != SandboxMode.Off)
        {
            issues.Add("Неизвестный режим песочной сессии.");
        }

        if (Active != (Mode == SandboxMode.On))
        {
            issues.Add("Флаг активности не согласован с режимом песочницы.");
        }

        if (Rules is null)
        {
            issues.Add("Правила песочной сессии отсутствуют.");
        }
        else
        {
            issues.AddRange(Rules.Validate());
        }

        if (SaveFlag is null)
        {
            issues.Add("Метка песочного сейва отсутствует.");
        }
        else
        {
            issues.AddRange(SaveFlag.Validate());
        }

        if (!Active)
        {
            return issues;
        }

        if (!SandboxSessionIds.IsValid(SessionId))
        {
            issues.Add("У активной песочной сессии нет корректного идентификатора.");
        }

        if (!SandboxJson.HasReason(Reason))
        {
            issues.Add("У активной песочной сессии нет причины включения.");
        }

        if (!ServerAuthorized && !IsLocalOnlyAllowed())
        {
            issues.Add("Серверная песочница не подтверждена хостом/администратором.");
        }

        if (Isolation is null || !Isolation.IsFullyIsolated)
        {
            issues.Add("Активная песочница должна полностью изолировать прогресс.");
        }

        if (SaveFlag is { IsSandbox: false })
        {
            issues.Add("У активной песочницы метка сейва должна быть песочной.");
        }

        if (SaveFlag is not null && !string.Equals(SaveFlag.SessionId, SessionId, StringComparison.Ordinal))
        {
            issues.Add("Метка сейва относится к другой песочной сессии.");
        }

        if (SaveFlag is not null && SaveFlag.WorldSeed != WorldSeed)
        {
            issues.Add("Метка сейва относится к другому мировому сиду.");
        }

        return issues;
    }

    /// <summary>Сериализует состояние в детерминированный JSON camelCase.</summary>
    /// <param name="state">Состояние сессии.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SandboxSessionState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonSerializer.Serialize(state.Clone(), SandboxJson.Options);
    }

    /// <summary>Разбирает, мигрирует и нормализует JSON состояния песочной сессии.</summary>
    /// <param name="json">JSON схемы 0 или 1.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы новее поддерживаемой.</exception>
    public static SandboxSessionState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние песочной сессии.");
        }

        try
        {
            SandboxSessionState? state = JsonSerializer.Deserialize<SandboxSessionState>(
                json,
                SandboxJson.Options);
            if (state is null)
            {
                throw new InvalidDataException("Состояние песочной сессии не содержит данных.");
            }

            if (state.SchemaVersion < 0 || state.SchemaVersion > CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы песочной сессии: {state.SchemaVersion}."));
            }

            if (state.SchemaVersion == 0)
            {
                MigrateFromV0(state);
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние песочной сессии повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Состояние песочной сессии имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния песочной сессии без исключения.</summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out SandboxSessionState? state)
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
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    /// <summary>
    /// Локальная (одиночная) сессия не требует серверного подтверждения; сетевая — требует.
    /// Признак сети выводится из кода комнаты: пустой код считается одиночной игрой.
    /// </summary>
    private bool IsLocalOnlyAllowed() => RoomCode.Length == 0;

    private static void MigrateFromV0(SandboxSessionState state)
    {
        state.SchemaVersion = CurrentSchemaVersion;
        if (state.Active && state.Mode == SandboxMode.Off)
        {
            state.Mode = SandboxMode.On;
        }

        if (state.SaveFlag is null && state.Active)
        {
            state.SaveFlag = SandboxSaveFlag.Sandbox(
                state.SessionId,
                state.WorldSeed,
                state.ActivatedAtSecond);
        }
    }
}