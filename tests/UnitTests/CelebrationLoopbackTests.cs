using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class CelebrationLoopbackTests
{
    private const string TestHostName = "Командир <b>";
    private const string TestRoomCode = "ABC123";
    private const ulong TestSeed = 0x51A7C0DEUL;

    [Fact]
    public void IsCelebrationDay_TrueOnlyOnAprilFirst()
    {
        Assert.True(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 4, 1, 0, 0, 0)));
        Assert.True(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 4, 1, 23, 59, 59)));
        Assert.False(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 3, 31, 12, 0, 0)));
        Assert.False(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 4, 2, 0, 0, 0)));
        Assert.False(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 4, 1).AddDays(-1)));
        Assert.False(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 4, 1).AddDays(1)));
        Assert.False(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 5, 1, 12, 0, 0)));
        Assert.False(CelebrationLoopbackServer.IsCelebrationDay(new DateTime(2026, 1, 4, 12, 0, 0)));
    }

    [Fact]
    public void DefaultPort_Is26767()
    {
        Assert.Equal(26767, CelebrationLoopbackServer.DefaultPort);
        Assert.Equal("127.0.0.1", CelebrationLoopbackServer.LoopbackAddress);
    }

    [Fact]
    public void Build_WithoutSnapshotOrLobby_UsesDefaults()
    {
        var started = new DateTime(2026, 4, 1, 10, 0, 0);
        var now = started.AddSeconds(65);

        CelebrationStats stats = CelebrationStatsFactory.Build(
            "Хост",
            string.Empty,
            null,
            null,
            TestSeed,
            0,
            started,
            now);

        Assert.Equal("Хост", stats.HostName);
        Assert.Equal(string.Empty, stats.RoomCode);
        Assert.Equal("Лобби", stats.PhaseText);
        Assert.Equal(1, stats.PlayerCount);
        Assert.Equal(NetDefaults.MaxPlayers, stats.MaxPlayers);
        Assert.Equal("Нет активного контракта", stats.MissionText);
        Assert.Equal(CelebrationStatsFactory.UniverseVersionValue, stats.UniverseVersion);
        Assert.Equal(TimeSpan.FromSeconds(65), stats.Uptime);
        Assert.Single(stats.Players);
        Assert.True(stats.Players[0].IsHost);
        Assert.Equal("Пилот", stats.Players[0].Role);
    }

    [Fact]
    public void Build_WithLobbyAndSnapshot_ProducesRussianStatsAndDeterministicJokeValues()
    {
        var started = new DateTime(2026, 4, 1, 12, 0, 0);
        var now = started.AddSeconds(125);
        LobbyState lobby = CreateLobby(RoomPhase.Playing);
        SimulationSnapshot snapshot = CreateSnapshot(tick: 420);

        CelebrationStats first = CelebrationStatsFactory.Build(
            TestHostName,
            TestRoomCode,
            lobby,
            snapshot,
            TestSeed,
            2,
            started,
            now);
        CelebrationStats second = CelebrationStatsFactory.Build(
            TestHostName,
            TestRoomCode,
            lobby,
            snapshot,
            TestSeed,
            2,
            started,
            now);
        CelebrationStats later = CelebrationStatsFactory.Build(
            TestHostName,
            TestRoomCode,
            lobby,
            CreateSnapshot(tick: 900),
            TestSeed,
            2,
            started,
            now.AddSeconds(1));

        Assert.Equal("Полёт", first.PhaseText);
        Assert.Equal(2, first.PlayerCount);
        Assert.Equal(NetDefaults.MaxPlayers, first.MaxPlayers);
        Assert.Equal("Пилот", first.Players[0].Role);
        Assert.Equal("Штурман", first.Players[1].Role);
        Assert.Equal(42, first.Players[1].PingMs);
        Assert.Equal(420, first.Tick);
        Assert.Equal(7.0, first.SimTimeSeconds);
        Assert.Equal("Суперкруиз", first.SpeedModeText);
        Assert.Equal(0.5, first.Speed);
        Assert.Equal(1000.0, first.QuotaCredits);
        Assert.Equal(500.0, first.EarnedCredits);
        Assert.Equal(2, first.MissionsCompleted);
        Assert.Equal(1, first.MissionsFailed);
        Assert.Contains("Доставка <срочно>", first.MissionText);
        Assert.Contains("В пути", first.MissionText);
        Assert.Single(first.Notices);
        Assert.InRange(first.QuotaMoralPercent, 50.0, 65.0);

        Assert.Equal(first.PacketsDelivered, second.PacketsDelivered);
        Assert.Equal(first.Turns360, second.Turns360);
        Assert.Equal(first.FuelEvaporatedKg, second.FuelEvaporatedKg);
        Assert.Equal(first.ArchitectPingMs, second.ArchitectPingMs);
        Assert.Equal(first.QuotaMoralPercent, second.QuotaMoralPercent);
        Assert.Equal(first.StationQueues, second.StationQueues);
        Assert.Equal(first.CoffeeCups, second.CoffeeCups);
        Assert.Equal(first.JokeOfDay, second.JokeOfDay);
        Assert.Equal(CelebrationStatsFactory.BuildHtml(first), CelebrationStatsFactory.BuildHtml(second));

        Assert.True(first.PacketsDelivered >= 60);
        Assert.True(first.ArchitectPingMs is >= 900 and < 2100);
        Assert.True(first.StationQueues >= 1);
        Assert.NotEqual(first.PacketsDelivered, later.PacketsDelivered);
        Assert.NotEqual(first.Turns360, later.Turns360);
    }

    [Fact]
    public void BuildHtml_ContainsGameAndJokeStatisticsInRussian()
    {
        var started = new DateTime(2026, 4, 1, 12, 0, 0);
        CelebrationStats stats = CelebrationStatsFactory.Build(
            "Командир",
            TestRoomCode,
            CreateLobby(RoomPhase.Playing),
            CreateSnapshot(tick: 420),
            TestSeed,
            0,
            started,
            started.AddSeconds(125));

        string html = CelebrationStatsFactory.BuildHtml(stats);

        Assert.Contains("<meta http-equiv=\"refresh\" content=\"5\">", html);
        Assert.Contains("<meta charset=\"utf-8\">", html);
        Assert.Contains("Автообновление каждые 5 с", html);
        Assert.Contains("Хост: <b>Командир</b>", html);
        Assert.Contains("Комната: <b>ABC123</b>", html);
        Assert.Contains("Игроков: <b>2/4</b>", html);
        Assert.Contains("Пакетов доставлено", html);
        Assert.Contains("Потеряно пакетов", html);
        Assert.Contains("0 (наверное)", html);
        Assert.Contains("Разворотов на 360°", html);
        Assert.Contains("Топливо, испарённое в атмосфере", html);
        Assert.Contains("Средний пинг до Великого Архитектора", html);
        Assert.Contains("(морально)", html);
        Assert.Contains("Очередей на станции", html);
        Assert.Contains("Чашек кофе на мостике", html);
        Assert.Contains("Версия вселенной", html);
        Assert.Contains("0.2.1-Alpha", html);
        Assert.Contains("Шутка дня:", html);
        Assert.Contains("Сервер работает", html);
        Assert.Contains("00:02:05", html);
        Assert.Contains(stats.JokeOfDay, html);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("https://", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildHtml_EscapesAllDynamicStrings()
    {
        var started = new DateTime(2026, 4, 1, 12, 0, 0);
        var lobby = new LobbyState(
            TestSeed,
            0,
            RoomPhase.Playing,
            new List<LobbyPlayerDto>
            {
                new()
                {
                    PlayerId = 1,
                    Slot = 0,
                    Name = "<script>alert(\"x\")</script>",
                    Role = "pilot",
                    Ready = true,
                    IsHost = true,
                },
                new()
                {
                    PlayerId = 2,
                    Slot = 1,
                    Name = "A&B <img src=x>",
                    Role = "\"><b>role</b>",
                    Ready = false,
                    IsHost = false,
                    PingMs = 17,
                },
            },
            NetDefaults.MaxPlayers);
        SimulationSnapshot snapshot = CreateSnapshot(tick: 420);
        CelebrationStats stats = CelebrationStatsFactory.Build(
            "<b>Хост</b>",
            "<code>ROOM</code>",
            lobby,
            snapshot,
            TestSeed,
            0,
            started,
            started);

        string html = CelebrationStatsFactory.BuildHtml(stats);

        Assert.DoesNotContain("<script>alert", html);
        Assert.DoesNotContain("<b>Хост</b>", html);
        Assert.DoesNotContain("<code>ROOM</code>", html);
        Assert.DoesNotContain("A&B <img", html);
        Assert.DoesNotContain("<hack>", html);
        Assert.DoesNotContain("<срочно>", html);
        Assert.DoesNotContain("<Планета>", html);
        Assert.DoesNotContain("<b>role</b>", html);
        Assert.Contains("&lt;script&gt;alert(&quot;x&quot;)&lt;/script&gt;", html);
        Assert.Contains("&lt;b&gt;Хост&lt;/b&gt;", html);
        Assert.Contains("&lt;code&gt;ROOM&lt;/code&gt;", html);
        Assert.Contains("A&amp;B &lt;img src=x&gt;", html);
        Assert.Contains("&lt;hack&gt;", html);
        Assert.Contains("&lt;срочно&gt;", html);
        Assert.Contains("&lt;Планета&gt;", html);
    }

    [Fact]
    public void Server_GetRootAndStats_Returns200HtmlWithLiveStats()
    {
        var now = new DateTime(2026, 4, 1, 12, 0, 0);
        CelebrationStats stats = CelebrationStatsFactory.Build(
            "Командир",
            TestRoomCode,
            CreateLobby(RoomPhase.Playing),
            CreateSnapshot(tick: 420),
            TestSeed,
            0,
            now,
            now.AddSeconds(30));
        using var server = new CelebrationLoopbackServer(port: 0, clock: () => now);
        Assert.True(server.Start(() => stats));
        Assert.True(server.IsRunning);
        Assert.True(server.Port > 0);

        string rootResponse = SendRequest(server.Port, "GET / HTTP/1.1\r\nHost: evil.example\r\n\r\n");
        string statsResponse = SendRequest(server.Port, "GET /stats?x=1 HTTP/1.0\r\n\r\n");
        string fallbackResponse = SendRequest(server.Port, "GET /?a=b HTTP/1.1\r\nHost: 127.0.0.1:26767\r\n\r\n");

        foreach (string response in new[] { rootResponse, statsResponse, fallbackResponse })
        {
            (string headers, string body) = SplitResponse(response);
            Assert.StartsWith("HTTP/1.1 200 OK", headers);
            Assert.Contains("Content-Type: text/html; charset=utf-8", headers);
            Assert.Contains("Connection: close", headers);
            Assert.Contains("Content-Length: ", headers);
            Assert.Equal(Encoding.UTF8.GetByteCount(body), ParseContentLength(headers));
            Assert.Contains("Хост: <b>Командир</b>", body);
            Assert.Contains("Комната: <b>ABC123</b>", body);
            Assert.Contains("Игроков: <b>2/4</b>", body);
            Assert.Contains("Пакетов доставлено", body);
            Assert.Contains("0 (наверное)", body);
            Assert.Contains("Средний пинг до Великого Архитектора", body);
            Assert.Contains("Шутка дня:", body);
            Assert.Contains("0.2.1-Alpha", body);
            Assert.Contains("00:00:30", body);
        }
    }

    [Fact]
    public void Server_HeadUnknownPathAndMethods_BehaveCorrectly()
    {
        var now = new DateTime(2026, 4, 1, 12, 0, 0);
        CelebrationStats stats = CelebrationStatsFactory.Build(
            "Командир",
            TestRoomCode,
            null,
            null,
            TestSeed,
            0,
            now,
            now);
        using var server = new CelebrationLoopbackServer(port: 0, clock: () => now);
        Assert.True(server.Start(() => stats));

        string headResponse = SendRequest(server.Port, "HEAD / HTTP/1.1\r\nHost: localhost\r\n\r\n");
        (string headHeaders, string headBody) = SplitResponse(headResponse);
        Assert.StartsWith("HTTP/1.1 200 OK", headHeaders);
        Assert.Contains("Content-Type: text/html; charset=utf-8", headHeaders);
        Assert.True(ParseContentLength(headHeaders) > 0);
        Assert.Equal(string.Empty, headBody);

        string notFoundResponse = SendRequest(server.Port, "GET /missing HTTP/1.1\r\nHost: localhost\r\n\r\n");
        (string notFoundHeaders, string notFoundBody) = SplitResponse(notFoundResponse);
        Assert.StartsWith("HTTP/1.1 404 Not Found", notFoundHeaders);
        Assert.Contains("404", notFoundBody);

        string postResponse = SendRequest(
            server.Port,
            "POST / HTTP/1.1\r\nHost: localhost\r\nContent-Length: 0\r\n\r\n");
        (string postHeaders, _) = SplitResponse(postResponse);
        Assert.StartsWith("HTTP/1.1 405 Method Not Allowed", postHeaders);
        Assert.Contains("Allow: GET, HEAD", postHeaders);

        string malformed = SendRequest(server.Port, "THIS IS NOT HTTP\r\n\r\n");
        Assert.Equal(string.Empty, malformed);
    }

    [Fact]
    public void Server_ProviderFailure_ServesFallbackPage()
    {
        var fixedNow = new DateTime(2026, 4, 1, 12, 34, 56);
        using var server = new CelebrationLoopbackServer(port: 0, clock: () => fixedNow);
        Assert.True(server.Start(() => throw new InvalidOperationException("нет данных")));

        string response = SendRequest(server.Port, "GET / HTTP/1.1\r\n\r\n");

        (string headers, string body) = SplitResponse(response);
        Assert.StartsWith("HTTP/1.1 200 OK", headers);
        Assert.Contains("Хост: <b>Хост</b>", body);
        Assert.Contains("Комната: <b>LAN</b>", body);
        Assert.Contains("2026-04-01 12:34:56", body);
    }

    [Fact]
    public void Server_StartStop_IsIdempotentAndReleasesPort()
    {
        var now = new DateTime(2026, 4, 1, 12, 0, 0);
        CelebrationStats stats = CelebrationStatsFactory.Build("Хост", string.Empty, null, null, 1UL, 0, now, now);
        var server = new CelebrationLoopbackServer(port: 0, clock: () => now);

        Assert.False(server.IsRunning);
        Assert.True(server.Start(() => stats));
        Assert.True(server.Start(() => stats));
        Assert.True(server.IsRunning);
        int port = server.Port;
        Assert.True(port > 0);

        server.Stop();
        server.Stop();
        Assert.False(server.IsRunning);

        // Порт освобождён: другой экземпляр может занять его сразу после остановки.
        using var second = new CelebrationLoopbackServer(port: port, clock: () => now);
        Assert.True(second.Start(() => stats));
        second.Dispose();
        second.Dispose();

        Assert.False(second.IsRunning);
        Assert.False(second.Start(() => stats));

        server.Dispose();
        server.Dispose();
        Assert.False(server.Start(() => stats));
    }

    [Fact]
    public void Server_BindFailure_DoesNotThrow()
    {
        var blocker = new TcpListener(IPAddress.Loopback, 0);
        blocker.Start();
        int busyPort = ((IPEndPoint)blocker.LocalEndpoint).Port;
        try
        {
            var now = new DateTime(2026, 4, 1, 12, 0, 0);
            CelebrationStats stats = CelebrationStatsFactory.Build("Хост", string.Empty, null, null, 1UL, 0, now, now);
            using var server = new CelebrationLoopbackServer(port: busyPort, clock: () => now);

            bool started = server.Start(() => stats);

            Assert.False(started);
            Assert.False(server.IsRunning);
            server.Stop();
        }
        finally
        {
            blocker.Stop();
        }
    }

    private static LobbyState CreateLobby(RoomPhase phase)
    {
        return new LobbyState(
            TestSeed,
            0,
            phase,
            new List<LobbyPlayerDto>
            {
                new()
                {
                    PlayerId = 1,
                    Slot = 0,
                    Name = TestHostName,
                    Role = "pilot",
                    Ready = true,
                    IsHost = true,
                    PingMs = 0,
                },
                new()
                {
                    PlayerId = 2,
                    Slot = 1,
                    Name = "Штурман",
                    Role = "navigator",
                    Ready = false,
                    IsHost = false,
                    PingMs = 42,
                },
            },
            NetDefaults.MaxPlayers);
    }

    private static SimulationSnapshot CreateSnapshot(long tick)
    {
        SimulationSnapshot baseSnapshot = new WorldSimulation(TestSeed).CaptureSnapshot();
        return baseSnapshot with
        {
            Tick = tick,
            SimTime = tick / 60.0,
            Speed = 0.5,
            SpeedMode = FlightSpeedMode.Supercruise,
            SystemName = "Сол <b>",
            Credits = 1234.5,
            Fuel = 50.0,
            Run = baseSnapshot.Run with
            {
                EarnedCredits = 500.0,
                QuotaCredits = 1000.0,
                MissionsCompleted = 2,
                MissionsFailed = 1,
            },
            Mission = new MissionState(
                new MissionOffer(
                    0,
                    MissionType.Delivery,
                    "Доставка <срочно>",
                    "Брифинг",
                    1,
                    "<Планета>",
                    0,
                    5,
                    100,
                    1,
                    300.0,
                    0.0,
                    FactionType.FreeClans),
                MissionStatus.InTransit,
                0.0,
                300.0,
                0.0),
            Notices = new List<SimulationNotice>
            {
                new(1, NoticeKind.Info, "test", "Уведомление <hack>"),
            },
        };
    }

    private static string SendRequest(int port, string request)
    {
        using var client = new TcpClient();
        client.Connect(IPAddress.Loopback, port);
        client.ReceiveTimeout = 5000;
        client.SendTimeout = 5000;
        using NetworkStream stream = client.GetStream();
        byte[] payload = Encoding.ASCII.GetBytes(request);
        stream.Write(payload, 0, payload.Length);
        stream.Flush();

        using var received = new MemoryStream();
        byte[] buffer = new byte[4096];
        while (true)
        {
            int read = stream.Read(buffer, 0, buffer.Length);
            if (read <= 0)
            {
                break;
            }

            received.Write(buffer, 0, read);
        }

        return Encoding.UTF8.GetString(received.ToArray());
    }

    private static (string Headers, string Body) SplitResponse(string response)
    {
        int separator = response.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        Assert.True(separator >= 0, "Ответ должен содержать HTTP-заголовки.");
        return (response.Substring(0, separator), response.Substring(separator + 4));
    }

    private static int ParseContentLength(string headers)
    {
        foreach (string line in headers.Split("\r\n"))
        {
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            {
                string value = line.Substring("Content-Length:".Length).Trim();
                return int.Parse(value, CultureInfo.InvariantCulture);
            }
        }

        throw new InvalidOperationException("В ответе нет Content-Length.");
    }
}
