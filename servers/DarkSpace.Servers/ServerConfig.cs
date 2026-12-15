using System.Globalization;

namespace DarkSpace.Servers;

/// <summary>Режим работы процесса серверов.</summary>
public enum ServerMode
{
    /// <summary>Мастер (HTTP) и релей (TCP) в одном процессе с общим in-memory реестром комнат.</summary>
    All,

    /// <summary>Только мастер HTTP API.</summary>
    Master,

    /// <summary>Только релей TCP (без общего реестра; регистрация хоста доверенная).</summary>
    Relay,
}

/// <summary>Конфигурация серверов, собранная из аргументов командной строки и переменных окружения.</summary>
public sealed class ServerConfig
{
    /// <summary>Порт мастера по умолчанию (TCP, только Dark Space; не пересекается с DPTDOOM/DPTDOOM2D/AdHoc).</summary>
    public const int DefaultMasterPort = 27500;

    /// <summary>Порт релея по умолчанию (TCP, только Dark Space).</summary>
    public const int DefaultRelayPort = 27501;

    /// <summary>Прямой порт хоста игры по умолчанию (directPort в POST /v1/rooms), только Dark Space.</summary>
    public const int DefaultDirectPort = 27502;

    /// <summary>TTL комнаты по умолчанию (секунды).</summary>
    public const int DefaultRoomTtlSeconds = 30;

    /// <summary>Максимум одновременных комнат по умолчанию.</summary>
    public const int DefaultMaxRooms = 128;

    /// <summary>Максимум клиентских подключений на комнату в релее по умолчанию (хост + 3 клиента).</summary>
    public const int DefaultMaxClientsPerRoom = 4;

    /// <summary>Таймаут первого (handshake) кадра релея по умолчанию (секунды).</summary>
    public const double DefaultHandshakeTimeoutSeconds = 10;

    /// <summary>Имя переменной окружения для порта мастера.</summary>
    public const string EnvMasterPort = "DARKSPACE_MASTER_PORT";

    /// <summary>Имя переменной окружения для порта релея.</summary>
    public const string EnvRelayPort = "DARKSPACE_RELAY_PORT";

    /// <summary>Имя переменной окружения для публичного хоста.</summary>
    public const string EnvPublicHost = "DARKSPACE_PUBLIC_HOST";

    /// <summary>Режим работы.</summary>
    public ServerMode Mode { get; init; } = ServerMode.All;

    /// <summary>Адрес привязки TCP-листенеров (мастер и релей).</summary>
    public string Bind { get; init; } = "0.0.0.0";

    /// <summary>TCP-порт мастера (HTTP).</summary>
    public int MasterPort { get; init; } = DefaultMasterPort;

    /// <summary>TCP-порт релея.</summary>
    public int RelayPort { get; init; } = DefaultRelayPort;

    /// <summary>Публичный хост для relayHost; пустая строка — брать из Host HTTP-запроса.</summary>
    public string PublicHost { get; init; } = string.Empty;

    /// <summary>TTL комнаты в секундах (обновляется heartbeat'ом PATCH).</summary>
    public int RoomTtlSeconds { get; init; } = DefaultRoomTtlSeconds;

    /// <summary>Максимум активных комнат.</summary>
    public int MaxRooms { get; init; } = DefaultMaxRooms;

    /// <summary>Максимум клиентских подключений на комнату в релее.</summary>
    public int MaxClientsPerRoom { get; init; } = DefaultMaxClientsPerRoom;

    /// <summary>Сколько секунд ждать первый кадр (register/join) на релее.</summary>
    public double HandshakeTimeoutSeconds { get; init; } = DefaultHandshakeTimeoutSeconds;

    /// <summary>Idle-таймаут подключений релея в секундах; 0 — выключен.</summary>
    public double IdleTimeoutSeconds { get; init; }

    /// <summary>Подробный лог (DEBUG-строки).</summary>
    public bool Verbose { get; init; }

    /// <summary>Запустить встроенный selftest и выйти.</summary>
    public bool SelfTest { get; init; }

    /// <summary>Показать справку и выйти.</summary>
    public bool ShowHelp { get; init; }

    /// <summary>Адрес мастера для режима relay (принимается для совместимости CLI; токены не проверяются).</summary>
    public string MasterUrl { get; init; } = string.Empty;

