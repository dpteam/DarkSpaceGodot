using System.Security.Cryptography;
using System.Text;

namespace DarkSpace.Servers;

/// <summary>Неизменяемый снимок комнаты (включая секретные токены; наружу без токенов не отдаётся).</summary>
/// <param name="Code">6-символьный код комнаты.</param>
/// <param name="RoomName">Название комнаты.</param>
/// <param name="HostName">Ник хоста.</param>
/// <param name="Players">Текущее число игроков.</param>
/// <param name="MaxPlayers">Максимум игроков (2..4).</param>
/// <param name="Status">Статус: lobby или playing.</param>
/// <param name="WorldSeed">Сид мира.</param>
/// <param name="DirectPort">Прямой UDP-порт хоста.</param>
/// <param name="CreatedAt">Время создания (UTC).</param>
/// <param name="ExpiresAtMs">Монотонное время истечения TTL, мс.</param>
/// <param name="HostToken">Секретный токен хоста (32 hex).</param>
/// <param name="RelayToken">Секретный токен релея (32 hex).</param>
public sealed record RoomRecord(
    string Code,
    string RoomName,
    string HostName,
    int Players,
    int MaxPlayers,
    string Status,
    ulong WorldSeed,
    int DirectPort,
    DateTimeOffset CreatedAt,
    long ExpiresAtMs,
    string HostToken,
    string RelayToken);

/// <summary>Запрос на создание комнаты (сырые значения из JSON; санитизация внутри реестра).</summary>
public sealed class CreateRoomRequest
{
    /// <summary>Ник хоста.</summary>
    public string? HostName { get; init; }

    /// <summary>Название комнаты.</summary>
    public string? RoomName { get; init; }

    /// <summary>Максимум игроков (клампится в 2..4).</summary>
    public int MaxPlayers { get; init; } = 4;

    /// <summary>Сид мира.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Прямой порт хоста (1..65535, иначе 27502).</summary>
    public int DirectPort { get; init; } = ServerConfig.DefaultDirectPort;

    /// <summary>Статус комнаты (lobby|playing; иначе lobby).</summary>
    public string? Status { get; init; }
}

/// <summary>Результат обновления комнаты (heartbeat).</summary>
public enum RoomUpdateResult
{
    /// <summary>Обновлено.</summary>
    Ok,

    /// <summary>Комната не найдена или истекла.</summary>
    NotFound,

    /// <summary>Неверный токен хоста.</summary>
    Forbidden,
}

/// <summary>Результат проверки токена релея.</summary>
public enum RelayAuthResult
{
    /// <summary>Комната существует и токен совпадает.</summary>
    Ok,

    /// <summary>Комнаты нет или она истекла.</summary>
    NotFound,

    /// <summary>Токен не совпадает.</summary>
    InvalidToken,
}

/// <summary>Потокобезопасный in-memory реестр комнат с TTL, heartbeat, кодами и токенами.</summary>
public sealed class RoomRegistry : IDisposable
{
    /// <summary>Алфавит кодов комнат: 32 символа без I, O, 0, 1.</summary>
    public const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    /// <summary>Длина кода комнаты.</summary>
    public const int CodeLength = 6;

    /// <summary>Максимальная длина ника хоста после санитизации.</summary>
    public const int MaxHostNameLength = 24;

    /// <summary>Максимальная длина названия комнаты после санитизации.</summary>
    public const int MaxRoomNameLength = 32;

    /// <summary>Максимальная длина имени клиента релея.</summary>
    public const int MaxClientNameLength = 24;

    /// <summary>Значение hostName по умолчанию.</summary>
    public const string DefaultHostName = "Host";

    /// <summary>Значение roomName по умолчанию.</summary>
    public const string DefaultRoomName = "Room";

    /// <summary>Статус «в лобби».</summary>
    public const string StatusLobby = "lobby";

    /// <summary>Статус «идёт игра».</summary>
    public const string StatusPlaying = "playing";

    private const int CodeGenerationAttempts = 1024;
    private const int TokenBytes = 16;

    private readonly object _lock = new();
    private readonly Dictionary<string, RoomRecord> _rooms = new(StringComparer.Ordinal);
    private readonly ServerConfig _config;
    private readonly ServerLog _log;
    private readonly Func<long> _clockMs;
    private readonly Timer _cleanupTimer;
    private bool _disposed;

