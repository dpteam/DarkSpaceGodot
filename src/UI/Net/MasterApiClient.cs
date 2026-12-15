using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DarkSpace.Core.Network.Net;

namespace DarkSpace.UI.Net;

/// <summary>Ошибка мастер-сервера с понятным русским текстом для UI.</summary>
public sealed class MasterApiException : Exception
{
    /// <summary>Создаёт ошибку с текстом.</summary>
    public MasterApiException(string message)
        : base(message)
    {
    }

    /// <summary>Создаёт ошибку с текстом и внутренним исключением.</summary>
    public MasterApiException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary>Ответ <c>POST /v1/rooms</c>: код комнаты, токены и адрес relay.</summary>
/// <param name="Code">Код комнаты (6 символов).</param>
/// <param name="HostToken">Токен хоста для PATCH/DELETE.</param>
/// <param name="RelayToken">Токен регистрации комнаты на relay.</param>
/// <param name="RelayHost">Хост relay для клиентов.</param>
/// <param name="RelayPort">Порт relay.</param>
public sealed record MasterRoomCreated(string Code, string HostToken, string RelayToken, string RelayHost, int RelayPort);

/// <summary>Ответ <c>GET /v1/rooms/{code}</c>: план подключения к комнате.</summary>
/// <param name="Code">Код комнаты.</param>
/// <param name="RoomName">Название комнаты.</param>
/// <param name="HostName">Имя хоста.</param>
/// <param name="Players">Текущее число игроков.</param>
/// <param name="MaxPlayers">Максимум игроков.</param>
/// <param name="Status">Статус <c>lobby</c>/<c>playing</c>.</param>
/// <param name="WorldSeed">Мировой сид комнаты.</param>
/// <param name="RelayHost">Хост relay.</param>
/// <param name="RelayPort">Порт relay.</param>
public sealed record MasterRoomInfo(
    string Code,
    string RoomName,
    string HostName,
    int Players,
    int MaxPlayers,
    string Status,
    ulong WorldSeed,
    string RelayHost,
    int RelayPort);

/// <summary>Элемент списка <c>GET /v1/rooms</c>.</summary>
/// <param name="Code">Код комнаты.</param>
/// <param name="RoomName">Название комнаты.</param>
/// <param name="HostName">Имя хоста.</param>
/// <param name="Players">Игроков сейчас.</param>
/// <param name="MaxPlayers">Максимум игроков.</param>
/// <param name="Status">Статус комнаты.</param>
public sealed record MasterRoomListEntry(string Code, string RoomName, string HostName, int Players, int MaxPlayers, string Status);

/// <summary>
/// Минимальный HTTP-клиент мастер-сервера Dark Space (<c>/v1/rooms</c>), работающий в фоне
/// через <see cref="HttpClient"/> — без блокировки главного потока Godot.
/// </summary>
/// <remarks>
/// Все методы возвращают <see cref="Task"/> и бросают <see cref="MasterApiException"/> с русским
/// сообщением при недоступности сервера, таймауте или ошибке протокола. Контракт API —
/// <c>docs/multiplayer-servers.md</c> §4.
/// </remarks>
public static class MasterApiClient
{
    /// <summary>Таймаут HTTP-запроса к мастеру, секунды.</summary>
    public const int TimeoutSeconds = 6;

    private static readonly HttpClient Http = CreateClient();

    /// <summary>
    /// Создаёт комнату на мастере.
    /// </summary>
    /// <param name="masterUrl">Базовый адрес мастера.</param>
    /// <param name="hostName">Имя хоста.</param>
    /// <param name="roomName">Название комнаты.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="maxPlayers">Максимум игроков (2..4).</param>
    /// <param name="directPort">Порт прямого хоста (информационно).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public static async Task<MasterRoomCreated> CreateRoomAsync(
        string masterUrl,
        string hostName,
        string roomName,
        ulong worldSeed,
        int maxPlayers,
        int directPort,
        CancellationToken cancellationToken = default)
    {
        var payload = new Dictionary<string, object?>
        {
            ["hostName"] = hostName,
            ["roomName"] = roomName,
            ["maxPlayers"] = maxPlayers,
            ["worldSeed"] = worldSeed,
            ["directPort"] = directPort,
            ["status"] = "lobby",
        };

        using JsonDocument doc = await SendAsync(
            masterUrl,
            HttpMethod.Post,
            "/v1/rooms",
            JsonSerializer.Serialize(payload),
            hostToken: null,
            cancellationToken).ConfigureAwait(false);

        JsonElement root = doc.RootElement;
        string code = GetString(root, "code");
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new MasterApiException("Мастер вернул комнату без кода.");
        }