    /// <summary>Ошибка разбора аргументов; null, если конфигурация корректна.</summary>
    public string? ConfigError { get; init; }

    /// <summary>Краткая справка по аргументам командной строки.</summary>
    public static string HelpText =>
        """
        Dark Space Servers — мастер (HTTP REST) и релей (TCP) для игры с друзьями.

        Использование:
          dotnet run --project servers/DarkSpace.Servers -- [параметры]

        Параметры:
          --mode all|master|relay        Режим: all (по умолчанию) — мастер+релей в одном процессе;
                                         master — только HTTP-мастер; relay — только TCP-релей.
          --bind <addr>                  Адрес привязки (по умолчанию 0.0.0.0).
          --master-port <port>           Порт HTTP-мастера (по умолчанию 27500, env DARKSPACE_MASTER_PORT).
          --relay-port <port>            Порт TCP-релея (по умолчанию 27501, env DARKSPACE_RELAY_PORT).
          --public-host <host>           Публичный хост для relayHost (по умолчанию из Host запроса,
                                         env DARKSPACE_PUBLIC_HOST). Пример: play.example.com.
          --room-ttl-seconds <sec>       TTL комнаты без heartbeat (по умолчанию 30, 1..3600).
          --max-rooms <n>                Максимум активных комнат (по умолчанию 128, 1..4096).
          --max-clients-per-room <n>     Максимум клиентских подключений релея на комнату (по умолчанию 4, 1..16).
          --handshake-timeout-seconds <s> Таймаут первого кадра релея (по умолчанию 10, 1..120).
          --idle-timeout-seconds <s>     Закрывать подключения релея без трафика через N секунд (0 — выкл.).
          --master-url <url>             Принимается для режима relay; отдельный релей не проверяет токены
                                         (см. servers/README.md), значение только логируется.
          --verbose                      Подробный лог.
          --selftest                     Запустить встроенные проверки (мастер + релей на loopback) и выйти.
          --help, -h                     Эта справка.

        Коды выхода: 0 — успех, 1 — ошибка запуска/selftest, 2 — неверные аргументы.
        """;