    /// <summary>Создаёт реестр и запускает таймер очистки истёкших комнат.</summary>
    /// <param name="config">Конфигурация сервера.</param>
    /// <param name="log">Журнал.</param>
    /// <param name="clockMs">Источник монотонного времени в мс (для тестов); по умолчанию Environment.TickCount64.</param>
    public RoomRegistry(ServerConfig config, ServerLog log, Func<long>? clockMs = null)
    {
        _config = config;
        _log = log;
        _clockMs = clockMs ?? (() => Environment.TickCount64);
        var intervalMs = Math.Max(100, Math.Min(1000, config.RoomTtlSeconds * 1000 / 3));
        _cleanupTimer = new Timer(_ => SafePrune(), null, intervalMs, intervalMs);
    }

    /// <summary>Событие удаления комнаты: (код, причина: expired|room_closed). Вызывается вне блокировки реестра.</summary>
    public event Action<string, string>? RoomRemoved;

    /// <summary>Количество активных комнат (с предварительной очисткой истёкших).</summary>
    public int Count
    {
        get
        {
            var removed = new List<(string Code, string Reason)>();
            int count;
            lock (_lock)
            {
                var now = _clockMs();
                PruneLocked(now, removed);
                count = _rooms.Count;
            }

            RaiseRemoved(removed);
            return count;
        }
    }

    /// <summary>
    /// Нормализует код комнаты: верхний регистр, без дефисов/пробелов, строго 6 символов алфавита.
    /// Русская раскладка ЙЦУКЕН переводится в физические клавиши QWERTY (например, «АУСЧО7» → FECXJ7).
    /// </summary>
    /// <param name="raw">Введённый код (например, "k7m2-q9").</param>
    /// <returns>Нормализованный код или null, если код некорректен.</returns>
    public static string? NormalizeCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        Span<char> buffer = stackalloc char[CodeLength];
        var length = 0;
        foreach (var ch in raw)
        {
            if (ch == '-' || char.IsWhiteSpace(ch))
            {
                continue;
            }

            var mapped = MapRussianLayout(char.ToUpperInvariant(ch));
            var upper = char.ToUpperInvariant(mapped);
            if (CodeAlphabet.IndexOf(upper) < 0 || length >= CodeLength)
            {
                return null;
            }

            buffer[length++] = upper;
        }

