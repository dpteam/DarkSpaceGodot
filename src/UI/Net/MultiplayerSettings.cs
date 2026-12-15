using System;
using DarkSpace.Core.Network.Net;
using Godot;

namespace DarkSpace.UI.Net;

/// <summary>
/// Небольшие сохраняемые настройки сетевой игры: имя пилота, адрес мастера и последний прямой адрес.
/// </summary>
/// <remarks>
/// Хранится отдельно от <c>settings.json</c> (<c>user://multiplayer.cfg</c> через <see cref="ConfigFile"/>),
/// чтобы не менять формат игровых настроек и golden-тесты. Приоритет адреса мастера:
/// переменная окружения <c>DARKSPACE_MASTER_URL</c> → сохранённое значение → встроенный
/// <see cref="DefaultMasterUrl"/> (<c>http://play.dartpower.xyz:27500</c>).
/// </remarks>
public static class MultiplayerSettings
{
    /// <summary>Путь к файлу настроек сети в <c>user://</c>.</summary>
    public const string DefaultPath = "user://multiplayer.cfg";

    /// <summary>
    /// Адрес мастера по умолчанию — публичный мастер Dark Space (VPS владельца, порт 27500).
    /// Для локальной проверки укажите <c>http://127.0.0.1:27500</c> в поле UI или через
    /// переменную окружения <c>DARKSPACE_MASTER_URL</c>.
    /// </summary>
    public const string DefaultMasterUrl = "http://play.dartpower.xyz:27500";

    /// <summary>Прямой адрес хоста по умолчанию (LAN/локальный тест).</summary>
    public const string DefaultDirectAddress = "127.0.0.1:27502";

    /// <summary>Имя пилота по умолчанию.</summary>
    public const string DefaultPlayerName = "Пилот";

    private const string Section = "multiplayer";
    private const string MasterUrlEnv = "DARKSPACE_MASTER_URL";

    private static bool _loaded;

    /// <summary>Имя пилота (санитизируется при сохранении).</summary>
    public static string PlayerName { get; set; } = DefaultPlayerName;

    /// <summary>Адрес мастер-сервера (HTTP/HTTPS, без завершающего слэша).</summary>
    public static string MasterUrl { get; set; } = DefaultMasterUrl;

    /// <summary>Последний прямой адрес <c>host:port</c>.</summary>
    public static string DirectAddress { get; set; } = DefaultDirectAddress;

    /// <summary>Загружает настройки один раз за процесс (при отсутствии файла — значения по умолчанию).</summary>
    public static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        Load();
    }

    /// <summary>Читает настройки из файла, подставляя значения по умолчанию при ошибке.</summary>
    public static void Load()
    {
        string? envMaster = ResolveEnvMasterUrl();
        PlayerName = DefaultPlayerName;
        MasterUrl = envMaster ?? DefaultMasterUrl;
        DirectAddress = DefaultDirectAddress;

        var config = new ConfigFile();
        Error error = config.Load(DefaultPath);
        if (error != Error.Ok)
        {
            MasterUrl = NormalizeMasterUrl(MasterUrl);
            return;
        }

        PlayerName = NormalizeName(config.GetValue(Section, "playerName", PlayerName).AsString());
        string storedMaster = config.GetValue(Section, "masterUrl", string.Empty).AsString();
        MasterUrl = envMaster ?? NormalizeMasterUrl(string.IsNullOrWhiteSpace(storedMaster) ? DefaultMasterUrl : storedMaster);
        DirectAddress = NormalizeDirectAddress(config.GetValue(Section, "directAddress", DirectAddress).AsString());
    }

    /// <summary>Сохраняет текущие настройки на диск.</summary>
    public static void Save()
    {
        PlayerName = NormalizeName(PlayerName);
        MasterUrl = NormalizeMasterUrl(MasterUrl);
        DirectAddress = NormalizeDirectAddress(DirectAddress);

        var config = new ConfigFile();
        config.SetValue(Section, "playerName", PlayerName);
        config.SetValue(Section, "masterUrl", MasterUrl);
        config.SetValue(Section, "directAddress", DirectAddress);
        Error error = config.Save(DefaultPath);
        if (error != Error.Ok)
        {
            GD.PushWarning($"Не удалось сохранить настройки сети: {error}.");
        }
    }

    /// <summary>Нормализует имя пилота (trim, лимит протокола, пусто → «Пилот»).</summary>
    /// <param name="name">Сырое имя.</param>
    public static string NormalizeName(string? name)
    {
        string clean = NetTextSanitizer.SanitizeName(name);
        return clean.Length == 0 ? DefaultPlayerName : clean;
    }

    /// <summary>
    /// Нормализует адрес мастер-сервера: добавляет <c>http://</c> при отсутствии схемы,
    /// убирает завершающие слэши; пустое значение → адрес по умолчанию.
    /// </summary>
    /// <param name="url">Сырой адрес.</param>
    public static string NormalizeMasterUrl(string? url)
    {
        string value = (url ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            value = DefaultMasterUrl;
        }

        if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            value = "http://" + value;
        }

        return value.TrimEnd('/');
    }

    /// <summary>
    /// Разбирает прямой адрес <c>host:port</c> (порт по умолчанию — <see cref="NetDefaults.DirectPort"/>).
    /// </summary>
    /// <param name="address">Сырой адрес.</param>
    /// <param name="host">Адрес хоста.</param>
    /// <param name="port">TCP-порт.</param>
    /// <returns><see langword="false"/>, если адрес пуст или порт некорректен.</returns>
    public static bool TryParseDirectAddress(string? address, out string host, out int port)
    {
        host = string.Empty;
        port = NetDefaults.DirectPort;
        string value = (address ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return false;
        }

        int colon = value.LastIndexOf(':');
        if (colon > 0 && colon < value.Length - 1)
        {
            string hostPart = value[..colon].Trim();
            string portPart = value[(colon + 1)..].Trim();
            if (int.TryParse(portPart, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int parsed)
                && parsed is > 0 and <= 65535)
            {
                host = hostPart.Length > 0 ? hostPart : "127.0.0.1";
                port = parsed;
                return true;
            }

            return false;
        }

        host = value;
        return true;
    }

    /// <summary>Нормализует прямой адрес (пусто/некорректно → значение по умолчанию).</summary>
    /// <param name="address">Сырой адрес.</param>
    public static string NormalizeDirectAddress(string? address)
        => TryParseDirectAddress(address, out string host, out int port) ? $"{host}:{port}" : DefaultDirectAddress;

    private static string? ResolveEnvMasterUrl()
    {
        string? env = System.Environment.GetEnvironmentVariable(MasterUrlEnv);
        return string.IsNullOrWhiteSpace(env) ? null : NormalizeMasterUrl(env);
    }
}
