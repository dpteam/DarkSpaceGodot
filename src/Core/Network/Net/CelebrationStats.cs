using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security;
using System.Text;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Network.Net;

/// <summary>Строка таблицы экипажа для праздничной страницы хоста.</summary>
/// <param name="Slot">Слот игрока (0 — хост).</param>
/// <param name="Name">Отображаемое имя.</param>
/// <param name="Role">Русское название роли.</param>
/// <param name="PingMs">Пинг в миллисекундах (0 — ещё не измерен).</param>
/// <param name="IsHost">Является ли игрок хостом.</param>
/// <param name="Ready">Готовность в лобби.</param>
public sealed record CelebrationPlayerStat(
    int Slot,
    string Name,
    string Role,
    int PingMs,
    bool IsHost,
    bool Ready);

/// <summary>Сериализуемая сводка состояния хостинговой сессии для праздничной страницы.</summary>
/// <param name="HostName">Имя хоста.</param>
/// <param name="RoomCode">Код комнаты (пусто в direct-режиме).</param>
/// <param name="PhaseText">Текущая фаза комнаты.</param>
/// <param name="PlayerCount">Число игроков в комнате.</param>
/// <param name="MaxPlayers">Максимум игроков.</param>
/// <param name="WorldSeed">Мировой сид.</param>
/// <param name="RunIndex">Номер смены.</param>
/// <param name="ObservedAt">Момент формирования сводки.</param>
/// <param name="Uptime">Время работы хоста.</param>
/// <param name="SystemName">Текущая звёздная система.</param>
/// <param name="Tick">Тик симуляции.</param>
/// <param name="SimTimeSeconds">Модельное время симуляции, с.</param>
/// <param name="SpeedModeText">Режим скорости.</param>
/// <param name="Speed">Скорость корабля, AU/с.</param>
/// <param name="Fuel">Остаток топлива.</param>
/// <param name="Credits">Баланс кредитов.</param>
/// <param name="EarnedCredits">Заработано контрактами за смену.</param>
/// <param name="QuotaCredits">Квота смены.</param>
/// <param name="MissionText">Описание активного контракта.</param>
/// <param name="MissionsCompleted">Выполнено контрактов.</param>
/// <param name="MissionsFailed">Провалено контрактов.</param>
/// <param name="Notices">Последние уведомления симуляции.</param>
/// <param name="Players">Игроки комнаты.</param>
/// <param name="PacketsDelivered">Шуточный счётчик доставленных пакетов.</param>
/// <param name="Turns360">Шуточный счётчик разворотов на 360°.</param>
/// <param name="FuelEvaporatedKg">Шуточный объём испарённого топлива, кг.</param>
/// <param name="ArchitectPingMs">Шуточный пинг до Великого Архитектора, мс.</param>
/// <param name="QuotaMoralPercent">Шуточный процент выполнения квоты («морально»).</param>
/// <param name="StationQueues">Шуточное число очередей на станции.</param>
/// <param name="CoffeeCups">Шуточное число чашек кофе на мостике.</param>
/// <param name="UniverseVersion">Версия вселенной.</param>
/// <param name="JokeOfDay">Шутка дня.</param>
public sealed record CelebrationStats(
    string HostName,
    string RoomCode,
    string PhaseText,
    int PlayerCount,
    int MaxPlayers,
    ulong WorldSeed,
    int RunIndex,
    DateTime ObservedAt,
    TimeSpan Uptime,
    string SystemName,
    long Tick,
    double SimTimeSeconds,
    string SpeedModeText,
    double Speed,
    double Fuel,
    double Credits,
    double EarnedCredits,
    double QuotaCredits,
    string MissionText,
    int MissionsCompleted,
    int MissionsFailed,
    IReadOnlyList<string> Notices,
    IReadOnlyList<CelebrationPlayerStat> Players,
    long PacketsDelivered,
    long Turns360,
    double FuelEvaporatedKg,
    int ArchitectPingMs,
    double QuotaMoralPercent,
    int StationQueues,
    int CoffeeCups,
    string UniverseVersion,
    string JokeOfDay);

