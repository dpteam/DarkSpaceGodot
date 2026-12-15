using System.Runtime.InteropServices;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;

namespace DarkSpace.Servers;

/// <summary>Точка входа Dark Space Servers (мастер HTTP + релей TCP).</summary>
public static class Program
{
    /// <summary>Запуск процесса.</summary>
    /// <param name="args">Аргументы командной строки.</param>
    /// <returns>Код выхода: 0 — успех, 1 — ошибка запуска/selftest, 2 — неверные аргументы.</returns>
    public static async Task<int> Main(string[] args)
    {
        var config = ServerConfig.Parse(args, Environment.GetEnvironmentVariable);
        if (config.ShowHelp)
        {
            Console.Out.WriteLine(ServerConfig.HelpText);
            return 0;
        }

        if (config.ConfigError != null)
        {
            Console.Error.WriteLine($"error: {config.ConfigError}");
            Console.Error.WriteLine("Используйте --help для списка параметров.");
            return 2;
        }

        var log = new ServerLog(config.Verbose);
        if (config.SelfTest)
        {
            return await SelfTest.RunAsync(log).ConfigureAwait(false);
        }

        try
        {
            return config.Mode switch
            {
                ServerMode.Relay => await RunRelayOnlyAsync(config, log).ConfigureAwait(false),
                _ => await RunWithMasterAsync(config, log).ConfigureAwait(false),
            };
        }
        catch (Exception ex)
        {
            log.Error($"fatal: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> RunWithMasterAsync(ServerConfig config, ServerLog log)
    {
        using var registry = new RoomRegistry(config, log);
        RelayServer? relay = null;
        if (config.Mode == ServerMode.All)
        {
            relay = new RelayServer(config, log, registry);
            try
            {
                relay.Start();
            }
            catch (Exception ex)
            {
                log.Error($"failed to start relay on {config.Bind}:{config.RelayPort}: {ex.Message}");
                return 1;
            }
        }

        WebApplication? app = null;
        try
        {
            app = MasterApi.BuildApp(config, registry, log, DateTimeOffset.UtcNow);
            await app.StartAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            log.Error($"failed to start master HTTP on {config.Bind}:{config.MasterPort}: {ex.Message}");
            if (app != null)
            {
                await app.DisposeAsync().ConfigureAwait(false);
            }

            if (relay != null)
            {
                await relay.StopAsync().ConfigureAwait(false);
            }

            return 1;
        }

        PrintBanner(config, log, relay);
        await app.WaitForShutdownAsync().ConfigureAwait(false);
        log.Info("shutting down...");
        if (relay != null)
        {
            await relay.StopAsync().ConfigureAwait(false);
        }

        try
        {
            await app.StopAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Хост уже остановлен сигналом.
        }

        await app.DisposeAsync().ConfigureAwait(false);
        return 0;
    }

    private static async Task<int> RunRelayOnlyAsync(ServerConfig config, ServerLog log)
    {
        var relay = new RelayServer(config, log, registry: null);
        try
        {
            relay.Start();
        }
        catch (Exception ex)
        {
            log.Error($"failed to start relay on {config.Bind}:{config.RelayPort}: {ex.Message}");
            return 1;
        }

        // Отдельный релей не проверяет токены: в режиме relay нет доступа к in-memory реестру мастера.
        log.Warn("relay-only mode: relay_register is trusted without token verification; keep the relay port private or run --mode all");
        if (!string.IsNullOrEmpty(config.MasterUrl))
        {
            log.Warn($"--master-url {config.MasterUrl} is ignored: master API never exposes relay tokens, so standalone relay cannot verify them");
        }

        PrintBanner(config, log, relay);

        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ConsoleCancelEventHandler cancelHandler = (_, e) =>
        {
            e.Cancel = true;
            stop.TrySetResult();
        };
        Console.CancelKeyPress += cancelHandler;

        PosixSignalRegistration? sigterm = null;
        PosixSignalRegistration? sigint = null;
        try
        {
            sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
            {
                ctx.Cancel = true;
                stop.TrySetResult();
            });
            sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, ctx =>
            {
                ctx.Cancel = true;
                stop.TrySetResult();
            });
        }
        catch (Exception)
        {
            // На некоторых платформах сигналы недоступны — остаётся Console.CancelKeyPress.
        }

        await stop.Task.ConfigureAwait(false);
        Console.CancelKeyPress -= cancelHandler;
        sigterm?.Dispose();
        sigint?.Dispose();
        log.Info("shutting down...");
        await relay.StopAsync().ConfigureAwait(false);
        return 0;
    }

    private static void PrintBanner(ServerConfig config, ServerLog log, RelayServer? relay)
    {
        var version = typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        var masterEnabled = config.Mode != ServerMode.Relay;
        var relayEnabled = config.Mode != ServerMode.Master;
        var modeText = config.Mode switch
        {
            ServerMode.All => "all (master + relay, shared in-memory registry)",
            ServerMode.Master => "master (HTTP only; relay must be started separately)",
            _ => "relay (TCP only; standalone, trusted registration)",
        };

        log.Raw(string.Empty);
        log.Raw("==================================================================");
        log.Raw($" Dark Space Servers {version} — mode: {modeText}");
        log.Raw("==================================================================");
        if (masterEnabled)
        {
            var publicHost = string.IsNullOrEmpty(config.PublicHost)
                ? "auto (from HTTP Host header)"
                : config.PublicHost;
            log.Raw($" Master HTTP : http://{config.Bind}:{config.MasterPort}");
            log.Raw($"   GET  /healthz");
            log.Raw($"   GET  /v1/rooms");
            log.Raw($"   POST /v1/rooms");
            log.Raw($"   GET  /v1/rooms/{{code}}");
            log.Raw($"   PATCH/DELETE /v1/rooms/{{code}}");
            log.Raw($" Public host : {publicHost}");
        }
        else
        {
            log.Raw(" Master HTTP : disabled in this process");
        }

        if (relayEnabled)
        {
            var port = relay != null && relay.IsStarted ? relay.Port : config.RelayPort;
            log.Raw($" Relay TCP   : tcp://{config.Bind}:{port}  (4-byte BE length + UTF-8 JSON, max {RelayFraming.MaxFrameBytes} bytes)");
        }
        else
        {
            log.Raw(" Relay TCP   : disabled in this process");
        }

        log.Raw($" Room TTL    : {config.RoomTtlSeconds}s (heartbeat via PATCH /v1/rooms/{{code}})");
        log.Raw($" Limits      : max rooms {config.MaxRooms}, max relay clients/room {config.MaxClientsPerRoom}, handshake timeout {config.HandshakeTimeoutSeconds:0.#}s");
        log.Raw(" Default ports: master HTTP TCP 27500 / relay TCP 27501 / direct game host TCP 27502");
        log.Raw("               override with --master-port / --relay-port (or DARKSPACE_MASTER_PORT / DARKSPACE_RELAY_PORT)");
        log.Raw(" Stop        : Ctrl+C");
        log.Raw("==================================================================");
        log.Raw(string.Empty);
    }
}