    /// <summary>Разбирает аргументы командной строки с учётом переменных окружения.</summary>
    /// <param name="args">Аргументы процесса.</param>
    /// <param name="getEnvironmentVariable">Функция чтения переменных окружения.</param>
    /// <returns>Конфигурация; при ошибке заполнено <see cref="ConfigError"/>.</returns>
    public static ServerConfig Parse(string[] args, Func<string, string?> getEnvironmentVariable)
    {
        var mode = ServerMode.All;
        var bind = "0.0.0.0";
        var masterPort = ReadEnvInt(getEnvironmentVariable, EnvMasterPort) ?? DefaultMasterPort;
        var relayPort = ReadEnvInt(getEnvironmentVariable, EnvRelayPort) ?? DefaultRelayPort;
        var publicHost = NormalizePublicHost(getEnvironmentVariable(EnvPublicHost));
        var roomTtl = DefaultRoomTtlSeconds;
        var maxRooms = DefaultMaxRooms;
        var maxClients = DefaultMaxClientsPerRoom;
        var handshake = DefaultHandshakeTimeoutSeconds;
        var idle = 0.0;
        var verbose = false;
        var selfTest = false;
        var showHelp = false;
        var masterUrl = string.Empty;

        try
        {
            for (var i = 0; i < args.Length; i++)
            {
                var raw = args[i];
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                string name;
                string? inlineValue = null;
                var equals = raw.IndexOf('=');
                if (raw.StartsWith("--", StringComparison.Ordinal) && equals > 0)
                {
                    name = raw[..equals];
                    inlineValue = raw[(equals + 1)..];
                }
                else
                {
                    name = raw;
                }

                switch (name.ToLowerInvariant())
                {
                    case "--help":
                    case "-h":
                    case "/?":
                        showHelp = true;
                        break;
                    case "--version":
                        showHelp = true;
                        break;
                    case "--verbose":
                        verbose = true;
                        break;
                    case "--selftest":
                        selfTest = true;
                        break;
                    case "--mode":
                        mode = ParseMode(NextValue(args, ref i, name, inlineValue));
                        break;
                    case "--bind":
                        bind = NextValue(args, ref i, name, inlineValue).Trim();
                        if (bind.Length == 0)
                        {
                            throw new ArgumentException("--bind не может быть пустым");
                        }

                        break;
                    case "--master-port":
                        masterPort = ParseInt(name, NextValue(args, ref i, name, inlineValue), 1, 65535);
                        break;
                    case "--relay-port":
                        relayPort = ParseInt(name, NextValue(args, ref i, name, inlineValue), 1, 65535);
                        break;
                    case "--public-host":
                        publicHost = NormalizePublicHost(NextValue(args, ref i, name, inlineValue));
                        break;
                    case "--room-ttl-seconds":
                        roomTtl = ParseInt(name, NextValue(args, ref i, name, inlineValue), 1, 3600);
                        break;
                    case "--max-rooms":
                        maxRooms = ParseInt(name, NextValue(args, ref i, name, inlineValue), 1, 4096);
                        break;
                    case "--max-clients-per-room":
                        maxClients = ParseInt(name, NextValue(args, ref i, name, inlineValue), 1, 16);
                        break;
                    case "--handshake-timeout-seconds":
                        handshake = ParseDouble(name, NextValue(args, ref i, name, inlineValue), 1, 120);
                        break;
                    case "--idle-timeout-seconds":
                        idle = ParseDouble(name, NextValue(args, ref i, name, inlineValue), 0, 86400);
                        break;
                    case "--master-url":
                        masterUrl = NextValue(args, ref i, name, inlineValue).Trim();
                        break;
                    default:
                        throw new ArgumentException($"неизвестный аргумент '{raw}'");
                }
            }
        }
        catch (ArgumentException ex)
        {
            return new ServerConfig { ConfigError = ex.Message, ShowHelp = showHelp, SelfTest = selfTest };
        }

        return new ServerConfig
        {
            Mode = mode,
            Bind = bind,
            MasterPort = masterPort,
            RelayPort = relayPort,
            PublicHost = publicHost,
            RoomTtlSeconds = roomTtl,
            MaxRooms = maxRooms,
            MaxClientsPerRoom = maxClients,
            HandshakeTimeoutSeconds = handshake,
            IdleTimeoutSeconds = idle,
            Verbose = verbose,
            SelfTest = selfTest,
            ShowHelp = showHelp,
            MasterUrl = masterUrl,
        };
    }

    /// <summary>Нормализует публичный хост: trim, без схемы и завершающего слэша.</summary>
    /// <param name="value">Исходное значение.</param>
    /// <returns>Нормализованная строка (может быть пустой).</returns>
    public static string NormalizePublicHost(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var result = value.Trim();
        var scheme = result.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
        {
            result = result[(scheme + 3)..];
        }

        result = result.TrimEnd('/');
        var slash = result.IndexOf('/');
        if (slash >= 0)
        {
            result = result[..slash];
        }

        return result.Trim();
    }

    private static int? ReadEnvInt(Func<string, string?> getEnv, string name)
    {
        var raw = getEnv(name);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private static string NextValue(string[] args, ref int index, string name, string? inlineValue)
    {
        if (inlineValue != null)
        {
            return inlineValue;
        }

        if (index + 1 >= args.Length)
        {
            throw new ArgumentException($"для {name} не указано значение");
        }

        index++;
        return args[index];
    }

    private static ServerMode ParseMode(string raw)
    {
        return raw.Trim().ToLowerInvariant() switch
        {
            "all" => ServerMode.All,
            "master" => ServerMode.Master,
            "relay" => ServerMode.Relay,
            _ => throw new ArgumentException($"неизвестный режим '{raw}' (ожидается all|master|relay)"),
        };
    }

    private static int ParseInt(string name, string raw, int min, int max)
    {
        if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < min || value > max)
        {
            throw new ArgumentException($"{name}: ожидается целое {min}..{max}, получено '{raw}'");
        }

        return value;
    }

    private static double ParseDouble(string name, string raw, double min, double max)
    {
        if (!double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value) || value < min || value > max)
        {
            throw new ArgumentException($"{name}: ожидается число {min}..{max}, получено '{raw}'");
        }

        return value;
    }
}