/// <summary>
/// Строит сводку хостинговой сессии и праздничную HTML-страницу с шуточной статистикой.
/// </summary>
/// <remarks>
/// Шуточные показатели детерминированно выводятся из мирового сида, номера смены и тика
/// симуляции; шутка дня — из сида и календарной даты. Все динамические строки при выводе
/// в HTML экранируются.
/// </remarks>
public static class CelebrationStatsFactory
{
    /// <summary>Версия вселенной, отображаемая на странице.</summary>
    public const string UniverseVersionValue = "0.2.1-Alpha";

    /// <summary>Максимум уведомлений симуляции, попадающих на страницу.</summary>
    public const int MaxNoticesShown = 5;

    /// <summary>Интервал автообновления страницы, секунды.</summary>
    public const int RefreshSeconds = 5;

    private const ulong JokeStatsSalt = 0x5EEDC0DEUL;
    private const long TicksPerDeliveredPacket = 7;
    private const long TicksPerFullTurn = 13;
    private const double FuelEvaporationPerTick = 0.0007;

    private static readonly string[] Jokes =
    {
        "Если корабль взорвался — значит, он просто нашёл себя в новой системе координат.",
        "Топливо не заканчивается. Оно просто переходит в форму твоего удивления.",
        "Великий Архитектор не ошибается. Он тестирует граничные условия.",
        "Квота — это не деньги. Это способ вселенной сказать: «ещё рейс».",
        "Чёрная дыра — это не конец. Это оптимизация маршрута.",
        "Если сомневаешься — добавь дельта-v. Если всё равно сомневаешься — добавь ещё.",
        "Станционный бар работает по квоте. Квота работает по совести. Совесть сегодня выходная.",
        "Пинг до Великого Архитектора не измеряется в миллисекундах. Но мы всё равно измеряем.",
        "Пакет доставлен — хорошо. Пакет потерян — тоже опыт. Главное, чтобы не экипаж.",
        "Автопилот знает дорогу. Дорога об этом не знает. Держитесь за штурвал.",
    };

