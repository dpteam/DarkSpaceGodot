using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Diagnostics;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils.Logging;
using Godot;

namespace DarkSpace.Gameplay.Diagnostics;

/// <summary>
/// Мост между игрой и <see cref="DiagnosticJournal"/>: инициализация, перехват <see cref="Log"/>,
/// координаты мира, системная информация и ключевые переходы состояния.
/// </summary>
/// <remarks>
/// <para>
/// Инициализация идемпотентна: меню и полёт могут вызвать её независимо. Часы журнала —
/// uptime от первого вызова (<c>Time.GetTicksMsec</c>), поэтому записи детерминированы
/// по времени внутри одной сессии.
/// </para>
/// <para>
/// <see cref="TrackSnapshot"/> вызывается из полёта с частотой кадра, но реально обновляет
/// координаты и пишет переходы не чаще двух раз в секунду. Журнал не влияет на симуляцию:
/// он только читает снимок и формирует строки.
/// </para>
/// </remarks>
public static class DiagnosticsRuntime
{
    private const double TrackIntervalSeconds = 0.5;
    private const int ContextFieldLimit = 8;

    private static readonly object Gate = new();
    private static DiagnosticJournal? _journal;
    private static bool _initialized;
    private static long _startTicks = -1;
    private static double _nextTrackSeconds;

    private static int _lastGalaxyIndex = -1;
    private static int _lastSystemIndex = -1;
    private static ulong _lastWorldSeed;
    private static bool _lastDocked;
    private static bool _lastOutside;
    private static LandingPhase _lastLanding = LandingPhase.None;

    /// <summary>
    /// Функция координат мира для полёта; возвращает названия системы/планеты из модели.
    /// </summary>
    public static Func<SimulationSnapshot, DiagnosticCoordinates>? CoordinatesProvider { get; set; }

    /// <summary>
    /// Дополнительные поля системной информации (seed, digest v9, тик) от активного полёта.
    /// </summary>
    public static Func<IReadOnlyList<KeyValuePair<string, string>>>? SystemInfoProvider { get; set; }

    /// <summary>Единый журнал сессии.</summary>
    public static DiagnosticJournal Journal
    {
        get
        {
            Initialize();
            return _journal!;
        }
    }

    /// <summary>Время журнала: секунды uptime с момента инициализации.</summary>
    public static double NowSeconds
    {
        get
        {
            long now = (long)Time.GetTicksMsec();
            return _startTicks < 0 ? 0.0 : Math.Max(0.0, (now - _startTicks) / 1000.0);
        }
    }

