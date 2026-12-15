using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DarkSpace.Servers;

/// <summary>HTTP REST API мастера (ASP.NET Core minimal API, Kestrel).</summary>
public static class MasterApi
{
    /// <summary>Максимальный размер тела JSON-запроса, байт.</summary>
    public const int MaxBodyBytes = 8192;

    private const int CreateLimitPerMinute = 60;
    private const int ReadLimitPerMinute = 600;
    private const int MutateLimitPerMinute = 300;
    private const int DefaultDirectPort = ServerConfig.DefaultDirectPort;
    private const string HostTokenHeader = "X-Host-Token";

    /// <summary>Формирует URL привязки Kestrel для конфигурации.</summary>
    /// <param name="config">Конфигурация.</param>
    /// <returns>URL вида http://host:port.</returns>
    public static string MasterUrl(ServerConfig config)
    {
        var bind = config.Bind.Contains(':', StringComparison.Ordinal) && !config.Bind.StartsWith('[')
            ? $"[{config.Bind}]"
            : config.Bind;
        return $"http://{bind}:{config.MasterPort}";
    }

    /// <summary>Создаёт и настраивает приложение мастера (без запуска).</summary>
    /// <param name="config">Конфигурация.</param>
    /// <param name="registry">Реестр комнат.</param>
    /// <param name="log">Журнал.</param>
    /// <param name="startedAt">Момент старта для uptimeSeconds.</param>
    /// <returns>Готовое к StartAsync приложение.</returns>
    public static WebApplication BuildApp(ServerConfig config, RoomRegistry registry, ServerLog log, DateTimeOffset startedAt)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = Array.Empty<string>(),
            ApplicationName = typeof(MasterApi).Assembly.GetName().Name,
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(MasterUrl(config));
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Limits.MaxRequestBodySize = MaxBodyBytes * 8;
        });

        var app = builder.Build();
        var limiter = new RateLimiter();

        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (BadHttpRequestException ex)
            {
                if (!context.Response.HasStarted)
                {
                    context.Response.Clear();
                    var code = ex.StatusCode == StatusCodes.Status413PayloadTooLarge ? "payload_too_large" : "bad_request";
                    await WriteJsonAsync(context, ex.StatusCode, new { error = code });
                }
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // Клиент отключился — отвечать некому.
            }
            catch (Exception ex)
            {
                log.Error($"master: unhandled error on {context.Request.Method} {context.Request.Path}: {ex.Message}");
                if (!context.Response.HasStarted)
                {
                    context.Response.Clear();
                    await WriteJsonAsync(context, StatusCodes.Status500InternalServerError, new { error = "internal_error" });
                }
            }
        });

        app.UseStatusCodePages(async statusContext =>
        {
            var http = statusContext.HttpContext;
            if (http.Response.HasStarted)
            {
                return;
            }

            var code = http.Response.StatusCode switch
            {
                StatusCodes.Status404NotFound => "not_found",
                StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
                StatusCodes.Status415UnsupportedMediaType => "unsupported_media_type",
                StatusCodes.Status413PayloadTooLarge => "payload_too_large",
                StatusCodes.Status408RequestTimeout => "request_timeout",
                _ => "http_error",
            };
            await WriteJsonAsync(http, http.Response.StatusCode, new { error = code });
        });

        app.MapGet("/healthz", (HttpContext context) =>
        {
            var uptime = Math.Max(0L, (long)(DateTimeOffset.UtcNow - startedAt).TotalSeconds);
            return Json(StatusCodes.Status200OK, new
            {
                ok = true,
                rooms = registry.Count,
                uptimeSeconds = uptime,
            });
        });

        app.MapPost("/v1/rooms", async (HttpContext context) =>
        {
            if (!Allow(limiter, context, "create", CreateLimitPerMinute))
            {
                return Error(StatusCodes.Status429TooManyRequests, "too_many_requests");
            }

            var (document, error) = await ReadJsonObjectAsync(context, requireBody: true);
            if (error != null)
            {
                return error;
            }

            using (document)
            {
                var root = document!.RootElement;
                var request = new CreateRoomRequest
                {
                    HostName = WireJson.GetString(root, "hostName"),
                    RoomName = WireJson.GetString(root, "roomName"),
                    MaxPlayers = WireJson.GetInt(root, "maxPlayers") ?? 4,
                    WorldSeed = WireJson.GetULong(root, "worldSeed") ?? 0,
                    DirectPort = WireJson.GetInt(root, "directPort") ?? DefaultDirectPort,
                    Status = WireJson.GetString(root, "status"),
                };
                var room = registry.Create(request);
                if (room == null)
                {
                    return Error(StatusCodes.Status503ServiceUnavailable, "room_limit_reached");
                }

                log.Info($"master: room {room.Code} created by '{room.HostName}' ('{room.RoomName}', max {room.MaxPlayers})");
                return Json(StatusCodes.Status201Created, new
                {
                    code = room.Code,
                    hostToken = room.HostToken,
                    relayToken = room.RelayToken,
                    relayPort = config.RelayPort,
                    relayHost = ResolvePublicHost(context, config),
                    expiresInSeconds = config.RoomTtlSeconds,
                });
            }
        });

        app.MapPatch("/v1/rooms/{code}", async (string code, HttpContext context) =>
        {
            if (!Allow(limiter, context, "mutate", MutateLimitPerMinute))
            {
                return Error(StatusCodes.Status429TooManyRequests, "too_many_requests");
            }

            var (document, error) = await ReadJsonObjectAsync(context, requireBody: false);
            if (error != null)
            {
                return error;
            }

            using (document)
            {
                var root = document?.RootElement;
                var headerToken = context.Request.Headers[HostTokenHeader].ToString();
                var token = !string.IsNullOrEmpty(headerToken)
                    ? headerToken
                    : document != null ? WireJson.GetString(root!.Value, "hostToken") : null;
                var normalized = RoomRegistry.NormalizeCode(code);
                if (normalized == null)
                {
                    return Error(StatusCodes.Status404NotFound, "room_not_found");
                }

                if (string.IsNullOrEmpty(token))
                {
                    return Error(StatusCodes.Status403Forbidden, "invalid_token");
                }

                int? players = document != null ? WireJson.GetInt(root!.Value, "players") : null;
                var status = document != null ? WireJson.GetString(root!.Value, "status") : null;
                var result = registry.Update(normalized, token, players, status, out var updated);
                return result switch
                {
                    RoomUpdateResult.NotFound => Error(StatusCodes.Status404NotFound, "room_not_found"),
                    RoomUpdateResult.Forbidden => Error(StatusCodes.Status403Forbidden, "invalid_token"),
                    _ => Json(StatusCodes.Status200OK, new
                    {
                        ok = true,
                        code = updated!.Code,
                        expiresInSeconds = config.RoomTtlSeconds,
                    }),
                };
            }
        });

        app.MapDelete("/v1/rooms/{code}", async (string code, HttpContext context) =>
        {
            if (!Allow(limiter, context, "mutate", MutateLimitPerMinute))
            {
                return Error(StatusCodes.Status429TooManyRequests, "too_many_requests");
            }

            var (document, error) = await ReadJsonObjectAsync(context, requireBody: false);
            if (error != null)
            {
                return error;
            }

            using (document)
            {
                var headerToken = context.Request.Headers[HostTokenHeader].ToString();
                var queryToken = context.Request.Query["hostToken"].ToString();
                var bodyToken = document != null ? WireJson.GetString(document.RootElement, "hostToken") : null;
                var token = !string.IsNullOrEmpty(headerToken)
                    ? headerToken
                    : !string.IsNullOrEmpty(queryToken) ? queryToken : bodyToken;
                var normalized = RoomRegistry.NormalizeCode(code);
                if (normalized == null)
                {
                    return Error(StatusCodes.Status404NotFound, "room_not_found");
                }

                if (string.IsNullOrEmpty(token))
                {
                    return Error(StatusCodes.Status403Forbidden, "invalid_token");
                }

                var result = registry.Delete(normalized, token);
                return result switch
                {
                    RoomUpdateResult.NotFound => Error(StatusCodes.Status404NotFound, "room_not_found"),
                    RoomUpdateResult.Forbidden => Error(StatusCodes.Status403Forbidden, "invalid_token"),
                    _ => Json(StatusCodes.Status200OK, new { ok = true }),
                };
            }
        });

        app.MapGet("/v1/rooms", (HttpContext context) =>
        {
            if (!Allow(limiter, context, "read", ReadLimitPerMinute))
            {
                return Error(StatusCodes.Status429TooManyRequests, "too_many_requests");
            }

            var rooms = registry.List();
            var items = new List<object>(rooms.Count);
            foreach (var room in rooms)
            {
                items.Add(new
                {
                    code = room.Code,
                    roomName = room.RoomName,
                    hostName = room.HostName,
                    players = room.Players,
                    maxPlayers = room.MaxPlayers,
                    status = room.Status,
                    worldSeed = room.WorldSeed,
                    createdAt = room.CreatedAt.UtcDateTime.ToString("o"),
                });
            }

            return Json(StatusCodes.Status200OK, new { rooms = items });
        });

        app.MapGet("/v1/rooms/{code}", (string code, HttpContext context) =>
        {
            if (!Allow(limiter, context, "read", ReadLimitPerMinute))
            {
                return Error(StatusCodes.Status429TooManyRequests, "too_many_requests");
            }

            var normalized = RoomRegistry.NormalizeCode(code);
            if (normalized == null)
            {
                return Error(StatusCodes.Status404NotFound, "room_not_found");
            }

            var room = registry.Get(normalized);
            if (room == null)
            {
                return Error(StatusCodes.Status404NotFound, "room_not_found");
            }

            return Json(StatusCodes.Status200OK, new
            {
                code = room.Code,
                roomName = room.RoomName,
                hostName = room.HostName,
                players = room.Players,
                maxPlayers = room.MaxPlayers,
                status = room.Status,
                worldSeed = room.WorldSeed,
                relayHost = ResolvePublicHost(context, config),
                relayPort = config.RelayPort,
            });
        });

        // Fallback намеренно не регистрируется: иначе PUT/DELETE на известный путь получали бы 404
        // вместо 405; неизвестные маршруты и 405 отдаёт UseStatusCodePages выше в JSON-формате.
        return app;
    }

    /// <summary>Итоговый JSON-ответ с кодом состояния.</summary>
    /// <param name="status">HTTP-статус.</param>
    /// <param name="payload">Объект ответа.</param>
    /// <returns>Результат для minimal API.</returns>
    public static IResult Json(int status, object payload)
    {
        return Results.Text(WireJson.SerializeToString(payload), "application/json; charset=utf-8", Encoding.UTF8, status);
    }

    /// <summary>JSON-ошибка вида {"error":"..."}.</summary>
    /// <param name="status">HTTP-статус.</param>
    /// <param name="error">Код ошибки.</param>
    /// <returns>Результат для minimal API.</returns>
    public static IResult Error(int status, string error)
    {
        return Json(status, new { error });
    }

    /// <summary>Публичный хост для relayHost: из --public-host или из Host HTTP-запроса.</summary>
    /// <param name="context">HTTP-контекст.</param>
    /// <param name="config">Конфигурация.</param>
    /// <returns>Хост без порта (если не задан явно).</returns>
    public static string ResolvePublicHost(HttpContext context, ServerConfig config)
    {
        if (!string.IsNullOrEmpty(config.PublicHost))
        {
            return config.PublicHost;
        }

        var host = context.Request.Host.Host;
        if (string.IsNullOrWhiteSpace(host))
        {
            return "127.0.0.1";
        }

        return host;
    }

    private static bool Allow(RateLimiter limiter, HttpContext context, string category, int limitPerMinute)
    {
        var address = context.Connection.RemoteIpAddress;
        var ip = address == null
            ? "unknown"
            : (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
        return limiter.Allow($"{category}:{ip}", limitPerMinute, 60);
    }

    private static async Task WriteJsonAsync(HttpContext context, int status, object payload)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        var bytes = WireJson.Serialize(payload);
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.ContentLength = bytes.Length;
        await context.Response.Body.WriteAsync(bytes, context.RequestAborted);
    }

    private static async Task<(JsonDocument? Document, IResult? Error)> ReadJsonObjectAsync(HttpContext context, bool requireBody)
    {
        if (context.Request.ContentLength is long contentLength && contentLength > MaxBodyBytes)
        {
            return (null, Error(StatusCodes.Status413PayloadTooLarge, "payload_too_large"));
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[1024];
        while (true)
        {
            var read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted);
            if (read <= 0)
            {
                break;
            }

            if (buffer.Length + read > MaxBodyBytes)
            {
                return (null, Error(StatusCodes.Status413PayloadTooLarge, "payload_too_large"));
            }

            buffer.Write(chunk, 0, read);
        }

        if (buffer.Length == 0)
        {
            return requireBody
                ? (null, Error(StatusCodes.Status400BadRequest, "invalid_json"))
                : (null, null);
        }

        try
        {
            var document = JsonDocument.Parse(buffer.ToArray());
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                document.Dispose();
                return (null, Error(StatusCodes.Status400BadRequest, "invalid_json"));
            }

            return (document, null);
        }
        catch (JsonException)
        {
            return (null, Error(StatusCodes.Status400BadRequest, "invalid_json"));
        }
    }
}