    /// <summary>
    /// Формирует сводку хостинговой сессии. Снимок симуляции и лобби могут отсутствовать
    /// (например, до старта игры) — тогда используются значения по умолчанию.
    /// </summary>
    /// <param name="hostName">Имя хоста (может быть пустым).</param>
    /// <param name="roomCode">Код комнаты (может быть пустым для direct-режима).</param>
    /// <param name="lobby">Состояние лобби/ростера или <see langword="null"/>.</param>
    /// <param name="snapshot">Последний снимок симуляции или <see langword="null"/>.</param>
    /// <param name="worldSeed">Мировой сид комнаты.</param>
    /// <param name="runIndex">Номер смены.</param>
    /// <param name="startedAt">Момент запуска хостинга.</param>
    /// <param name="now">Текущий момент времени.</param>
    /// <returns>Готовая сводка для отрисовки.</returns>
    public static CelebrationStats Build(
        string? hostName,
        string? roomCode,
        LobbyState? lobby,
        SimulationSnapshot? snapshot,
        ulong worldSeed,
        int runIndex,
        DateTime startedAt,
        DateTime now)
    {
        string safeHostName = string.IsNullOrWhiteSpace(hostName) ? "Хост" : hostName;
        string safeRoomCode = roomCode ?? string.Empty;

        var players = new List<CelebrationPlayerStat>();
        if (lobby is not null && lobby.Players.Count > 0)
        {
            for (int i = 0; i < lobby.Players.Count; i++)
            {
                LobbyPlayerDto player = lobby.Players[i];
                players.Add(new CelebrationPlayerStat(
                    player.Slot,
                    player.Name ?? string.Empty,
                    RoleToRussian(player.Role),
                    player.PingMs,
                    player.IsHost,
                    player.Ready));
            }
        }
        else
        {
            players.Add(new CelebrationPlayerStat(
                NetDefaults.HostSlot,
                safeHostName,
                RoleToRussian(NetRoleParser.ToWire(NetRole.Pilot)),
                0,
                IsHost: true,
                Ready: true));
        }

        int maxPlayers = lobby?.MaxPlayers ?? NetDefaults.MaxPlayers;
        string phaseText = lobby is not null && lobby.Status == RoomPhase.Playing ? "Полёт" : "Лобби";

        long tick = Math.Max(0L, snapshot?.Tick ?? 0L);
        double simTime = snapshot is not null ? Math.Max(0.0, snapshot.SimTime) : 0.0;
        double speed = snapshot?.Speed ?? 0.0;
        double fuel = snapshot?.Fuel ?? 0.0;
        double credits = snapshot?.Credits ?? 0.0;
        double earned = snapshot?.Run?.EarnedCredits ?? 0.0;
        double quota = snapshot?.Run?.QuotaCredits ?? 0.0;
        int missionsCompleted = snapshot?.Run?.MissionsCompleted ?? 0;
        int missionsFailed = snapshot?.Run?.MissionsFailed ?? 0;
        string systemName = snapshot?.SystemName ?? string.Empty;
        string speedModeText = SpeedModeToRussian(snapshot?.SpeedMode ?? FlightSpeedMode.Impulse);
        string missionText = BuildMissionText(snapshot?.Mission);

        var notices = new List<string>();
        if (snapshot?.Notices is { Count: > 0 } sourceNotices)
        {
            int start = Math.Max(0, sourceNotices.Count - MaxNoticesShown);
            for (int i = sourceNotices.Count - 1; i >= start; i--)
            {
                string text = sourceNotices[i]?.Text ?? string.Empty;
                if (text.Length > 0)
                {
                    notices.Add(text);
                }
            }
        }

        ulong statSeed = SeedHelper.Combine(
            worldSeed,
            (ulong)tick,
            (ulong)(uint)Math.Max(0, runIndex));
        var rng = new DeterministicRandom(statSeed, JokeStatsSalt);
        long packetsDelivered = (tick / TicksPerDeliveredPacket) + (missionsCompleted * 3L) + rng.NextLong(0, 37);
        long turns360 = (tick / TicksPerFullTurn) + rng.NextLong(0, 9);
        double fuelEvaporated = Math.Round(
            rng.NextDouble(0.5, 48.0) + (tick * FuelEvaporationPerTick),
            1);
        int architectPing = 900 + rng.NextInt(0, 1200);
        double moralBase = quota > 0.0 ? Math.Min(999.0, earned / quota * 100.0) : 100.0;
        double quotaMoral = Math.Round(moralBase + rng.NextInt(0, 15), 1);
        int stationQueues = rng.NextInt(1, 240);
        int coffeeCups = rng.NextInt(2, 19) + (players.Count * 3);

        TimeSpan uptime = now > startedAt ? now - startedAt : TimeSpan.Zero;

        return new CelebrationStats(
            HostName: safeHostName,
            RoomCode: safeRoomCode,
            PhaseText: phaseText,
            PlayerCount: players.Count,
            MaxPlayers: maxPlayers,
            WorldSeed: worldSeed,
            RunIndex: runIndex,
            ObservedAt: now,
            Uptime: uptime,
            SystemName: systemName,
            Tick: tick,
            SimTimeSeconds: simTime,
            SpeedModeText: speedModeText,
            Speed: speed,
            Fuel: fuel,
            Credits: credits,
            EarnedCredits: earned,
            QuotaCredits: quota,
            MissionText: missionText,
            MissionsCompleted: missionsCompleted,
            MissionsFailed: missionsFailed,
            Notices: notices,
            Players: players,
            PacketsDelivered: packetsDelivered,
            Turns360: turns360,
            FuelEvaporatedKg: fuelEvaporated,
            ArchitectPingMs: architectPing,
            QuotaMoralPercent: quotaMoral,
            StationQueues: stationQueues,
            CoffeeCups: coffeeCups,
            UniverseVersion: UniverseVersionValue,
            JokeOfDay: PickJoke(worldSeed, now));
    }