        return new MasterRoomCreated(
            code,
            GetString(root, "hostToken"),
            GetString(root, "relayToken"),
            GetString(root, "relayHost"),
            GetInt(root, "relayPort", NetDefaults.RelayPort));
    }

    /// <summary>Разрешает код комнаты в план подключения.</summary>
    /// <param name="masterUrl">Базовый адрес мастера.</param>
    /// <param name="code">Код комнаты.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Информацию о комнате или <see langword="null"/>, если комнаты нет.</returns>
    public static async Task<MasterRoomInfo?> ResolveRoomAsync(string masterUrl, string code, CancellationToken cancellationToken = default)
    {
        string clean = NormalizeCode(code);
        try
        {
            using JsonDocument doc = await SendAsync(
                masterUrl,
                HttpMethod.Get,
                $"/v1/rooms/{Uri.EscapeDataString(clean)}",
                body: null,
                hostToken: null,
                cancellationToken).ConfigureAwait(false);
            JsonElement root = doc.RootElement;
            return new MasterRoomInfo(
                GetString(root, "code"),
                GetString(root, "roomName"),
                GetString(root, "hostName"),
                GetInt(root, "players", 1),
                GetInt(root, "maxPlayers", NetDefaults.MaxPlayers),
                GetString(root, "status"),
                GetUlong(root, "worldSeed"),
                GetString(root, "relayHost"),
                GetInt(root, "relayPort", NetDefaults.RelayPort));
        }
        catch (MasterApiException ex) when (ex.Message.Contains("room_not_found", StringComparison.Ordinal))
        {
            return null;
        }
    }

    /// <summary>Возвращает список активных комнат.</summary>
    /// <param name="masterUrl">Базовый адрес мастера.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public static async Task<IReadOnlyList<MasterRoomListEntry>> ListRoomsAsync(string masterUrl, CancellationToken cancellationToken = default)
    {
        using JsonDocument doc = await SendAsync(
            masterUrl,
            HttpMethod.Get,
            "/v1/rooms",
            body: null,
            hostToken: null,
            cancellationToken).ConfigureAwait(false);

        var rooms = new List<MasterRoomListEntry>();
        if (doc.RootElement.TryGetProperty("rooms", out JsonElement array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in array.EnumerateArray())
            {
                rooms.Add(new MasterRoomListEntry(
                    GetString(item, "code"),
                    GetString(item, "roomName"),
                    GetString(item, "hostName"),
                    GetInt(item, "players", 1),
                    GetInt(item, "maxPlayers", NetDefaults.MaxPlayers),
                    GetString(item, "status")));
            }
        }

        return rooms;
    }

    /// <summary>Продлевает жизнь комнаты (heartbeat) и обновляет число игроков/статус.</summary>
    /// <param name="masterUrl">Базовый адрес мастера.</param>
    /// <param name="code">Код комнаты.</param>
    /// <param name="hostToken">Токен хоста.</param>
    /// <param name="players">Число игроков.</param>
    /// <param name="status"><c>lobby</c> или <c>playing</c>.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public static Task HeartbeatAsync(
        string masterUrl,
        string code,
        string hostToken,
        int players,
        string status,
        CancellationToken cancellationToken = default)
    {
        string payload = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["players"] = players,
            ["status"] = status == "playing" ? "playing" : "lobby",
        });

        return SendNoContentAsync(masterUrl, HttpMethod.Patch, $"/v1/rooms/{Uri.EscapeDataString(NormalizeCode(code))}", payload, hostToken, cancellationToken);
    }

    /// <summary>Удаляет комнату на мастере (лучшее усилие при выходе).</summary>
    /// <param name="masterUrl">Базовый адрес мастера.</param>
    /// <param name="code">Код комнаты.</param>
    /// <param name="hostToken">Токен хоста.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public static Task DeleteRoomAsync(
        string masterUrl,
        string code,
        string hostToken,
        CancellationToken cancellationToken = default)
        => SendNoContentAsync(masterUrl, HttpMethod.Delete, $"/v1/rooms/{Uri.EscapeDataString(NormalizeCode(code))}", body: null, hostToken, cancellationToken);

    /// <summary>Нормализует код комнаты: верхний регистр, только буквы/цифры (дефисы убираются).</summary>
    /// <param name="code">Сырой код.</param>
    public static string NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(8);
        foreach (char c in code.Trim().ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private static async Task<JsonDocument> SendAsync(
        string masterUrl,
        HttpMethod method,
        string path,
        string? body,
        string? hostToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, BuildUri(masterUrl, path));
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        if (!string.IsNullOrEmpty(hostToken))
        {
            request.Headers.TryAddWithoutValidation("X-Host-Token", hostToken);
        }

        try
        {
            using HttpResponseMessage response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);
            string text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new MasterApiException(DescribeFailure(response.StatusCode, text));
            }

            return JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
        }
        catch (MasterApiException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MasterApiException("Мастер не отвечает (таймаут). Проверьте адрес мастера и запуск servers.");
        }
        catch (HttpRequestException ex)
        {
            throw new MasterApiException(
                "Не удалось подключиться к мастер-серверу. Проверьте адрес и что запущен servers/run-servers.cmd.",
                ex);
        }
        catch (JsonException ex)
        {
            throw new MasterApiException("Мастер вернул некорректный ответ.", ex);
        }
    }

    private static async Task SendNoContentAsync(
        string masterUrl,
        HttpMethod method,
        string path,
        string? body,
        string? hostToken,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, BuildUri(masterUrl, path));
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        if (!string.IsNullOrEmpty(hostToken))
        {
            request.Headers.TryAddWithoutValidation("X-Host-Token", hostToken);
        }

        try
        {
            using HttpResponseMessage response = await Http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                string text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                throw new MasterApiException(DescribeFailure(response.StatusCode, text));
            }
        }
        catch (MasterApiException)
        {
            throw;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MasterApiException("Мастер не отвечает (таймаут).");
        }
        catch (HttpRequestException ex)
        {
            throw new MasterApiException("Нет связи с мастер-сервером.", ex);
        }
    }

    private static Uri BuildUri(string masterUrl, string path)
    {
        string baseUrl = MultiplayerSettings.NormalizeMasterUrl(masterUrl);
        return new Uri(baseUrl + path, UriKind.Absolute);
    }

    private static string DescribeFailure(System.Net.HttpStatusCode status, string body)
    {
        string code = ExtractError(body);
        string suffix = code.Length > 0 ? $" ({code})" : string.Empty;
        return status switch
        {
            System.Net.HttpStatusCode.NotFound => "Комната не найдена или истекла." + suffix,
            System.Net.HttpStatusCode.Forbidden => "Неверный токен хоста." + suffix,
            System.Net.HttpStatusCode.ServiceUnavailable => "Мастер перегружен: лимит комнат." + suffix,
            System.Net.HttpStatusCode.TooManyRequests => "Слишком много запросов к мастеру, подождите." + suffix,
            System.Net.HttpStatusCode.BadRequest => "Мастер отклонил запрос." + suffix,
            _ => $"Мастер вернул ошибку {(int)status}." + suffix,
        };
    }

    private static string ExtractError(string body)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("error", out JsonElement error) ? error.GetString() ?? string.Empty : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static string GetString(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static int GetInt(JsonElement element, string name, int fallback)
        => element.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int parsed) ? parsed : fallback;

    private static ulong GetUlong(JsonElement element, string name)
        => element.TryGetProperty(name, out JsonElement value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetUInt64(out ulong parsed)
                ? parsed
                : 0UL;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(TimeoutSeconds) };
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DarkSpace/0.2");
        return client;
    }
}