    /// <summary>
    /// Создаёт журнал и подписывает <see cref="Log"/> на него. Повторный вызов ничего не делает.
    /// </summary>
    public static void Initialize()
    {
        lock (Gate)
        {
            if (_initialized)
            {
                return;
            }

            _startTicks = (long)Time.GetTicksMsec();
            _journal = new DiagnosticJournal(DiagnosticJournal.DefaultCapacity, () => NowSeconds);
            Log.AddSink(new DiagnosticLogSink(_journal));
            _initialized = true;
        }

        _journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "Диагностический журнал запущен.",
            context: BaseSystemInfo());
    }

    /// <summary>
    /// Обновляет координаты журнала и записывает ключевые переходы: смена системы, стыковка,
    /// посадка/взлёт, выход на поверхность и возвращение.
    /// </summary>
    /// <param name="snapshot">Последний снимок мира или <see langword="null"/>.</param>
    public static void TrackSnapshot(SimulationSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        double now = NowSeconds;
        if (now < _nextTrackSeconds)
        {
            return;
        }

        _nextTrackSeconds = now + TrackIntervalSeconds;
        DiagnosticCoordinates coordinates = CoordinatesProvider?.Invoke(snapshot)
            ?? FallbackCoordinates(snapshot);
        Journal.CurrentCoordinates = coordinates;

        if (_lastWorldSeed == 0UL)
        {
            _lastWorldSeed = snapshot.WorldSeed;
            _lastGalaxyIndex = snapshot.GalaxyIndex;
            _lastSystemIndex = snapshot.SystemIndex;
            _lastDocked = snapshot.DockedStation;
            _lastOutside = snapshot.Expedition.Outside;
            _lastLanding = snapshot.Landing.Phase;
            return;
        }

        if (snapshot.WorldSeed != _lastWorldSeed)
        {
            _lastWorldSeed = snapshot.WorldSeed;
            Journal.Append(
                DiagnosticCategory.Game,
                DiagnosticLevel.Info,
                "Смена мира: новый сид.",
                coordinates,
                WorldContext(snapshot));
        }

        if (snapshot.GalaxyIndex != _lastGalaxyIndex || snapshot.SystemIndex != _lastSystemIndex)
        {
            _lastGalaxyIndex = snapshot.GalaxyIndex;
            _lastSystemIndex = snapshot.SystemIndex;
            Journal.Append(
                DiagnosticCategory.Game,
                DiagnosticLevel.Info,
                "Смена системы.",
                coordinates,
                WorldContext(snapshot));
        }

        if (snapshot.DockedStation != _lastDocked)
        {
            _lastDocked = snapshot.DockedStation;
            Journal.Append(
                DiagnosticCategory.Game,
                DiagnosticLevel.Info,
                snapshot.DockedStation ? "Стыковка со станцией." : "Отстыковка от станции.",
                coordinates,
                WorldContext(snapshot));
        }

        if (snapshot.Landing.Phase != _lastLanding)
        {
            string message = TransitionMessage(_lastLanding, snapshot.Landing.Phase);
            _lastLanding = snapshot.Landing.Phase;
            if (message.Length > 0)
            {
                Journal.Append(
                    DiagnosticCategory.Game,
                    DiagnosticLevel.Info,
                    message,
                    coordinates,
                    WorldContext(snapshot));
            }
        }

        if (snapshot.Expedition.Outside != _lastOutside)
        {
            _lastOutside = snapshot.Expedition.Outside;
            Journal.Append(
                DiagnosticCategory.Game,
                DiagnosticLevel.Info,
                snapshot.Expedition.Outside
                    ? "Вылазка: выход на поверхность."
                    : "Вылазка завершена: возвращение на корабль.",
                coordinates,
                WorldContext(snapshot));
        }
    }

    /// <summary>Записывает явное событие сохранения/загрузки от полёта или хаба.</summary>
    /// <param name="message">Русское сообщение.</param>
    /// <param name="level">Уровень важности.</param>
    /// <param name="details">Дополнительная деталь (слот, причина) или <see langword="null"/>.</param>
    public static void RecordSave(
        string message,
        DiagnosticLevel level = DiagnosticLevel.Info,
        string? details = null)
    {
        var context = new List<KeyValuePair<string, string>>(1);
        if (!string.IsNullOrWhiteSpace(details))
        {
            context.Add(new KeyValuePair<string, string>("детали", details));
        }

        Journal.Append(DiagnosticCategory.Save, level, message, context: context);
    }

    /// <summary>
    /// Записывает снимок системной информации по кнопке «Система»: версия, ОС, GPU, память,
    /// seed мира, тик и digest v9 (если полёт предоставил их).
    /// </summary>
    public static void RecordSystemInfo()
    {
        Journal.Append(
            DiagnosticCategory.Game,
            DiagnosticLevel.Info,
            "Системная информация.",
            context: CollectSystemInfo());
    }

    /// <summary>Собирает системную информацию: базовую среду плюс поля активного полёта.</summary>
    /// <returns>Поля key=value в стабильном порядке.</returns>
    public static IReadOnlyList<KeyValuePair<string, string>> CollectSystemInfo()
    {
        var fields = new List<KeyValuePair<string, string>>(BaseSystemInfo());
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < fields.Count; i++)
        {
            seen.Add(fields[i].Key);
        }

        IReadOnlyList<KeyValuePair<string, string>> extra = SystemInfoProvider?.Invoke()
            ?? Array.Empty<KeyValuePair<string, string>>();
        for (int i = 0; i < extra.Count && fields.Count < 32; i++)
        {
            KeyValuePair<string, string> pair = extra[i];
            if (!string.IsNullOrWhiteSpace(pair.Key) && seen.Add(pair.Key))
            {
                fields.Add(pair);
            }
        }

        return fields;
    }

    /// <summary>
    /// Сбрасывает отслеживание мира (например, при выходе в меню), чтобы следующий полёт
    /// снова записал стартовое состояние.
    /// </summary>
    public static void ResetWorldTracking()
    {
        _lastWorldSeed = 0UL;
        _lastGalaxyIndex = -1;
        _lastSystemIndex = -1;
        _lastDocked = false;
        _lastOutside = false;
        _lastLanding = LandingPhase.None;
        Journal.CurrentCoordinates = DiagnosticCoordinates.Empty;
    }

    private static IReadOnlyList<KeyValuePair<string, string>> WorldContext(SimulationSnapshot snapshot)
    {
        var context = new List<KeyValuePair<string, string>>(ContextFieldLimit)
        {
            new("сид", snapshot.WorldSeed.ToString(CultureInfo.InvariantCulture)),
            new("тик", snapshot.Tick.ToString(CultureInfo.InvariantCulture)),
            new("время_с", snapshot.SimTime.ToString("0.0", CultureInfo.InvariantCulture)),
        };

        if (!string.IsNullOrWhiteSpace(snapshot.StationName))
        {
            context.Add(new KeyValuePair<string, string>("станция", snapshot.StationName));
        }

        return context;
    }

    private static DiagnosticCoordinates FallbackCoordinates(SimulationSnapshot snapshot)
    {
        string? planet = snapshot.DockedStation && !string.IsNullOrWhiteSpace(snapshot.StationName)
            ? snapshot.StationName
            : snapshot.Landing.BodyIndex >= 0
                ? "тело #" + snapshot.Landing.BodyIndex.ToString(CultureInfo.InvariantCulture)
                : null;

        return new DiagnosticCoordinates(
            snapshot.GalaxyIndex.ToString(CultureInfo.InvariantCulture),
            null,
            string.IsNullOrWhiteSpace(snapshot.SystemName)
                ? "#" + snapshot.SystemIndex.ToString(CultureInfo.InvariantCulture)
                : snapshot.SystemName,
            planet);
    }

    private static string TransitionMessage(LandingPhase from, LandingPhase to) => (from, to) switch
    {
        (LandingPhase.None, LandingPhase.Descent) => "Начата посадка.",
        (LandingPhase.Descent, LandingPhase.Landed) => "Посадка завершена.",
        (LandingPhase.Landed, LandingPhase.Takeoff) => "Начат взлёт.",
        (LandingPhase.Takeoff, LandingPhase.None) => "Взлёт завершён.",
        _ => string.Empty,
    };

    private static IReadOnlyList<KeyValuePair<string, string>> BaseSystemInfo()
    {
        var fields = new List<KeyValuePair<string, string>>(12)
        {
            new("версия", SafeString(ReadVersion)),
            new("движок", SafeString(ReadEngineVersion)),
            new("ОС", SafeString(() => OS.GetName() + " " + OS.GetVersion())),
            new("рендер", SafeString(RenderingServer.GetCurrentRenderingMethod)),
            new("GPU", SafeString(ReadGpu)),
            new("процессор", SafeString(() => OS.GetProcessorCount().ToString(CultureInfo.InvariantCulture))),
            new("память_МБ", SafeString(ReadMemoryMb)),
        };

        return fields;
    }

    private static string ReadVersion()
    {
        try
        {
            return ProjectSettings
                .GetSetting("application/config/version", "0.0.0")
                .AsString();
        }
        catch (Exception)
        {
            return "неизвестно";
        }
    }

    private static string ReadEngineVersion()
    {
        try
        {
            return Engine.GetVersionInfo()["string"].AsString();
        }
        catch (Exception)
        {
            return "неизвестно";
        }
    }

    private static string ReadGpu()
    {
        try
        {
            string vendor = RenderingServer.GetVideoAdapterVendor();
            string adapter = RenderingServer.GetVideoAdapterName();
            return string.IsNullOrWhiteSpace(vendor) ? adapter : vendor + " · " + adapter;
        }
        catch (Exception)
        {
            return "неизвестно";
        }
    }

    private static string ReadMemoryMb()
    {
        try
        {
            Godot.Collections.Dictionary info = OS.GetMemoryInfo();
            if (info.TryGetValue("physical", out Variant physical))
            {
                long bytes = physical.AsInt64();
                return Math.Max(0, bytes / (1024L * 1024L)).ToString(CultureInfo.InvariantCulture);
            }
        }
        catch (Exception)
        {
            // Ниже вернём «неизвестно»: headless/песочница могут не отдавать память.
        }

        return "неизвестно";
    }

    private static string SafeString(Func<string> read)
    {
        try
        {
            string value = read();
            return string.IsNullOrWhiteSpace(value) ? "неизвестно" : value;
        }
        catch (Exception)
        {
            return "неизвестно";
        }
    }
}