    /// <summary>
    /// Отрисовывает праздничную HTML-страницу (PS1/CRT-стиль, тёмно-синий/циан/оранжевый,
    /// без внешних ресурсов и скриптов). Все динамические строки экранируются.
    /// </summary>
    /// <param name="stats">Сводка для отрисовки.</param>
    /// <returns>Полный HTML-документ в UTF-8.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    public static string BuildHtml(CelebrationStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        var sb = new StringBuilder(6144);
        sb.Append("<!DOCTYPE html>\n<html lang=\"ru\">\n<head>\n");
        sb.Append("<meta charset=\"utf-8\">\n");
        sb.Append("<meta http-equiv=\"refresh\" content=\"")
            .Append(RefreshSeconds.ToString(CultureInfo.InvariantCulture))
            .Append("\">\n");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        sb.Append("<title>ПРАЗДНИЧНЫЙ ТЕРМИНАЛ ХОСТА</title>\n");
        sb.Append("<style>\n");
        sb.Append(":root{--bg:#050b1e;--panel:#0a1633;--line:#1e3a66;--cyan:#48e6ff;--orange:#ffa040;");
        sb.Append("--dim:#7d9bc7;}\n");
        sb.Append("*{box-sizing:border-box;}\n");
        sb.Append("html,body{margin:0;padding:0;background:var(--bg);color:var(--cyan);");
        sb.Append("font-family:\"Courier New\",\"Lucida Console\",monospace;}\n");
        sb.Append("body{min-height:100vh;padding:24px 16px;background-image:");
        sb.Append("repeating-linear-gradient(0deg,rgba(0,0,0,.25) 0,rgba(0,0,0,.25) 1px,");
        sb.Append("transparent 1px,transparent 3px);}\n");
        sb.Append(".wrap{max-width:920px;margin:0 auto;}\n");
        sb.Append(".term{border:2px solid var(--cyan);background:rgba(6,14,38,.92);padding:18px;");
        sb.Append("box-shadow:0 0 0 2px var(--bg),0 0 24px rgba(72,230,255,.25),");
        sb.Append("inset 0 0 24px rgba(72,230,255,.08);}\n");
        sb.Append("h1{margin:0 0 6px;font-size:22px;letter-spacing:2px;color:var(--orange);");
        sb.Append("text-shadow:2px 2px 0 #6b2d00;text-transform:uppercase;}\n");
        sb.Append(".bar{color:var(--dim);border-bottom:1px dashed var(--line);padding-bottom:10px;");
        sb.Append("margin-bottom:14px;font-size:14px;}\n");
        sb.Append(".bar b{color:var(--cyan);}\n");
        sb.Append("h2{color:var(--orange);font-size:15px;letter-spacing:1px;margin:18px 0 8px;");
        sb.Append("text-transform:uppercase;}\n");
        sb.Append("h2::before{content:\"> \";}\n");
        sb.Append("table{width:100%;border-collapse:collapse;font-size:14px;}\n");
        sb.Append("th,td{border:1px solid var(--line);padding:6px 8px;text-align:left;}\n");
        sb.Append("th{color:var(--dim);background:rgba(30,58,102,.35);font-weight:normal;");
        sb.Append("text-transform:uppercase;font-size:12px;}\n");
        sb.Append("tr.host td{color:var(--orange);}\n");
        sb.Append(".grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(230px,1fr));gap:8px;}\n");
        sb.Append(".card{border:1px solid var(--line);background:rgba(10,22,51,.8);padding:8px 10px;}\n");
        sb.Append(".card .k{color:var(--dim);font-size:12px;display:block;text-transform:uppercase;");
        sb.Append("letter-spacing:1px;}\n");
        sb.Append(".card .v{color:var(--cyan);font-size:15px;overflow-wrap:anywhere;}\n");
        sb.Append(".card.warm .v{color:var(--orange);}\n");
        sb.Append(".joke{border-left:4px solid var(--orange);background:rgba(255,160,64,.08);");
        sb.Append("padding:10px 12px;color:var(--orange);margin-top:10px;overflow-wrap:anywhere;}\n");
        sb.Append("ul.notes{margin:6px 0 0;padding-left:18px;font-size:13px;color:var(--dim);}\n");
        sb.Append("ul.notes li{margin:2px 0;overflow-wrap:anywhere;}\n");
        sb.Append(".foot{margin-top:16px;border-top:1px dashed var(--line);padding-top:10px;");
        sb.Append("color:var(--dim);font-size:12px;display:flex;justify-content:space-between;");
        sb.Append("gap:10px;flex-wrap:wrap;}\n");
        sb.Append(".blink{animation:blink 1.2s steps(2,start) infinite;}\n");
        sb.Append("@keyframes blink{to{visibility:hidden;}}\n");
        sb.Append("</style>\n</head>\n<body>\n<div class=\"wrap\"><div class=\"term\">\n");

