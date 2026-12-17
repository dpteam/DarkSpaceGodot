using System.Buffers.Binary;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;

namespace DarkSpace.Servers;

/// <summary>Встроенный selftest (`--selftest`): реестр, мастер HTTP и релей TCP на loopback.</summary>
public static class SelfTest
{
    private static int _passed;
    private static int _failed;

    /// <summary>Запускает все проверки.</summary>
    /// <param name="log">Журнал (для компонентов под тестом).</param>
    /// <returns>Код выхода: 0 — все проверки прошли, 1 — есть провалы.</returns>
    public static async Task<int> RunAsync(ServerLog log)
    {
        _passed = 0;
        _failed = 0;
        Console.Out.WriteLine("Dark Space Servers — selftest");
        Console.Out.WriteLine($"default ports: master={ServerConfig.DefaultMasterPort} relay={ServerConfig.DefaultRelayPort} direct={ServerConfig.DefaultDirectPort}");
        try
        {
            ConfigTests();
            RegistryTests(log);
            await HttpTestsAsync(log).ConfigureAwait(false);
            await AllModeTestsAsync(log).ConfigureAwait(false);
            await RelayStandaloneTestsAsync(log).ConfigureAwait(false);
            await SeparateMasterTestsAsync(log).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Fail("selftest crashed", ex.ToString());
        }

        Console.Out.WriteLine($"SELFTEST {(_failed == 0 ? "PASSED" : "FAILED")}: {_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void Check(string name, bool condition, string? detail = null)
    {
        if (condition)
        {
            _passed++;
            Console.Out.WriteLine($"  [PASS] {name}");
        }
        else
        {
            Fail(name, detail);
        }
    }

    private static void Fail(string name, string? detail = null)
    {
        _failed++;
        Console.Out.WriteLine($"  [FAIL] {name}{(string.IsNullOrEmpty(detail) ? "" : ": " + detail)}");
    }

    private static void Section(string title)
    {
        Console.Out.WriteLine($"== {title} ==");
    }

    private static void ConfigTests()
    {
        Section("Config");
        var defaults = ServerConfig.Parse(Array.Empty<string>(), _ => null);
        Check("defaults: mode=all, ports 27500/27501, direct 27502",
            defaults.ConfigError == null && defaults.Mode == ServerMode.All && defaults.MasterPort == 27500 &&
            defaults.RelayPort == 27501 && ServerConfig.DefaultDirectPort == 27502,
            $"mode={defaults.Mode} master={defaults.MasterPort} relay={defaults.RelayPort}");
        Check("defaults: ttl=30, maxRooms=128, maxClients=4, bind=0.0.0.0",
            defaults.RoomTtlSeconds == 30 && defaults.MaxRooms == 128 && defaults.MaxClientsPerRoom == 4 && defaults.Bind == "0.0.0.0");

        var env = new Dictionary<string, string?>
        {
            [ServerConfig.EnvMasterPort] = "29100",
            [ServerConfig.EnvRelayPort] = "29101",
            [ServerConfig.EnvPublicHost] = "play.example.com/",
        };
        var fromEnv = ServerConfig.Parse(Array.Empty<string>(), name => env.TryGetValue(name, out var v) ? v : null);
        Check("env overrides ports/public host",
            fromEnv.ConfigError == null && fromEnv.MasterPort == 29100 && fromEnv.RelayPort == 29101 && fromEnv.PublicHost == "play.example.com",
            fromEnv.ConfigError);

        var cli = ServerConfig.Parse(new[] { "--mode", "relay", "--master-port=29200", "--relay-port", "29201", "--verbose", "--max-clients-per-room", "6" }, name => env.TryGetValue(name, out var v) ? v : null);
        Check("cli overrides env and mode",
            cli.ConfigError == null && cli.Mode == ServerMode.Relay && cli.MasterPort == 29200 && cli.RelayPort == 29201 &&
            cli.Verbose && cli.MaxClientsPerRoom == 6,
            cli.ConfigError);

        var bad = ServerConfig.Parse(new[] { "--relay-port", "99999" }, _ => null);
        Check("invalid cli value -> ConfigError", bad.ConfigError != null);

        var help = ServerConfig.Parse(new[] { "--help" }, _ => null);
        Check("--help sets ShowHelp", help.ShowHelp);
    }

    private static void RegistryTests(ServerLog log)
    {
        Section("RoomRegistry");
        Check("code alphabet: 32 chars, no I/O/0/1",
            RoomRegistry.CodeAlphabet.Length == 32 && !"IO01".Any(c => RoomRegistry.CodeAlphabet.Contains(c)));
        Check("normalize code: case/dashes, rejects invalid",
            RoomRegistry.NormalizeCode("k7m2-q9") == "K7M2Q9" && RoomRegistry.NormalizeCode("ab") == null &&
            RoomRegistry.NormalizeCode("ABC10O") == null && RoomRegistry.NormalizeCode(null) == null);
        Check("normalize code: russian layout maps to QWERTY",
            RoomRegistry.NormalizeCode("аусчо7") == "FECXJ7" && RoomRegistry.NormalizeCode("АУСЧО7") == "FECXJ7");
        Check("sanitize: trim/control/whitespace",
            RoomRegistry.SanitizeText("  Bob\u0007  the\tHost \n", 24, "Host") == "Bob the Host");
        Check("sanitize: fallback on empty/control-only",
            RoomRegistry.SanitizeText("\u0000\u0001  ", 24, "Host") == "Host" && RoomRegistry.SanitizeText(null, 24, "Room") == "Room");
        Check("sanitize: caps length", RoomRegistry.SanitizeText(new string('A', 100), 24, "Host").Length == 24);
        var emojiCut = RoomRegistry.SanitizeText("12345678901234567890123😀", 24, "X");
        Check("sanitize: does not split surrogate pair",
            emojiCut.Length <= 24 && !char.IsHighSurrogate(emojiCut[^1]),
            $"len={emojiCut.Length}");

        long now = 1_000_000;
        var config = new ServerConfig { RoomTtlSeconds = 30, MaxRooms = 3 };
        using var registry = new RoomRegistry(config, log, () => now);
        var removedEvents = new List<(string Code, string Reason)>();
        registry.RoomRemoved += (code, reason) =>
        {
            lock (removedEvents)
            {
                removedEvents.Add((code, reason));
            }
        };

        var room = registry.Create(new CreateRoomRequest
        {
            HostName = "  Alice\u0007 ",
            RoomName = "  Evening\tRun  ",
            MaxPlayers = 99,
            WorldSeed = ulong.MaxValue,
            DirectPort = 99999,
            Status = "weird",
        });
        Check("create: room with unique code", room != null && room.Code.Length == 6 && room.Code.All(c => RoomRegistry.CodeAlphabet.Contains(c)), room?.Code);
        Check("create: tokens 32 lowercase hex and distinct",
            room != null && IsHex32(room.HostToken) && IsHex32(room.RelayToken) && room.HostToken != room.RelayToken);
        Check("create: sanitizes strings and clamps fields",
            room != null && room.HostName == "Alice" && room.RoomName == "Evening Run" && room.MaxPlayers == 4 &&
            room.Players == 1 && room.Status == "lobby" && room.WorldSeed == ulong.MaxValue &&
            room.DirectPort == ServerConfig.DefaultDirectPort,
            room == null ? "null" : $"{room.HostName}|{room.RoomName}|{room.MaxPlayers}|{room.Status}|{room.DirectPort}");
        Check("create: TTL = now + 30s", room != null && room.ExpiresAtMs == now + 30_000);

        var low = registry.Create(new CreateRoomRequest { MaxPlayers = 1, HostName = "", RoomName = "" });
        Check("create: maxPlayers clamp low -> 2, defaults names",
            low != null && low.MaxPlayers == 2 && low.HostName == RoomRegistry.DefaultHostName && low.RoomName == RoomRegistry.DefaultRoomName);
        var mid = registry.Create(new CreateRoomRequest { MaxPlayers = 2 });
        Check("create: maxPlayers 2 preserved", mid != null && mid.MaxPlayers == 2);
        Check("create: room limit -> null", registry.Create(new CreateRoomRequest()) == null);
        Check("count respects limit", registry.Count == 3, registry.Count.ToString());

        var update = registry.Update(room!.Code, "wrong", 2, "playing", out _);
        Check("update: wrong token -> Forbidden", update == RoomUpdateResult.Forbidden);
        now += 10_000;
        update = registry.Update(room.Code, room.HostToken, 99, "playing", out var updated);
        Check("update: heartbeat clamps players, sets status, extends TTL",
            update == RoomUpdateResult.Ok && updated != null && updated.Players == 4 && updated.Status == "playing" &&
            updated.ExpiresAtMs == now + 30_000,
            updated == null ? "null" : $"players={updated.Players} status={updated.Status} exp={updated.ExpiresAtMs}");
        update = registry.Update(room.Code, room.HostToken, null, "garbage", out var kept);
        Check("update: unknown status keeps previous", update == RoomUpdateResult.Ok && kept != null && kept.Status == "playing" && kept.Players == 4);

        Check("validateRelay: valid relay token -> Ok", registry.ValidateRelay(room.Code, room.RelayToken) == RelayAuthResult.Ok);
        Check("validateRelay: host token -> InvalidToken", registry.ValidateRelay(room.Code, room.HostToken) == RelayAuthResult.InvalidToken);
        Check("validateRelay: unknown room -> NotFound", registry.ValidateRelay("ZZZZZZ", room.RelayToken) == RelayAuthResult.NotFound);
        Check("get: unknown -> null", registry.Get("ZZZZZZ") == null);

        // Уникальность кодов на выборке (отдельный реестр, чтобы не упираться в лимит комнат).
        using var uniqueRegistry = new RoomRegistry(new ServerConfig { RoomTtlSeconds = 30, MaxRooms = 2 }, log, () => now);
        var seen = new HashSet<string>();
        var uniqueOk = true;
        for (var i = 0; i < 12; i++)
        {
            var temp = uniqueRegistry.Create(new CreateRoomRequest());
            if (temp == null || !seen.Add(temp.Code))
            {
                uniqueOk = false;
                break;
            }

            if (uniqueRegistry.Delete(temp.Code, temp.HostToken) != RoomUpdateResult.Ok)
            {
                uniqueOk = false;
                break;
            }
        }

        Check("create: codes unique across create/delete cycles", uniqueOk);

        var deleteWrong = registry.Delete(room.Code, "nope");
        Check("delete: wrong token -> Forbidden", deleteWrong == RoomUpdateResult.Forbidden);
        var deleteOk = registry.Delete(room.Code, room.HostToken);
        Check("delete: correct token -> Ok and gone", deleteOk == RoomUpdateResult.Ok && registry.Get(room.Code) == null);
        var deleteAgain = registry.Delete(room.Code, room.HostToken);
        Check("delete: second time -> NotFound", deleteAgain == RoomUpdateResult.NotFound);

        // TTL и событие удаления (большой TTL, чтобы фоновый таймер не вмешивался).
        using var ttlRegistry = new RoomRegistry(new ServerConfig { RoomTtlSeconds = 3600, MaxRooms = 8 }, log, () => now);
        var ttlEvents = new List<(string Code, string Reason)>();
        ttlRegistry.RoomRemoved += (code, reason) =>
        {
            lock (ttlEvents)
            {
                ttlEvents.Add((code, reason));
            }
        };
        var expiring = ttlRegistry.Create(new CreateRoomRequest { HostName = "Ttl" })!;
        now += 3_599_999;
        Check("ttl: room alive 1 ms before TTL expiry", ttlRegistry.Get(expiring.Code) != null);
        now += 1;
        var expiredGet = ttlRegistry.Get(expiring.Code);
        Check("ttl: expired room removed on access at TTL", expiredGet == null);
        Check("ttl: validateRelay/update on expired -> NotFound",
            ttlRegistry.ValidateRelay(expiring.Code, expiring.RelayToken) == RelayAuthResult.NotFound &&
            ttlRegistry.Update(expiring.Code, expiring.HostToken, 2, null, out _) == RoomUpdateResult.NotFound);

        var explicitRoom = ttlRegistry.Create(new CreateRoomRequest { HostName = "Evt" })!;
        now += 3_600_001;
        ttlRegistry.PruneExpired();
        var deadline = Environment.TickCount64 + 300;
        while (Environment.TickCount64 < deadline)
        {
            lock (ttlEvents)
            {
                if (ttlEvents.Any(e => e.Code == expiring.Code && e.Reason == "expired") && ttlEvents.Any(e => e.Code == explicitRoom.Code && e.Reason == "expired"))
                {
                    break;
                }
            }

            Thread.Sleep(10);
        }

        lock (ttlEvents)
        {
            Check("ttl: RoomRemoved(expired) fired for both rooms",
                ttlEvents.Any(e => e.Code == expiring.Code && e.Reason == "expired") &&
                ttlEvents.Any(e => e.Code == explicitRoom.Code && e.Reason == "expired"),
                string.Join(",", ttlEvents));
        }

        var deleteEventRoom = ttlRegistry.Create(new CreateRoomRequest { HostName = "Del" })!;
        ttlRegistry.Delete(deleteEventRoom.Code, deleteEventRoom.HostToken);
        lock (ttlEvents)
        {
            Check("delete: RoomRemoved(room_closed) fired", ttlEvents.Any(e => e.Code == deleteEventRoom.Code && e.Reason == "room_closed"));
        }

        var limiter = new RateLimiter();
        Check("rate limiter: allows up to limit then denies",
            limiter.Allow("k", 2, 60) && limiter.Allow("k", 2, 60) && !limiter.Allow("k", 2, 60));
    }

    private static async Task HttpTestsAsync(ServerLog log)
    {
        Section("Master HTTP API (TTL 1s)");
        var masterPort = GetFreePort();
        var config = new ServerConfig
        {
            Mode = ServerMode.Master,
            Bind = "127.0.0.1",
            MasterPort = masterPort,
            RelayPort = ServerConfig.DefaultRelayPort,
            RoomTtlSeconds = 1,
            MaxRooms = 128,
        };
        using var registry = new RoomRegistry(config, log);
        var app = MasterApi.BuildApp(config, registry, log, DateTimeOffset.UtcNow);
        await app.StartAsync().ConfigureAwait(false);
        using var http = CreateHttpClient(masterPort);
        await WaitForHealthAsync(http, log).ConfigureAwait(false);
        try
        {
            using (var health = await SendAsync(http, HttpMethod.Get, "/healthz").ConfigureAwait(false))
            {
                Check("GET /healthz -> 200 {ok,rooms,uptimeSeconds}",
                    health.Status == 200 && health.Str("ok") == null && health.Has("ok") && health.Root.GetProperty("ok").ValueKind == JsonValueKind.True &&
                    health.Int("rooms") == 0 && health.Has("uptimeSeconds"),
                    health.Body);
            }

            using (var invalid = await SendAsync(http, HttpMethod.Post, "/v1/rooms", "{bad").ConfigureAwait(false))
            {
                Check("POST invalid JSON -> 400 invalid_json", invalid.Status == 400 && invalid.Str("error") == "invalid_json", invalid.Body);
            }

            using (var arrayBody = await SendAsync(http, HttpMethod.Post, "/v1/rooms", "[]").ConfigureAwait(false))
            {
                Check("POST non-object JSON -> 400 invalid_json", arrayBody.Status == 400 && arrayBody.Str("error") == "invalid_json", arrayBody.Body);
            }

            string code;
            string hostToken;
            string relayToken;
            using (var created = await PostJsonAsync(http, "/v1/rooms", new
            {
                hostName = "Alice",
                roomName = "Evening Run",
                maxPlayers = 4,
                worldSeed = 42UL,
                directPort = ServerConfig.DefaultDirectPort,
                status = "lobby",
            }).ConfigureAwait(false))
            {
                code = created.Str("code") ?? "";
                hostToken = created.Str("hostToken") ?? "";
                relayToken = created.Str("relayToken") ?? "";
                Check("POST /v1/rooms -> 201 with code/tokens/relay/ttl",
                    created.Status == 201 && code.Length == 6 && code.All(c => RoomRegistry.CodeAlphabet.Contains(c)) &&
                    IsHex32(hostToken) && IsHex32(relayToken) && hostToken != relayToken &&
                    created.Int("relayPort") == 27501 && created.Str("relayHost") == "127.0.0.1" && created.Int("expiresInSeconds") == 1,
                    created.Body);
            }

            using (var got = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{code}").ConfigureAwait(false))
            {
                Check("GET /v1/rooms/{code} -> 200 with contract fields, no tokens",
                    got.Status == 200 && got.Str("code") == code && got.Str("roomName") == "Evening Run" &&
                    got.Str("hostName") == "Alice" && got.Int("players") == 1 && got.Int("maxPlayers") == 4 &&
                    got.Str("status") == "lobby" && got.Has("worldSeed") && got.Root.GetProperty("worldSeed").GetUInt64() == 42UL &&
                    got.Str("relayHost") == "127.0.0.1" && got.Int("relayPort") == 27501 &&
                    !got.Body.Contains("hostToken", StringComparison.Ordinal) && !got.Body.Contains("relayToken", StringComparison.Ordinal) &&
                    !got.Body.Contains(hostToken, StringComparison.Ordinal) && !got.Body.Contains(relayToken, StringComparison.Ordinal),
                    got.Body);
            }

            using (var lower = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{code[..3].ToLowerInvariant()}-{code[3..].ToLowerInvariant()}").ConfigureAwait(false))
            {
                Check("GET room resolves lowercase dashed invite code", lower.Status == 200 && lower.Str("code") == code, lower.Body);
            }

            using (var missing = await SendAsync(http, HttpMethod.Get, "/v1/rooms/ZZZZZZ").ConfigureAwait(false))
            {
                Check("GET unknown room -> 404 room_not_found", missing.Status == 404 && missing.Str("error") == "room_not_found", missing.Body);
            }

            using (var badCode = await SendAsync(http, HttpMethod.Get, "/v1/rooms/abc").ConfigureAwait(false))
            {
                Check("GET invalid code -> 404 room_not_found", badCode.Status == 404 && badCode.Str("error") == "room_not_found", badCode.Body);
            }

            // Клампинг и санитизация на создании.
            using (var clampLow = await PostJsonAsync(http, "/v1/rooms", new { hostName = "Low", roomName = "LowRoom", maxPlayers = 1 }).ConfigureAwait(false))
            {
                var lowCode = clampLow.Str("code") ?? "";
                using var lowGet = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{lowCode}").ConfigureAwait(false);
                Check("POST maxPlayers=1 clamped to 2", clampLow.Status == 201 && lowGet.Int("maxPlayers") == 2, lowGet.Body);
            }

            string bigCode;
            using (var clampHigh = await PostJsonAsync(http, "/v1/rooms", new
            {
                hostName = "  Bob\u0007\n",
                roomName = new string('R', 50) + "\u0001\t",
                maxPlayers = 99,
                worldSeed = ulong.MaxValue,
                directPort = 99999,
                status = "weird",
            }).ConfigureAwait(false))
            {
                bigCode = clampHigh.Str("code") ?? "";
                Check("POST maxPlayers=99 clamped to 4, ttl/expires", clampHigh.Status == 201 && clampHigh.Int("expiresInSeconds") == 1, clampHigh.Body);
            }

            using (var bigGet = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{bigCode}").ConfigureAwait(false))
            {
                var roomName = bigGet.Str("roomName") ?? "";
                Check("POST sanitizes strings/caps worldSeed/clamps maxPlayers/directPort/status",
                    bigGet.Int("maxPlayers") == 4 && bigGet.Str("hostName") == "Bob" && roomName.Length == 32 &&
                    roomName == new string('R', 32) && bigGet.Root.GetProperty("worldSeed").GetUInt64() == ulong.MaxValue &&
                    bigGet.Str("status") == "lobby",
                    bigGet.Body);
            }

            using (var second = await PostJsonAsync(http, "/v1/rooms", new { hostName = "Second", roomName = "Second" }).ConfigureAwait(false))
            {
                Check("POST second room -> different unique code", second.Status == 201 && second.Str("code") != code && second.Str("code") != bigCode);
            }

            using (var list = await SendAsync(http, HttpMethod.Get, "/v1/rooms").ConfigureAwait(false))
            {
                var found = false;
                var fieldsOk = false;
                if (list.Status == 200 && list.Json != null && list.Root.TryGetProperty("rooms", out var rooms) && rooms.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in rooms.EnumerateArray())
                    {
                        if (WireJson.GetString(item, "code") == code)
                        {
                            found = true;
                            fieldsOk = WireJson.GetString(item, "roomName") == "Evening Run" && WireJson.GetString(item, "hostName") == "Alice" &&
                                WireJson.GetInt(item, "players") == 1 && WireJson.GetInt(item, "maxPlayers") == 4 &&
                                WireJson.GetString(item, "status") == "lobby" && item.TryGetProperty("createdAt", out _) &&
                                item.TryGetProperty("worldSeed", out _);
                        }
                    }
                }

                Check("GET /v1/rooms -> active rooms with fields, no tokens",
                    found && fieldsOk && !list.Body.Contains("hostToken", StringComparison.Ordinal) &&
                    !list.Body.Contains("relayToken", StringComparison.Ordinal) && !list.Body.Contains(hostToken, StringComparison.Ordinal),
                    list.Body);
            }

            // PATCH / heartbeat.
            using (var noToken = await SendAsync(http, HttpMethod.Patch, $"/v1/rooms/{code}", "{\"players\":2}").ConfigureAwait(false))
            {
                Check("PATCH without token -> 403 invalid_token", noToken.Status == 403 && noToken.Str("error") == "invalid_token", noToken.Body);
            }

            using (var wrongToken = await SendAsync(http, HttpMethod.Patch, $"/v1/rooms/{code}", WireJson.SerializeToString(new { hostToken = "deadbeef", players = 2 })).ConfigureAwait(false))
            {
                Check("PATCH wrong token -> 403 invalid_token", wrongToken.Status == 403 && wrongToken.Str("error") == "invalid_token", wrongToken.Body);
            }

            using (var unknownPatch = await SendAsync(http, HttpMethod.Patch, "/v1/rooms/ZZZZZZ", WireJson.SerializeToString(new { hostToken = hostToken, players = 2 })).ConfigureAwait(false))
            {
                Check("PATCH unknown room -> 404 room_not_found", unknownPatch.Status == 404 && unknownPatch.Str("error") == "room_not_found", unknownPatch.Body);
            }

            using (var patchOk = await SendAsync(http, HttpMethod.Patch, $"/v1/rooms/{code}", WireJson.SerializeToString(new { hostToken, players = 3, status = "playing" })).ConfigureAwait(false))
            {
                Check("PATCH valid body token -> 200 {ok,code,expiresInSeconds}",
                    patchOk.Status == 200 && patchOk.Root.GetProperty("ok").ValueKind == JsonValueKind.True &&
                    patchOk.Str("code") == code && patchOk.Int("expiresInSeconds") == 1,
                    patchOk.Body);
            }

            using (var afterPatch = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{code}").ConfigureAwait(false))
            {
                Check("PATCH updates players/status", afterPatch.Int("players") == 3 && afterPatch.Str("status") == "playing", afterPatch.Body);
            }

            using (var patchHeader = await SendAsync(http, HttpMethod.Patch, $"/v1/rooms/{code}", WireJson.SerializeToString(new { players = 99, status = "lobby" }), hostToken).ConfigureAwait(false))
            {
                using var afterHeader = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{code}").ConfigureAwait(false);
                Check("PATCH via X-Host-Token header works, players clamped to maxPlayers",
                    patchHeader.Status == 200 && afterHeader.Int("players") == 4 && afterHeader.Str("status") == "lobby",
                    patchHeader.Body + " / " + afterHeader.Body);
            }

            // DELETE.
            using (var delNoToken = await SendAsync(http, HttpMethod.Delete, $"/v1/rooms/{code}").ConfigureAwait(false))
            {
                Check("DELETE without token -> 403", delNoToken.Status == 403 && delNoToken.Str("error") == "invalid_token", delNoToken.Body);
            }

            using (var delWrong = await SendAsync(http, HttpMethod.Delete, $"/v1/rooms/{code}", hostToken: "nope").ConfigureAwait(false))
            {
                Check("DELETE wrong token -> 403", delWrong.Status == 403 && delWrong.Str("error") == "invalid_token", delWrong.Body);
            }

            using (var delOk = await SendAsync(http, HttpMethod.Delete, $"/v1/rooms/{code}", hostToken: hostToken).ConfigureAwait(false))
            {
                Check("DELETE via X-Host-Token -> 200 {ok:true}", delOk.Status == 200 && delOk.Root.GetProperty("ok").ValueKind == JsonValueKind.True, delOk.Body);
            }

            using (var gone = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{code}").ConfigureAwait(false))
            {
                Check("GET deleted room -> 404 room_not_found", gone.Status == 404 && gone.Str("error") == "room_not_found", gone.Body);
            }

            using (var delAgain = await SendAsync(http, HttpMethod.Delete, $"/v1/rooms/{code}", hostToken: hostToken).ConfigureAwait(false))
            {
                Check("DELETE deleted room -> 404 room_not_found", delAgain.Status == 404 && delAgain.Str("error") == "room_not_found", delAgain.Body);
            }

            using (var q1 = await PostJsonAsync(http, "/v1/rooms", new { hostName = "Q1" }).ConfigureAwait(false))
            {
                var del = await SendAsync(http, HttpMethod.Delete, $"/v1/rooms/{q1.Str("code")}?hostToken={q1.Str("hostToken")}").ConfigureAwait(false);
                Check("DELETE via ?hostToken query -> 200", del.Status == 200, del.Body);
            }

            using (var b1 = await PostJsonAsync(http, "/v1/rooms", new { hostName = "B1" }).ConfigureAwait(false))
            {
                var del = await SendAsync(http, HttpMethod.Delete, $"/v1/rooms/{b1.Str("code")}", WireJson.SerializeToString(new { hostToken = b1.Str("hostToken") })).ConfigureAwait(false);
                Check("DELETE via JSON body hostToken -> 200", del.Status == 200, del.Body);
            }

            // TTL: heartbeat продлевает жизнь, затем комната истекает.
            using (var ttlRoom = await PostJsonAsync(http, "/v1/rooms", new { hostName = "Ttl", roomName = "TtlRoom" }).ConfigureAwait(false))
            {
                var ttlCode = ttlRoom.Str("code") ?? "";
                var ttlHostToken = ttlRoom.Str("hostToken") ?? "";
                await Task.Delay(600).ConfigureAwait(false);
                using (var hb = await SendAsync(http, HttpMethod.Patch, $"/v1/rooms/{ttlCode}", WireJson.SerializeToString(new { hostToken = ttlHostToken })).ConfigureAwait(false))
                {
                    Check("heartbeat room is created", hb.Status == 200, hb.Body);
                }

                await Task.Delay(700).ConfigureAwait(false);
                using (var alive = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{ttlCode}").ConfigureAwait(false))
                {
                    Check("TTL: heartbeat keeps room alive past original 1s", alive.Status == 200, alive.Body);
                }

                await Task.Delay(1400).ConfigureAwait(false);
                using (var expired = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{ttlCode}").ConfigureAwait(false))
                {
                    Check("TTL: room expires after 1s without heartbeat -> 404 room_not_found",
                        expired.Status == 404 && expired.Str("error") == "room_not_found", expired.Body);
                }

                using (var listAfter = await SendAsync(http, HttpMethod.Get, "/v1/rooms").ConfigureAwait(false))
                {
                    Check("TTL: expired room absent from GET /v1/rooms",
                        listAfter.Status == 200 && !listAfter.Body.Contains(ttlCode, StringComparison.Ordinal), listAfter.Body);
                }
            }

            using (var put = await SendAsync(http, HttpMethod.Put, "/v1/rooms", "{}").ConfigureAwait(false))
            {
                Check("PUT /v1/rooms -> 405 method_not_allowed JSON", put.Status == 405 && put.Str("error") == "method_not_allowed", put.Body);
            }

            using (var unknown = await SendAsync(http, HttpMethod.Get, "/v1/nope").ConfigureAwait(false))
            {
                Check("unknown route -> 404 not_found JSON", unknown.Status == 404 && unknown.Str("error") == "not_found", unknown.Body);
            }
        }
        finally
        {
            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static async Task AllModeTestsAsync(ServerLog log)
    {
        Section("All mode: master + relay with shared registry");
        var masterPort = GetFreePort();
        var relayPort = GetFreePort();
        var config = new ServerConfig
        {
            Mode = ServerMode.All,
            Bind = "127.0.0.1",
            MasterPort = masterPort,
            RelayPort = relayPort,
            RoomTtlSeconds = 30,
            MaxRooms = 128,
            MaxClientsPerRoom = 4,
            HandshakeTimeoutSeconds = 2,
        };
        using var registry = new RoomRegistry(config, log);
        var relay = new RelayServer(config, log, registry);
        relay.Start();
        Check("relay listens on configured port", relay.IsStarted && relay.Port == relayPort, relay.Port.ToString());
        var app = MasterApi.BuildApp(config, registry, log, DateTimeOffset.UtcNow);
        await app.StartAsync().ConfigureAwait(false);
        using var http = CreateHttpClient(masterPort);
        await WaitForHealthAsync(http, log).ConfigureAwait(false);
        try
        {
            string code;
            string hostToken;
            string relayToken;
            using (var created = await PostJsonAsync(http, "/v1/rooms", new
            {
                hostName = "Alice",
                roomName = "Evening Run",
                maxPlayers = 4,
                worldSeed = 42UL,
                directPort = ServerConfig.DefaultDirectPort,
                status = "lobby",
            }).ConfigureAwait(false))
            {
                code = created.Str("code") ?? "";
                hostToken = created.Str("hostToken") ?? "";
                relayToken = created.Str("relayToken") ?? "";
                Check("create via master -> relayHost/relayPort point to relay",
                    created.Status == 201 && created.Str("relayHost") == "127.0.0.1" && created.Int("relayPort") == relayPort &&
                    created.Int("expiresInSeconds") == 30,
                    created.Body);
            }

            using (var health = await SendAsync(http, HttpMethod.Get, "/healthz").ConfigureAwait(false))
            {
                Check("healthz reports 1 active room", health.Status == 200 && health.Int("rooms") == 1, health.Body);
            }

            // Негативные регистрации хоста.
            await using (var badCodeClient = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(badCodeClient, new { type = "relay_register", room = "bad!", token = relayToken }).ConfigureAwait(false);
                using var msg = await badCodeClient.ReadMessageAsync().ConfigureAwait(false);
                Check("relay_register invalid code -> relay_error invalid_room", msg.Type == "relay_error" && msg.GetString("message") == "invalid_room", msg.Describe());
                using var closed = await badCodeClient.ReadMessageAsync().ConfigureAwait(false);
                Check("relay_error closes connection", closed.Outcome == ReadOutcome.Closed, closed.Describe());
            }

            await using (var wrongTokenClient = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(wrongTokenClient, new { type = "relay_register", room = code, token = hostToken }).ConfigureAwait(false);
                using var msg = await wrongTokenClient.ReadMessageAsync().ConfigureAwait(false);
                Check("relay_register wrong token (hostToken) -> relay_error invalid_token", msg.Type == "relay_error" && msg.GetString("message") == "invalid_token", msg.Describe());
            }

            await using (var unknownRoomClient = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(unknownRoomClient, new { type = "relay_register", room = "ZZZZZZ", token = relayToken }).ConfigureAwait(false);
                using var msg = await unknownRoomClient.ReadMessageAsync().ConfigureAwait(false);
                Check("relay_register unknown room -> relay_error room_not_found", msg.Type == "relay_error" && msg.GetString("message") == "room_not_found", msg.Describe());
            }

            await using (var rogueFirst = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(rogueFirst, new { type = "hello" }).ConfigureAwait(false);
                using var msg = await rogueFirst.ReadMessageAsync().ConfigureAwait(false);
                Check("unexpected first frame -> relay_error expected_register_or_join", msg.Type == "relay_error" && msg.GetString("message") == "expected_register_or_join", msg.Describe());
                using var closed = await rogueFirst.ReadMessageAsync().ConfigureAwait(false);
                Check("unexpected first frame closes connection", closed.Outcome == ReadOutcome.Closed, closed.Describe());
            }

            await using (var malformedFirst = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await malformedFirst.SendRawAsync(Encoding.UTF8.GetBytes("{not json")).ConfigureAwait(false);
                using var msg = await malformedFirst.ReadMessageAsync().ConfigureAwait(false);
                Check("malformed handshake JSON -> relay_error invalid_json", msg.Type == "relay_error" && msg.GetString("message") == "invalid_json", msg.Describe());
            }

            await using (var oversizeHandshake = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await oversizeHandshake.SendOversizeHeaderAsync().ConfigureAwait(false);
                using var msg = await oversizeHandshake.ReadMessageAsync().ConfigureAwait(false);
                Check("oversize handshake -> relay_error frame_too_large", msg.Type == "relay_error" && msg.GetString("message") == "frame_too_large", msg.Describe());
                using var closed = await oversizeHandshake.ReadMessageAsync().ConfigureAwait(false);
                Check("oversize handshake closes connection", closed.Outcome == ReadOutcome.Closed, closed.Describe());
            }

            // Валидный хост.
            await using var host = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(host, new { type = "relay_register", room = code.ToLowerInvariant(), token = relayToken }).ConfigureAwait(false);
            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("host relay_register -> relay_registered (code normalized)", msg.Type == "relay_registered" && msg.GetString("room") == code, msg.Describe());
            }

            await using (var duplicateHost = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(duplicateHost, new { type = "relay_register", room = code, token = relayToken }).ConfigureAwait(false);
                using var msg = await duplicateHost.ReadMessageAsync().ConfigureAwait(false);
                Check("second host for same room -> relay_error room_already_registered", msg.Type == "relay_error" && msg.GetString("message") == "room_already_registered", msg.Describe());
            }

            // Клиент 1 (Bob) и клиент 2 (Carol).
            await using var client1 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(client1, new { type = "relay_join", room = code, name = "Bob" }).ConfigureAwait(false);
            using (var msg = await client1.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("client1 relay_join -> relay_joined connId=1 room", msg.Type == "relay_joined" && msg.GetInt("connId") == 1 && msg.GetString("room") == code, msg.Describe());
            }

            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("host notified relay_peer joined Bob connId=1", msg.Type == "relay_peer" && msg.GetInt("connId") == 1 && msg.GetString("event") == "joined" && msg.GetString("name") == "Bob", msg.Describe());
            }

            await using var client2 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(client2, new { type = "relay_join", room = code, name = "Carol" }).ConfigureAwait(false);
            using (var msg = await client2.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("client2 relay_join -> relay_joined connId=2", msg.Type == "relay_joined" && msg.GetInt("connId") == 2, msg.Describe());
            }

            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("host notified relay_peer joined Carol connId=2", msg.Type == "relay_peer" && msg.GetInt("connId") == 2 && msg.GetString("event") == "joined" && msg.GetString("name") == "Carol", msg.Describe());
            }

            // Клиент → хост (сырой JSON, включая не-ASCII).
            const string clientFrame1 = "{\"type\":\"cmd\",\"seq\":1,\"text\":\"привет\"}";
            await client1.SendRawAsync(Encoding.UTF8.GetBytes(clientFrame1)).ConfigureAwait(false);
            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("client1 frame -> host relay_from_client connId=1 data==raw",
                    msg.Type == "relay_from_client" && msg.GetInt("connId") == 1 && msg.GetString("data") == clientFrame1, msg.Describe());
            }

            const string clientFrame2 = "{\"type\":\"cmd\",\"seq\":2}";
            await client2.SendRawAsync(Encoding.UTF8.GetBytes(clientFrame2)).ConfigureAwait(false);
            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("client2 frame -> host relay_from_client connId=2 data==raw",
                    msg.Type == "relay_from_client" && msg.GetInt("connId") == 2 && msg.GetString("data") == clientFrame2, msg.Describe());
            }

            // Хост → клиент 1 точечно.
            const string snap1 = "{\"type\":\"snap\",\"tick\":60}";
            await SendJsonAsync(host, new { type = "relay_to_client", connId = 1, data = snap1 }).ConfigureAwait(false);
            using (var msg = await client1.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("relay_to_client -> targeted client gets raw data frame",
                    msg.Outcome == ReadOutcome.Frame && msg.RawText == snap1, msg.Describe());
            }

            using (var msg = await client2.ReadMessageAsync(250).ConfigureAwait(false))
            {
                Check("relay_to_client not delivered to other clients", msg.Outcome == ReadOutcome.Timeout, msg.Describe());
            }

            // Broadcast обоим.
            const string bcast1 = "{\"type\":\"snap\",\"tick\":61}";
            await SendJsonAsync(host, new { type = "relay_broadcast", data = bcast1 }).ConfigureAwait(false);
            using (var m1 = await client1.ReadMessageAsync().ConfigureAwait(false))
            using (var m2 = await client2.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("relay_broadcast -> both clients get raw data frame",
                    m1.RawText == bcast1 && m2.RawText == bcast1, m1.Describe() + " | " + m2.Describe());
            }

            // Неизвестный connId игнорируется, сервер продолжает работать.
            await SendJsonAsync(host, new { type = "relay_to_client", connId = 99, data = "{\"x\":1}" }).ConfigureAwait(false);
            const string bcast2 = "{\"type\":\"snap\",\"tick\":62}";
            await SendJsonAsync(host, new { type = "relay_broadcast", data = bcast2 }).ConfigureAwait(false);
            using (var m1 = await client1.ReadMessageAsync().ConfigureAwait(false))
            using (var m2 = await client2.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("unknown target connId ignored; next broadcast still works",
                    m1.RawText == bcast2 && m2.RawText == bcast2, m1.Describe() + " | " + m2.Describe());
            }

            // Уход клиента 2.
            await client2.DisposeAsync().ConfigureAwait(false);
            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("client disconnect -> host relay_peer left Carol connId=2",
                    msg.Type == "relay_peer" && msg.GetInt("connId") == 2 && msg.GetString("event") == "left" && msg.GetString("name") == "Carol", msg.Describe());
            }

            // Клиент 3 получает connId=3 (id не переиспользуются).
            await using var client3 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(client3, new { type = "relay_join", room = code, name = "Dave" }).ConfigureAwait(false);
            using (var msg = await client3.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("next client gets connId=3 (monotonic, no reuse)", msg.Type == "relay_joined" && msg.GetInt("connId") == 3, msg.Describe());
            }

            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("host notified Dave joined connId=3", msg.Type == "relay_peer" && msg.GetInt("connId") == 3 && msg.GetString("event") == "joined", msg.Describe());
            }

            // Лимит клиентов на комнату (4): заполняем client4(4), client5(5), затем отказ.
            await using var client4 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(client4, new { type = "relay_join", room = code, name = "Eve" }).ConfigureAwait(false);
            using (var msg = await client4.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("client4 join -> connId=4", msg.Type == "relay_joined" && msg.GetInt("connId") == 4, msg.Describe());
            }

            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("host notified Eve joined connId=4", msg.Type == "relay_peer" && msg.GetInt("connId") == 4, msg.Describe());
            }

            await using var client5 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(client5, new { type = "relay_join", room = code, name = "Frank" }).ConfigureAwait(false);
            using (var msg = await client5.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("client5 join -> connId=5", msg.Type == "relay_joined" && msg.GetInt("connId") == 5, msg.Describe());
            }

            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("host notified Frank joined connId=5", msg.Type == "relay_peer" && msg.GetInt("connId") == 5, msg.Describe());
            }

            await using (var client6 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(client6, new { type = "relay_join", room = code, name = "Grace" }).ConfigureAwait(false);
                using var msg = await client6.ReadMessageAsync().ConfigureAwait(false);
                Check("5th client rejected -> relay_error room_full", msg.Type == "relay_error" && msg.GetString("message") == "room_full", msg.Describe());
            }

            // Malformed JSON от подключённого клиента 5: закрывается только он.
            await client5.SendRawAsync(Encoding.UTF8.GetBytes("not json at all")).ConfigureAwait(false);
            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("malformed client JSON -> host relay_peer left Frank connId=5",
                    msg.Type == "relay_peer" && msg.GetInt("connId") == 5 && msg.GetString("event") == "left" && msg.GetString("name") == "Frank", msg.Describe());
            }

            using (var msg = await client5.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("malformed client JSON -> only that connection closed", msg.Outcome == ReadOutcome.Closed, msg.Describe());
            }

            const string afterMalformed = "{\"ok\":true}";
            await client1.SendRawAsync(Encoding.UTF8.GetBytes(afterMalformed)).ConfigureAwait(false);
            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("server alive after malformed client frame", msg.Type == "relay_from_client" && msg.GetInt("connId") == 1 && msg.GetString("data") == afterMalformed, msg.Describe());
            }

            // Oversize от подключённого клиента 4: закрывается только он.
            await client4.SendOversizeHeaderAsync().ConfigureAwait(false);
            using (var msg = await client4.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("oversize client frame -> relay_error frame_too_large", msg.Type == "relay_error" && msg.GetString("message") == "frame_too_large", msg.Describe());
            }

            using (var msg = await client4.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("oversize client frame -> that connection closed", msg.Outcome == ReadOutcome.Closed, msg.Describe());
            }

            using (var msg = await host.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("oversize client -> host relay_peer left Eve connId=4",
                    msg.Type == "relay_peer" && msg.GetInt("connId") == 4 && msg.GetString("event") == "left" && msg.GetString("name") == "Eve", msg.Describe());
            }

            // Хост уходит (неизвестный тип кадра) -> клиенты уведомляются и закрываются.
            await SendJsonAsync(host, new { type = "bogus_frame" }).ConfigureAwait(false);
            using (var msg = await client1.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("host disconnect -> client1 relay_error host_disconnected",
                    msg.Type == "relay_error" && msg.GetString("message") == "host_disconnected", msg.Describe());
            }

            using (var msg = await client1.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("host disconnect -> client1 closed", msg.Outcome == ReadOutcome.Closed, msg.Describe());
            }

            using (var msg = await client3.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("host disconnect -> client3 relay_error host_disconnected",
                    msg.Type == "relay_error" && msg.GetString("message") == "host_disconnected", msg.Describe());
            }

            using (var msg = await client3.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("host disconnect -> client3 closed", msg.Outcome == ReadOutcome.Closed, msg.Describe());
            }

            await using (var lateClient = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(lateClient, new { type = "relay_join", room = code, name = "Late" }).ConfigureAwait(false);
                using var msg = await lateClient.ReadMessageAsync().ConfigureAwait(false);
                Check("join after host disconnect -> relay_error room_not_found", msg.Type == "relay_error" && msg.GetString("message") == "room_not_found", msg.Describe());
            }

            // Комната на релее освобождена: хост может зарегистрироваться снова.
            await using var host2 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(host2, new { type = "relay_register", room = code, token = relayToken }).ConfigureAwait(false);
            using (var msg = await host2.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("room can be re-registered after host disconnect", msg.Type == "relay_registered" && msg.GetString("room") == code, msg.Describe());
            }

            await using var client7 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(client7, new { type = "relay_join", room = code, name = "Heidi" }).ConfigureAwait(false);
            using (var msg = await client7.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("new relay room starts connId at 1", msg.Type == "relay_joined" && msg.GetInt("connId") == 1, msg.Describe());
            }

            using (var msg = await host2.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("host2 notified Heidi joined", msg.Type == "relay_peer" && msg.GetInt("connId") == 1 && msg.GetString("event") == "joined", msg.Describe());
            }

            // DELETE комнаты через мастер закрывает комнату релея (событие реестра).
            using (var del = await SendAsync(http, HttpMethod.Delete, $"/v1/rooms/{code}", hostToken: hostToken).ConfigureAwait(false))
            {
                Check("DELETE room via master -> 200 ok", del.Status == 200 && del.Root.GetProperty("ok").ValueKind == JsonValueKind.True, del.Body);
            }

            using (var msg = await client7.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("DELETE room -> relay client gets relay_error room_closed",
                    msg.Type == "relay_error" && msg.GetString("message") == "room_closed", msg.Describe());
            }

            using (var msg = await client7.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("DELETE room -> relay client closed", msg.Outcome == ReadOutcome.Closed, msg.Describe());
            }

            using (var msg = await host2.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("DELETE room -> relay host gets relay_error room_closed",
                    msg.Type == "relay_error" && msg.GetString("message") == "room_closed", msg.Describe());
            }

            await Task.Delay(150).ConfigureAwait(false);
            Check("DELETE room -> relay room count drops to 0", relay.RoomCount == 0, relay.RoomCount.ToString());
            Check("relay counters: frames/bytes forwarded > 0",
                relay.TotalFrames > 0 && relay.TotalBytesForwarded > 0 && relay.TotalConnections > 0,
                $"conns={relay.TotalConnections} frames={relay.TotalFrames} bytes={relay.TotalBytesForwarded}");
        }
        finally
        {
            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
            await relay.StopAsync().ConfigureAwait(false);
        }
    }

    private static async Task RelayStandaloneTestsAsync(ServerLog log)
    {
        Section("Standalone relay mode");
        var relayPort = GetFreePort();
        var config = new ServerConfig
        {
            Mode = ServerMode.Relay,
            Bind = "127.0.0.1",
            RelayPort = relayPort,
            MaxRooms = 2,
            MaxClientsPerRoom = 1,
            HandshakeTimeoutSeconds = 2,
        };
        var relay = new RelayServer(config, log, registry: null);
        relay.Start();
        try
        {
            await using (var bad = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(bad, new { type = "relay_register", room = "bad", token = "t" }).ConfigureAwait(false);
                using var msg = await bad.ReadMessageAsync().ConfigureAwait(false);
                Check("standalone register invalid code -> invalid_room", msg.Type == "relay_error" && msg.GetString("message") == "invalid_room", msg.Describe());
            }

            await using (var emptyToken = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(emptyToken, new { type = "relay_register", room = "DDDDDD", token = "" }).ConfigureAwait(false);
                using var msg = await emptyToken.ReadMessageAsync().ConfigureAwait(false);
                Check("standalone register empty token -> invalid_token", msg.Type == "relay_error" && msg.GetString("message") == "invalid_token", msg.Describe());
            }

            await using var hostA = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(hostA, new { type = "relay_register", room = "AAAAAA", token = "any-token-trusted" }).ConfigureAwait(false);
            using (var msg = await hostA.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("standalone register AAAAAA -> relay_registered (trusted)", msg.Type == "relay_registered" && msg.GetString("room") == "AAAAAA", msg.Describe());
            }

            await using var hostB = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(hostB, new { type = "relay_register", room = "BBBBBB", token = "x" }).ConfigureAwait(false);
            using (var msg = await hostB.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("standalone register BBBBBB -> relay_registered", msg.Type == "relay_registered" && msg.GetString("room") == "BBBBBB", msg.Describe());
            }

            await using (var hostC = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(hostC, new { type = "relay_register", room = "CCCCCC", token = "x" }).ConfigureAwait(false);
                using var msg = await hostC.ReadMessageAsync().ConfigureAwait(false);
                Check("standalone room limit (2) -> server_full", msg.Type == "relay_error" && msg.GetString("message") == "server_full", msg.Describe());
            }

            await using var client1 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(client1, new { type = "relay_join", room = "AAAAAA", name = "Zoe" }).ConfigureAwait(false);
            using (var msg = await client1.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("standalone join -> relay_joined connId=1", msg.Type == "relay_joined" && msg.GetInt("connId") == 1, msg.Describe());
            }

            using (var msg = await hostA.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("standalone host notified joined Zoe", msg.Type == "relay_peer" && msg.GetInt("connId") == 1 && msg.GetString("event") == "joined", msg.Describe());
            }

            await using (var second = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(second, new { type = "relay_join", room = "AAAAAA", name = "TooMany" }).ConfigureAwait(false);
                using var msg = await second.ReadMessageAsync().ConfigureAwait(false);
                Check("standalone client cap (1) -> room_full", msg.Type == "relay_error" && msg.GetString("message") == "room_full", msg.Describe());
            }

            await using (var noRoom = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false))
            {
                await SendJsonAsync(noRoom, new { type = "relay_join", room = "ZZZZZZ", name = "Nobody" }).ConfigureAwait(false);
                using var msg = await noRoom.ReadMessageAsync().ConfigureAwait(false);
                Check("standalone join unknown room -> room_not_found", msg.Type == "relay_error" && msg.GetString("message") == "room_not_found", msg.Describe());
            }

            const string frame = "{\"type\":\"cmd\",\"n\":7}";
            await client1.SendRawAsync(Encoding.UTF8.GetBytes(frame)).ConfigureAwait(false);
            using (var msg = await hostA.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("standalone client->host forwarding", msg.Type == "relay_from_client" && msg.GetString("data") == frame, msg.Describe());
            }

            const string bcast = "{\"type\":\"snap\",\"n\":8}";
            await SendJsonAsync(hostA, new { type = "relay_broadcast", data = bcast }).ConfigureAwait(false);
            using (var msg = await client1.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("standalone host broadcast to client", msg.Outcome == ReadOutcome.Frame && msg.RawText == bcast, msg.Describe());
            }

            await hostA.DisposeAsync().ConfigureAwait(false);
            using (var msg = await client1.ReadMessageAsync(3000).ConfigureAwait(false))
            {
                Check("standalone host disconnect -> client relay_error host_disconnected",
                    msg.Type == "relay_error" && msg.GetString("message") == "host_disconnected", msg.Describe());
            }

            // Комната освобождена — повторная регистрация того же кода проходит.
            await using var hostA2 = await TestRelayClient.ConnectAsync(relayPort).ConfigureAwait(false);
            await SendJsonAsync(hostA2, new { type = "relay_register", room = "AAAAAA", token = "again" }).ConfigureAwait(false);
            using (var msg = await hostA2.ReadMessageAsync().ConfigureAwait(false))
            {
                Check("standalone room freed after host disconnect", msg.Type == "relay_registered" && msg.GetString("room") == "AAAAAA", msg.Describe());
            }
        }
        finally
        {
            await relay.StopAsync().ConfigureAwait(false);
        }
    }

    private static async Task SeparateMasterTestsAsync(ServerLog log)
    {
        Section("Master-only mode with --public-host");
        var masterPort = GetFreePort();
        var config = new ServerConfig
        {
            Mode = ServerMode.Master,
            Bind = "127.0.0.1",
            MasterPort = masterPort,
            RelayPort = 27501,
            PublicHost = "play.example.com",
            RoomTtlSeconds = 30,
        };
        using var registry = new RoomRegistry(config, log);
        var app = MasterApi.BuildApp(config, registry, log, DateTimeOffset.UtcNow);
        await app.StartAsync().ConfigureAwait(false);
        using var http = CreateHttpClient(masterPort);
        await WaitForHealthAsync(http, log).ConfigureAwait(false);
        try
        {
            using (var health = await SendAsync(http, HttpMethod.Get, "/healthz").ConfigureAwait(false))
            {
                Check("master-only healthz ok", health.Status == 200 && health.Root.GetProperty("ok").ValueKind == JsonValueKind.True, health.Body);
            }

            using (var created = await PostJsonAsync(http, "/v1/rooms", new { hostName = "Vps", roomName = "Public" }).ConfigureAwait(false))
            {
                var code = created.Str("code") ?? "";
                Check("master-only create uses --public-host and default relay port 27501",
                    created.Status == 201 && created.Str("relayHost") == "play.example.com" && created.Int("relayPort") == 27501,
                    created.Body);
                using var got = await SendAsync(http, HttpMethod.Get, $"/v1/rooms/{code}").ConfigureAwait(false);
                Check("master-only GET room returns public relayHost",
                    got.Status == 200 && got.Str("relayHost") == "play.example.com" && got.Int("relayPort") == 27501, got.Body);
            }
        }
        finally
        {
            await app.StopAsync().ConfigureAwait(false);
            await app.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static HttpClient CreateHttpClient(int port)
    {
        var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectTimeout = TimeSpan.FromSeconds(10),
        };
        return new HttpClient(handler)
        {
            BaseAddress = new Uri($"http://127.0.0.1:{port}"),
            Timeout = TimeSpan.FromSeconds(15),
        };
    }

    /// <summary>
    /// Ждёт готовности мастера: на медленных/загруженных раннерах первый запрос после
    /// <c>StartAsync</c> может не успеть до таймаута, поэтому healthz опрашивается с повторами.
    /// </summary>
    private static async Task WaitForHealthAsync(HttpClient http, ServerLog log)
    {
        Exception? last = null;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                using var response = await http.GetAsync("/healthz", cts.Token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }

                last = new HttpRequestException($"GET /healthz -> {(int)response.StatusCode}");
            }
            catch (Exception ex) when (ex is TaskCanceledException or HttpRequestException or IOException)
            {
                last = ex;
            }

            await Task.Delay(250).ConfigureAwait(false);
        }

        log.Warn($"master /healthz did not become ready in time: {last?.Message}");
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static bool IsHex32(string value)
    {
        return value.Length == 32 && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    }

    private static Task<HttpResult> PostJsonAsync(HttpClient http, string path, object payload)
    {
        return SendAsync(http, HttpMethod.Post, path, WireJson.SerializeToString(payload));
    }

    private static async Task<HttpResult> SendAsync(HttpClient http, HttpMethod method, string path, string? jsonBody = null, string? hostToken = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (jsonBody != null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        if (hostToken != null)
        {
            request.Headers.TryAddWithoutValidation("X-Host-Token", hostToken);
        }

        using var response = await http.SendAsync(request).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        JsonDocument? document = null;
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                document = JsonDocument.Parse(body);
            }
            catch (JsonException)
            {
                document = null;
            }
        }

        return new HttpResult((int)response.StatusCode, body, document);
    }

    private static Task SendJsonAsync(TestRelayClient client, object payload)
    {
        return client.SendRawAsync(WireJson.Serialize(payload));
    }

    private enum ReadOutcome
    {
        Frame,
        Closed,
        Timeout,
    }

    private sealed class HttpResult : IDisposable
    {
        public HttpResult(int status, string body, JsonDocument? json)
        {
            Status = status;
            Body = body;
            Json = json;
        }

        public int Status { get; }

        public string Body { get; }

        public JsonDocument? Json { get; }

        public JsonElement Root => Json!.RootElement;

        public bool Has(string name) => Json != null && Root.ValueKind == JsonValueKind.Object && Root.TryGetProperty(name, out _);

        public string? Str(string name) => Json != null && Root.ValueKind == JsonValueKind.Object ? WireJson.GetString(Root, name) : null;

        public int? Int(string name) => Json != null && Root.ValueKind == JsonValueKind.Object ? WireJson.GetInt(Root, name) : null;

        public void Dispose()
        {
            Json?.Dispose();
        }
    }

    private readonly record struct RelayMessage(ReadOutcome Outcome, JsonDocument? Doc, byte[]? Raw) : IDisposable
    {
        public bool IsFrame => Outcome == ReadOutcome.Frame && Doc != null;

        public string? Type => IsFrame ? WireJson.GetString(Doc!.RootElement, "type") : null;

        public string RawText => Raw == null ? string.Empty : Encoding.UTF8.GetString(Raw);

        public string? GetString(string name) => IsFrame ? WireJson.GetString(Doc!.RootElement, name) : null;

        public int? GetInt(string name) => IsFrame ? WireJson.GetInt(Doc!.RootElement, name) : null;

        public string Describe()
        {
            return Outcome switch
            {
                ReadOutcome.Closed => "closed",
                ReadOutcome.Timeout => "timeout",
                _ => RawText,
            };
        }

        public void Dispose()
        {
            Doc?.Dispose();
        }
    }

    private sealed class TestRelayClient : IAsyncDisposable
    {
        private readonly TcpClient _client;
        private readonly NetworkStream _stream;
        private bool _disposed;

        private TestRelayClient(TcpClient client)
        {
            _client = client;
            _stream = client.GetStream();
        }

        public static async Task<TestRelayClient> ConnectAsync(int port)
        {
            var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port).ConfigureAwait(false);
            client.NoDelay = true;
            return new TestRelayClient(client);
        }

        public async Task SendRawAsync(byte[] payload)
        {
            var frame = RelayFraming.Frame(payload);
            await _stream.WriteAsync(frame).ConfigureAwait(false);
            await _stream.FlushAsync().ConfigureAwait(false);
        }

        public async Task SendOversizeHeaderAsync()
        {
            var header = new byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(header, (uint)(RelayFraming.MaxFrameBytes + 1));
            await _stream.WriteAsync(header).ConfigureAwait(false);
            await _stream.FlushAsync().ConfigureAwait(false);
        }

        public async Task<RelayMessage> ReadMessageAsync(int timeoutMs = 4000)
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            try
            {
                var header = new byte[4];
                var got = 0;
                while (got < 4)
                {
                    var read = await _stream.ReadAsync(header.AsMemory(got, 4 - got), cts.Token).ConfigureAwait(false);
                    if (read == 0)
                    {
                        return new RelayMessage(ReadOutcome.Closed, null, null);
                    }

                    got += read;
                }

                var length = BinaryPrimitives.ReadUInt32BigEndian(header);
                if (length > RelayFraming.MaxFrameBytes)
                {
                    throw new InvalidOperationException($"server sent oversize frame ({length} bytes)");
                }

                var payload = new byte[(int)length];
                var offset = 0;
                while (offset < payload.Length)
                {
                    var read = await _stream.ReadAsync(payload.AsMemory(offset, payload.Length - offset), cts.Token).ConfigureAwait(false);
                    if (read == 0)
                    {
                        return new RelayMessage(ReadOutcome.Closed, null, null);
                    }

                    offset += read;
                }

                var document = JsonDocument.Parse(payload);
                return new RelayMessage(ReadOutcome.Frame, document, payload);
            }
            catch (OperationCanceledException)
            {
                return new RelayMessage(ReadOutcome.Timeout, null, null);
            }
            catch (IOException)
            {
                return new RelayMessage(ReadOutcome.Closed, null, null);
            }
            catch (ObjectDisposedException)
            {
                return new RelayMessage(ReadOutcome.Closed, null, null);
            }
            catch (SocketException)
            {
                return new RelayMessage(ReadOutcome.Closed, null, null);
            }
        }

        public ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                try
                {
                    _client.Client.Shutdown(SocketShutdown.Both);
                }
                catch (Exception)
                {
                    // Сокет уже закрыт сервером.
                }

                _client.Close();
                _client.Dispose();
            }

            return ValueTask.CompletedTask;
        }
    }
}