        return length == CodeLength ? new string(buffer) : null;
    }

    private static char MapRussianLayout(char upper) => upper switch
    {
        'Й' => 'Q',
        'Ц' => 'W',
        'У' => 'E',
        'К' => 'R',
        'Е' => 'T',
        'Н' => 'Y',
        'Г' => 'U',
        'Ш' => 'I',
        'Щ' => 'O',
        'З' => 'P',
        'Ф' => 'A',
        'Ы' => 'S',
        'В' => 'D',
        'А' => 'F',
        'П' => 'G',
        'Р' => 'H',
        'О' => 'J',
        'Л' => 'K',
        'Д' => 'L',
        'Я' => 'Z',
        'Ч' => 'X',
        'С' => 'C',
        'М' => 'V',
        'И' => 'B',
        'Т' => 'N',
        'Ь' => 'M',
        _ => upper,
    };

    /// <summary>
    /// Санитизирует пользовательскую строку: убирает управляющие символы и одиночные суррогаты,
    /// схлопывает пробелы, обрезает до <paramref name="maxLength"/>; пустой результат заменяется на <paramref name="fallback"/>.
    /// </summary>
    /// <param name="value">Исходная строка.</param>
    /// <param name="maxLength">Максимальная длина результата.</param>
    /// <param name="fallback">Значение при пустом результате.</param>
    /// <returns>Очищенная строка.</returns>
    public static string SanitizeText(string? value, int maxLength, string fallback)
    {
        if (string.IsNullOrEmpty(value) || maxLength <= 0)
        {
            return fallback;
        }

        var builder = new StringBuilder(Math.Min(value.Length, maxLength));
        var lastWasSpace = false;
        for (var i = 0; i < value.Length && builder.Length < maxLength; i++)
        {
            var ch = value[i];
            if (char.IsHighSurrogate(ch))
            {
                if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]) && builder.Length + 2 <= maxLength)
                {
                    builder.Append(ch);
                    builder.Append(value[i + 1]);
                    i++;
                    lastWasSpace = false;
                }

                continue;
            }

            if (char.IsLowSurrogate(ch))
            {
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }

                continue;
            }

            if (char.IsControl(ch))
            {
                continue;
            }

            builder.Append(ch);
            lastWasSpace = false;
        }

        var result = builder.ToString().TrimEnd();
        return result.Length == 0 ? fallback : result;
    }

    /// <summary>Создаёт комнату с уникальным кодом и новыми токенами.</summary>
    /// <param name="request">Параметры комнаты.</param>
    /// <returns>Созданная комната или null, если достигнут лимит комнат.</returns>
    public RoomRecord? Create(CreateRoomRequest request)
    {
        var removed = new List<(string Code, string Reason)>();
        RoomRecord? created = null;
        lock (_lock)
        {
            var now = _clockMs();
            PruneLocked(now, removed);
            if (_rooms.Count >= _config.MaxRooms)
            {
                created = null;
            }
            else
            {
                var code = GenerateUniqueCodeLocked();
                var hostName = SanitizeText(request.HostName, MaxHostNameLength, DefaultHostName);
                var roomName = SanitizeText(request.RoomName, MaxRoomNameLength, DefaultRoomName);
                var maxPlayers = Math.Clamp(request.MaxPlayers, 2, 4);
                var status = NormalizeStatus(request.Status) ?? StatusLobby;
                var directPort = request.DirectPort is >= 1 and <= 65535 ? request.DirectPort : ServerConfig.DefaultDirectPort;
                var nowUtc = DateTimeOffset.UtcNow;
                created = new RoomRecord(
                    Code: code,
                    RoomName: roomName,
                    HostName: hostName,
                    Players: 1,
                    MaxPlayers: maxPlayers,
                    Status: status,
                    WorldSeed: request.WorldSeed,
                    DirectPort: directPort,
                    CreatedAt: nowUtc,
                    ExpiresAtMs: now + _config.RoomTtlSeconds * 1000L,
                    HostToken: GenerateToken(),
                    RelayToken: GenerateToken());
                _rooms[code] = created;
            }
        }

        RaiseRemoved(removed);
        if (created != null)
        {
            _log.Verbose($"registry: created room={created.Code} maxPlayers={created.MaxPlayers} ttl={_config.RoomTtlSeconds}s rooms={Count}");
        }

        return created;
    }

    /// <summary>Возвращает активную комнату по нормализованному коду или null.</summary>
    /// <param name="code">Нормализованный код.</param>
    /// <returns>Снимок комнаты или null.</returns>
    public RoomRecord? Get(string code)
    {
        var removed = new List<(string Code, string Reason)>();
        RoomRecord? room = null;
        lock (_lock)
        {
            PruneLocked(_clockMs(), removed);
            _rooms.TryGetValue(code, out room);
        }

        RaiseRemoved(removed);
        return room;
    }

    /// <summary>Возвращает список активных комнат (с предварительной очисткой истёкших).</summary>
    /// <returns>Снимки комнат, отсортированные по времени создания.</returns>
    public IReadOnlyList<RoomRecord> List()
    {
        var removed = new List<(string Code, string Reason)>();
        List<RoomRecord> result;
        lock (_lock)
        {
            PruneLocked(_clockMs(), removed);
            result = new List<RoomRecord>(_rooms.Values);
        }

        RaiseRemoved(removed);
        result.Sort((a, b) =>
        {
            var byTime = a.CreatedAt.CompareTo(b.CreatedAt);
            return byTime != 0 ? byTime : string.CompareOrdinal(a.Code, b.Code);
        });
        return result;
    }

    /// <summary>Heartbeat/обновление комнаты: проверяет токен, обновляет игроков/статус и продлевает TTL.</summary>
    /// <param name="code">Нормализованный код.</param>
    /// <param name="hostToken">Токен хоста.</param>
    /// <param name="players">Новое число игроков (null — не менять).</param>
    /// <param name="status">Новый статус (lobby|playing; null/неизвестный — не менять).</param>
    /// <param name="updated">Обновлённый снимок при успехе.</param>
    /// <returns>Результат операции.</returns>
    public RoomUpdateResult Update(string code, string hostToken, int? players, string? status, out RoomRecord? updated)
    {
        var removed = new List<(string Code, string Reason)>();
        RoomUpdateResult result;
        updated = null;
        lock (_lock)
        {
            var now = _clockMs();
            PruneLocked(now, removed);
            if (!_rooms.TryGetValue(code, out var room))
            {
                result = RoomUpdateResult.NotFound;
            }
            else if (!TokenEquals(room.HostToken, hostToken))
            {
                result = RoomUpdateResult.Forbidden;
            }
            else
            {
                var newPlayers = players.HasValue ? Math.Clamp(players.Value, 1, room.MaxPlayers) : room.Players;
                var newStatus = NormalizeStatus(status) ?? room.Status;
                updated = room with
                {
                    Players = newPlayers,
                    Status = newStatus,
                    ExpiresAtMs = now + _config.RoomTtlSeconds * 1000L,
                };
                _rooms[code] = updated;
                result = RoomUpdateResult.Ok;
            }
        }

        RaiseRemoved(removed);
        return result;
    }

    /// <summary>Удаляет комнату (закрытие хостом).</summary>
    /// <param name="code">Нормализованный код.</param>
    /// <param name="hostToken">Токен хоста.</param>
    /// <returns>Результат операции.</returns>
    public RoomUpdateResult Delete(string code, string hostToken)
    {
        var removed = new List<(string Code, string Reason)>();
        RoomUpdateResult result;
        lock (_lock)
        {
            var now = _clockMs();
            PruneLocked(now, removed);
            if (!_rooms.TryGetValue(code, out var room))
            {
                result = RoomUpdateResult.NotFound;
            }
            else if (!TokenEquals(room.HostToken, hostToken))
            {
                result = RoomUpdateResult.Forbidden;
            }
            else
            {
                _rooms.Remove(code);
                removed.Add((code, "room_closed"));
                result = RoomUpdateResult.Ok;
            }
        }

        RaiseRemoved(removed);
        return result;
    }

    /// <summary>Проверяет комнату и токен релея (для регистрации хоста на релее в режиме all).</summary>
    /// <param name="code">Нормализованный код.</param>
    /// <param name="relayToken">Токен релея из relay_register.</param>
    /// <returns>Результат проверки.</returns>
    public RelayAuthResult ValidateRelay(string code, string relayToken)
    {
        var removed = new List<(string Code, string Reason)>();
        RelayAuthResult result;
        lock (_lock)
        {
            PruneLocked(_clockMs(), removed);
            if (!_rooms.TryGetValue(code, out var room))
            {
                result = RelayAuthResult.NotFound;
            }
            else if (!TokenEquals(room.RelayToken, relayToken))
            {
                result = RelayAuthResult.InvalidToken;
            }
            else
            {
                result = RelayAuthResult.Ok;
            }
        }

        RaiseRemoved(removed);
        return result;
    }

    /// <summary>Удаляет истёкшие комнаты и уведомляет подписчиков <see cref="RoomRemoved"/>.</summary>
    public void PruneExpired()
    {
        var removed = new List<(string Code, string Reason)>();
        lock (_lock)
        {
            PruneLocked(_clockMs(), removed);
        }

        RaiseRemoved(removed);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _cleanupTimer.Dispose();
    }

    private void SafePrune()
    {
        try
        {
            PruneExpired();
        }
        catch (Exception ex)
        {
            _log.Warn($"registry: prune failed: {ex.Message}");
        }
    }

    private void PruneLocked(long now, List<(string Code, string Reason)> removed)
    {
        if (_rooms.Count == 0)
        {
            return;
        }

        List<string>? expired = null;
        foreach (var pair in _rooms)
        {
            if (pair.Value.ExpiresAtMs <= now)
            {
                (expired ??= new List<string>()).Add(pair.Key);
            }
        }

        if (expired == null)
        {
            return;
        }

        foreach (var code in expired)
        {
            _rooms.Remove(code);
            removed.Add((code, "expired"));
            _log.Verbose($"registry: room={code} expired");
        }
    }

    private void RaiseRemoved(List<(string Code, string Reason)> removed)
    {
        if (removed.Count == 0)
        {
            return;
        }

        var handler = RoomRemoved;
        if (handler == null)
        {
            return;
        }

        foreach (var (code, reason) in removed)
        {
            try
            {
                handler(code, reason);
            }
            catch (Exception ex)
            {
                _log.Warn($"registry: RoomRemoved handler failed for {code}: {ex.Message}");
            }
        }
    }

    private string GenerateUniqueCodeLocked()
    {
        Span<char> chars = stackalloc char[CodeLength];
        for (var attempt = 0; attempt < CodeGenerationAttempts; attempt++)
        {
            for (var i = 0; i < CodeLength; i++)
            {
                chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
            }

            var code = new string(chars);
            if (!_rooms.ContainsKey(code))
            {
                return code;
            }
        }

        throw new InvalidOperationException("failed to generate a unique room code");
    }

    private static string GenerateToken()
    {
        Span<byte> bytes = stackalloc byte[TokenBytes];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string? NormalizeStatus(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return raw.Trim().ToLowerInvariant() switch
        {
            StatusLobby => StatusLobby,
            StatusPlaying => StatusPlaying,
            _ => null,
        };
    }

    private static bool TokenEquals(string expected, string? provided)
    {
        if (string.IsNullOrEmpty(provided))
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }
}