        string roomLabel = stats.RoomCode.Length > 0 ? stats.RoomCode : "LAN";
        sb.Append("<h1>Праздничный терминал хоста</h1>\n");
        sb.Append("<div class=\"bar\">Хост: <b>").Append(Escape(stats.HostName)).Append("</b> · Комната: <b>")
            .Append(Escape(roomLabel)).Append("</b> · Игроков: <b>")
            .Append(stats.PlayerCount.ToString(CultureInfo.InvariantCulture)).Append('/')
            .Append(stats.MaxPlayers.ToString(CultureInfo.InvariantCulture)).Append("</b> · Фаза: <b>")
            .Append(Escape(stats.PhaseText)).Append("</b></div>\n");

        AppendPlayers(sb, stats.Players);
        AppendSimulation(sb, stats);
        AppendJokeStats(sb, stats);

        sb.Append("<div class=\"foot\"><span>Автообновление каждые ")
            .Append(RefreshSeconds.ToString(CultureInfo.InvariantCulture))
            .Append(" с · 127.0.0.1 · <span class=\"blink\">▮</span></span><span>")
            .Append(Escape(stats.ObservedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)))
            .Append("</span></div>\n");
        sb.Append("</div></div>\n</body>\n</html>\n");
        return sb.ToString();
    }

    /// <summary>Отрисовывает краткую HTML-страницу для ответа 404.</summary>
    /// <returns>HTML-документ.</returns>
    public static string BuildNotFoundHtml()
    {
        return "<!DOCTYPE html>\n<html lang=\"ru\">\n<head>\n<meta charset=\"utf-8\">\n"
            + "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n"
            + "<title>404</title>\n"
            + "<style>html,body{margin:0;background:#050b1e;color:#48e6ff;"
            + "font-family:\"Courier New\",monospace;}body{padding:24px;}"
            + "h1{color:#ffa040;font-size:20px;}</style>\n</head>\n<body>\n"
            + "<h1>404 · Сектор не найден</h1>\n<p>Такой страницы на этом терминале нет. "
            + "Попробуйте <b>/</b> или <b>/stats</b>.</p>\n</body>\n</html>\n";
    }

    private static void AppendPlayers(StringBuilder sb, IReadOnlyList<CelebrationPlayerStat> players)
    {
        sb.Append("<h2>Экипаж</h2>\n<table>\n<tr><th>Слот</th><th>Имя</th><th>Роль</th>")
            .Append("<th>Пинг</th><th>Статус</th></tr>\n");
        for (int i = 0; i < players.Count; i++)
        {
            CelebrationPlayerStat player = players[i];
            sb.Append(player.IsHost ? "<tr class=\"host\">" : "<tr>");
            sb.Append("<td>").Append(player.Slot.ToString(CultureInfo.InvariantCulture)).Append("</td>");
            sb.Append("<td>").Append(Escape(player.Name)).Append("</td>");
            sb.Append("<td>").Append(Escape(player.Role)).Append("</td>");
            if (player.IsHost)
            {
                sb.Append("<td>—</td>");
            }
            else
            {
                sb.Append("<td>")
                    .Append(player.PingMs > 0
                        ? player.PingMs.ToString(CultureInfo.InvariantCulture) + " мс"
                        : "…")
                    .Append("</td>");
            }

            string status = player.IsHost ? "★ ХОСТ" : (player.Ready ? "ГОТОВ" : "ЖДЁМ");
            sb.Append("<td>").Append(status).Append("</td></tr>\n");
        }

        sb.Append("</table>\n");
    }

    private static void AppendSimulation(StringBuilder sb, CelebrationStats stats)
    {
        sb.Append("<h2>Сводка симуляции</h2>\n<div class=\"grid\">\n");
        AppendCard(sb, "Система", stats.SystemName.Length > 0 ? stats.SystemName : "—", warm: false);
        AppendCard(
            sb,
            "Тик / модельное время",
            stats.Tick.ToString("N0", CultureInfo.InvariantCulture) + " · "
                + FormatDouble(stats.SimTimeSeconds, "0.0") + " с",
            warm: false);
        AppendCard(sb, "Режим скорости", stats.SpeedModeText, warm: false);
        AppendCard(sb, "Скорость", FormatDouble(stats.Speed, "0.000") + " AU/с", warm: false);
        AppendCard(sb, "Топливо", FormatDouble(stats.Fuel, "0.0") + " кг", warm: false);
        AppendCard(sb, "Кредиты", stats.Credits.ToString("N0", CultureInfo.InvariantCulture) + " кр.", warm: true);
        AppendCard(
            sb,
            "Заработано / квота",
            stats.EarnedCredits.ToString("N0", CultureInfo.InvariantCulture) + " / "
                + stats.QuotaCredits.ToString("N0", CultureInfo.InvariantCulture) + " кр.",
            warm: true);
        AppendCard(sb, "Контракт", stats.MissionText, warm: false);
        AppendCard(
            sb,
            "Контракты: выполнено / провалено",
            stats.MissionsCompleted.ToString(CultureInfo.InvariantCulture) + " / "
                + stats.MissionsFailed.ToString(CultureInfo.InvariantCulture),
            warm: false);
        AppendCard(
            sb,
            "Смена / мировой сид",
            "#" + stats.RunIndex.ToString(CultureInfo.InvariantCulture) + " · 0x"
                + stats.WorldSeed.ToString("X16", CultureInfo.InvariantCulture),
            warm: false);
        sb.Append("</div>\n");

        if (stats.Notices.Count > 0)
        {
            sb.Append("<h2>Уведомления</h2>\n<ul class=\"notes\">\n");
            for (int i = 0; i < stats.Notices.Count; i++)
            {
                sb.Append("<li>").Append(Escape(stats.Notices[i])).Append("</li>\n");
            }

            sb.Append("</ul>\n");
        }
    }

    private static void AppendJokeStats(StringBuilder sb, CelebrationStats stats)
    {
        sb.Append("<h2>Шуточная статистика</h2>\n<div class=\"grid\">\n");
        AppendCard(
            sb,
            "Пакетов доставлено",
            stats.PacketsDelivered.ToString("N0", CultureInfo.InvariantCulture),
            warm: false);
        AppendCard(sb, "Потеряно пакетов", "0 (наверное)", warm: true);
        AppendCard(
            sb,
            "Разворотов на 360°",
            stats.Turns360.ToString("N0", CultureInfo.InvariantCulture),
            warm: false);
        AppendCard(
            sb,
            "Топливо, испарённое в атмосфере",
            FormatDouble(stats.FuelEvaporatedKg, "0.0") + " кг",
            warm: false);
        AppendCard(
            sb,
            "Средний пинг до Великого Архитектора",
            stats.ArchitectPingMs.ToString("N0", CultureInfo.InvariantCulture) + " мс",
            warm: false);
        AppendCard(
            sb,
            "Квота выполнена",
            FormatDouble(stats.QuotaMoralPercent, "0.0") + "% (морально)",
            warm: true);
        AppendCard(
            sb,
            "Очередей на станции",
            stats.StationQueues.ToString("N0", CultureInfo.InvariantCulture),
            warm: false);
        AppendCard(
            sb,
            "Чашек кофе на мостике",
            stats.CoffeeCups.ToString("N0", CultureInfo.InvariantCulture),
            warm: false);
        AppendCard(sb, "Версия вселенной", stats.UniverseVersion, warm: false);
        AppendCard(sb, "Сервер работает", FormatUptime(stats.Uptime), warm: false);
        sb.Append("</div>\n");
        sb.Append("<div class=\"joke\"><b>Шутка дня:</b> ").Append(Escape(stats.JokeOfDay)).Append("</div>\n");
    }

    private static void AppendCard(StringBuilder sb, string key, string value, bool warm)
    {
        sb.Append(warm ? "<div class=\"card warm\"><span class=\"k\">" : "<div class=\"card\"><span class=\"k\">")
            .Append(Escape(key))
            .Append("</span><span class=\"v\">")
            .Append(Escape(value))
            .Append("</span></div>\n");
    }

    private static string PickJoke(ulong worldSeed, DateTime now)
    {
        ulong dayNumber = (ulong)((now.Year * 1000) + now.DayOfYear);
        ulong daySeed = SeedHelper.Combine(worldSeed, "holiday-joke", dayNumber);
        var rng = new DeterministicRandom(daySeed);
        return Jokes[rng.NextInt(Jokes.Length)];
    }

    private static string BuildMissionText(MissionState? mission)
    {
        if (mission is null)
        {
            return "Нет активного контракта";
        }

        string type = mission.Offer.Type switch
        {
            MissionType.Delivery => "Доставка",
            MissionType.Survey => "Разведка",
            MissionType.Supply => "Снабжение",
            _ => mission.Offer.Type.ToString(),
        };
        string status = mission.Status switch
        {
            MissionStatus.Accepted => "Принят",
            MissionStatus.InTransit => "В пути",
            MissionStatus.ReadyToReport => "Готов к сдаче",
            MissionStatus.Completed => "Выполнен",
            MissionStatus.Failed => "Провален",
            MissionStatus.Expired => "Просрочен",
            MissionStatus.Abandoned => "Расторгнут",
            _ => "Ожидает",
        };
        return $"{mission.Offer.Title} · {type} · {status} · цель: {mission.Offer.TargetPlanetName}";
    }

    private static string RoleToRussian(string? role)
    {
        if (!NetRoleParser.TryParse(role, out NetRole parsed))
        {
            return string.IsNullOrWhiteSpace(role) ? "Экипаж" : role!;
        }

        return parsed switch
        {
            NetRole.Pilot => "Пилот",
            NetRole.Navigator => "Штурман",
            NetRole.Quartermaster => "Квартирмейстер",
            _ => "Экипаж",
        };
    }

    private static string SpeedModeToRussian(FlightSpeedMode mode)
    {
        return mode switch
        {
            FlightSpeedMode.Supercruise => "Суперкруиз",
            FlightSpeedMode.Cascade => "Каскадёр",
            _ => "Импульс",
        };
    }

    private static string FormatDouble(double value, string format)
        => value.ToString(format, CultureInfo.InvariantCulture);

    private static string FormatUptime(TimeSpan uptime)
    {
        if (uptime < TimeSpan.Zero)
        {
            uptime = TimeSpan.Zero;
        }

        long totalHours = (long)uptime.TotalHours;
        return totalHours.ToString("00", CultureInfo.InvariantCulture) + ":"
            + uptime.Minutes.ToString("00", CultureInfo.InvariantCulture) + ":"
            + uptime.Seconds.ToString("00", CultureInfo.InvariantCulture);
    }

    private static string Escape(string? value)
        => SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;
}
