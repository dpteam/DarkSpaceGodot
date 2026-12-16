using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Law;

/// <summary>Важность уведомления розыска для HUD (цвет и звук выбирает слой представления).</summary>
public enum WantedNoticeKind
{
    /// <summary>Информация: инцидент записан, но розыск не вырос.</summary>
    Info = 0,

    /// <summary>Хорошая новость: розыск снизился или снят.</summary>
    Good = 1,

    /// <summary>Предупреждение: сканирование, штраф, отказ в стыковке.</summary>
    Warning = 2,

    /// <summary>Опасность: рост уровня, погоня, арест.</summary>
    Danger = 3,
}

/// <summary>Готовое уведомление розыска для ленты HUD/тостов.</summary>
public sealed class WantedSessionNotice
{
    /// <summary>Важность.</summary>
    public WantedNoticeKind Kind { get; }

    /// <summary>Готовый текст.</summary>
    public string Text { get; }

    internal WantedSessionNotice(WantedNoticeKind kind, string text)
    {
        Kind = kind;
        Text = text;
    }
}

/// <summary>Действие игрока, которое может привести к розыску (триггеры представления).</summary>
public enum WantedPlayerAction
{
    /// <summary>Выстрел на станции/в доке.</summary>
    StationWeaponFire = 0,

    /// <summary>Попадание в гражданского NPC.</summary>
    StationNpcHit = 1,

    /// <summary>Убийство NPC.</summary>
    StationNpcKilled = 2,

    /// <summary>Нападение на охрану.</summary>
    GuardAssault = 3,

    /// <summary>Кража груза/имущества на станции.</summary>
    CargoTheft = 4,

    /// <summary>Найденная контрабанда при досмотре.</summary>
    ContrabandFound = 5,

    /// <summary>Пиратство: нападение на гражданский корабль в космосе.</summary>
    PiracyAttack = 6,

    /// <summary>Несанкционированная стыковка/проникновение.</summary>
    UnauthorizedDocking = 7,
}

/// <summary>Решение о стыковке: разрешено или отказ с понятной причиной.</summary>
public sealed class WantedDockDecision
{
    /// <summary>Разрешена ли стыковка.</summary>
    public bool Allowed { get; }

    /// <summary>Причина отказа для UI; пустая строка, если стыковка разрешена.</summary>
    public string Reason { get; }

    internal WantedDockDecision(bool allowed, string reason)
    {
        Allowed = allowed;
        Reason = reason;
    }
}

/// <summary>Детерминированные правила «юрисдикция системы» для локальной сессии розыска.</summary>
public static class WantedSessionRules
{
    /// <summary>
    /// Определяет юрисдикцию системы по мировому сиду: детерминированно, без состояния.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <remarks>
    /// Распределение: фронтир 40 %, корпоративная зона 25 %, столичный мир 15 %,
    /// пиратская гавань 12 %, беззаконие 8 %. Карантин намеренно не выдаётся автоматически:
    /// он приходит только явной сменой юрисдикции.
    /// </remarks>
    public static LawJurisdictionKind JurisdictionFor(ulong worldSeed, int galaxyIndex, int systemIndex)
    {
        ulong root = LawSeeds.Root(worldSeed);
        ulong hash = LawSeeds.For(
            root,
            LawSeedPurpose.ResponsePick,
            LawSeeds.PackSystem(Math.Max(0, galaxyIndex), Math.Max(0, systemIndex)),
            0L,
            0);
        int roll = LawSeeds.Permille(hash);
        if (roll < 400)
        {
            return LawJurisdictionKind.Frontier;
        }

        if (roll < 650)
        {
            return LawJurisdictionKind.Corporate;
        }

        if (roll < 800)
        {
            return LawJurisdictionKind.CoreWorld;
        }

        return roll < 920 ? LawJurisdictionKind.PirateHaven : LawJurisdictionKind.Lawless;
    }
}

/// <summary>
/// Локальная модель розыска на игровую сессию: обёртка над <see cref="WantedSystem"/>, которая
/// принимает игровые секунды, действия игрока (выстрел/попадание/кража/пиратство), кошелёк и
/// контекст места, а наружу отдаёт уведомления и готовую модель UI.
/// </summary>
/// <remarks>
/// <para>
/// Ядро симуляции не меняется: розыск живёт на стороне представления, тикает игровыми секундами
/// (тем же фиксированным шагом, что и мир) и сохраняется отдельным аддитивным блоком сейва.
/// Все броски идут через <see cref="WantedSystem"/> и детерминированы от мирового сида.
/// </para>
/// <para>
/// В сети сессия ведётся локально у каждого клиента: это presentation-состояние, а не часть
/// <c>SimulationSnapshot</c>/digest.
/// </para>
/// </remarks>
public sealed class WantedSession
{
    private readonly List<WantedSessionNotice> _notices = new();
    private readonly WantedSystem _law;

    private double _pendingSeconds;
    private int _galaxyIndex;
    private int _systemIndex;
    private string _location;
    private bool _atStation;

    /// <summary>Система розыска (детерминированное ядро).</summary>
    public WantedSystem Law => _law;

    /// <summary>Мировой сид сессии.</summary>
    public ulong WorldSeed => _law.WorldSeed;

    /// <summary>Последний известный кошелёк игрока в кредитах (используется для цены сброса).</summary>
    public long Credits { get; set; }

    /// <summary>Текущая юрисдикция места.</summary>
    public LawJurisdictionKind Jurisdiction => _law.Jurisdiction;

    /// <summary>Индекс галактики для контекста инцидентов.</summary>
    public int GalaxyIndex => _galaxyIndex;

    /// <summary>Индекс системы для контекста инцидентов.</summary>
    public int SystemIndex => _systemIndex;

    /// <summary>Метка места (станция/сектор), подставляемая в новые доказательства.</summary>
    public string Location => _location;

    /// <summary>Находится ли игрок на станции (влияет на область правонарушения).</summary>
    public bool AtStation => _atStation;

    /// <summary>Считать ли текущее место укрытием (схрон, глубокая пустота) для попытки сброса.</summary>
    public bool InHideout { get; set; }

    /// <summary>Укрытие с учётом скрытности юрисдикции (<see cref="WantedSystem.IsHidden"/>).</summary>
    public bool IsInHideout => InHideout || _law.IsHidden;

    /// <summary>Текущий уровень розыска.</summary>
    public int Level => _law.Level;

    /// <summary>Есть ли активный розыск.</summary>
    public bool HasWanted => _law.Level > 0;

    private WantedSession(WantedSystem law, int galaxyIndex, int systemIndex)
    {
        _law = law;
        _galaxyIndex = Math.Max(0, galaxyIndex);
        _systemIndex = Math.Max(0, systemIndex);
        _location = string.Empty;
        _law.SetJurisdiction(WantedSessionRules.JurisdictionFor(law.WorldSeed, _galaxyIndex, _systemIndex));
    }

    /// <summary>Создаёт новую сессию розыска для системы; юрисдикция выводится из сида.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="standings">Источник фракционных отношений; <see langword="null"/> — нейтральный.</param>
    /// <param name="config">Настройки розыска; <see langword="null"/> — по умолчанию.</param>
    public static WantedSession Create(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        IFactionStandingSource? standings = null,
        WantedConfig? config = null)
    {
        var law = new WantedSystem(worldSeed, config, standings);
        return new WantedSession(law, galaxyIndex, systemIndex);
    }

    /// <summary>Восстанавливает сессию из JSON сохранения; при ошибке возвращает <see langword="false"/>.</summary>
    /// <param name="json">JSON, созданный <see cref="CaptureJson"/>.</param>
    /// <param name="galaxyIndex">Индекс галактики (перекрывает значение из сейва).</param>
    /// <param name="systemIndex">Индекс системы (перекрывает значение из сейва).</param>
    /// <param name="session">Восстановленная сессия или <see langword="null"/>.</param>
    /// <param name="standings">Источник фракционных отношений; <see langword="null"/> — нейтральный.</param>
    /// <param name="config">Настройки розыска; <see langword="null"/> — по умолчанию.</param>
    public static bool TryRestore(
        string? json,
        int galaxyIndex,
        int systemIndex,
        out WantedSession? session,
        IFactionStandingSource? standings = null,
        WantedConfig? config = null)
    {
        session = null;
        if (!WantedSystem.TryReadJson(json, out WantedSystem? law, config) || law is null)
        {
            return false;
        }

        session = new WantedSession(law, galaxyIndex, systemIndex);
        return true;
    }

    /// <summary>Обновляет место и станционный контекст для будущих правонарушений.</summary>
    /// <param name="atStation">Находится ли игрок на станции/в доке.</param>
    /// <param name="location">Метка места (название станции, сектор); может быть пустой.</param>
    public void SetContext(bool atStation, string? location)
    {
        _atStation = atStation;
        _location = (location ?? string.Empty).Trim();
        if (_location.Length > 64)
        {
            _location = _location[..64];
        }
    }

    /// <summary>Переключает систему и пересчитывает юрисдикцию и таймеры сканирования.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="second">Игровая секунда; <see langword="null"/> — текущая секунда сессии.</param>
    public void EnterSystem(int galaxyIndex, int systemIndex, long? second = null)
    {
        _galaxyIndex = Math.Max(0, galaxyIndex);
        _systemIndex = Math.Max(0, systemIndex);
        _law.SetJurisdiction(WantedSessionRules.JurisdictionFor(_law.WorldSeed, _galaxyIndex, _systemIndex), second);
        Push(WantedNoticeKind.Info,
            "Юрисдикция: " + LawCatalog.GetJurisdictionPolicy(_law.Jurisdiction).Title
            + " · розыск остаётся с вами.");
    }

    /// <summary>Продвигает локальные часы розыска на игровой шаг (дробные секунды накапливаются).</summary>
    /// <param name="deltaSeconds">Шаг мира в секундах (≤ 0/NaN/∞ игнорируются).</param>
    public void Advance(double deltaSeconds)
    {
        if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        _pendingSeconds += deltaSeconds;
        long whole = (long)Math.Floor(_pendingSeconds);
        if (whole <= 0)
        {
            return;
        }

        _pendingSeconds -= whole;
        ApplyAdvance(_law.Tick(whole));
    }

    /// <summary>Продвигает часы розыска на целое число секунд (для тестов и отладки).</summary>
    /// <param name="seconds">Число секунд.</param>
    public void AdvanceSeconds(long seconds)
    {
        if (seconds <= 0)
        {
            return;
        }

        ApplyAdvance(_law.Tick(seconds));
    }

    /// <summary>Записывает правонарушение игрока и ставит уведомления в очередь.</summary>
    /// <param name="action">Действие игрока.</param>
    /// <returns>Результат записи инцидента.</returns>
    /// <remarks>
    /// Станционные действия используют правила <see cref="WantedSystem.ApplyStationIncident"/>
    /// (паника, охрана, штраф), космические — <see cref="WantedSystem.ReportIncident"/>.
    /// </remarks>
    public WantedIncidentResult ReportPlayerAction(WantedPlayerAction action)
    {
        WantedIncidentResult result;
        switch (action)
        {
            case WantedPlayerAction.StationWeaponFire:
                result = ApplyStation(StationIncidentKind.WeaponDischarged);
                break;
            case WantedPlayerAction.StationNpcHit:
                result = ApplyStation(StationIncidentKind.NpcHit);
                break;
            case WantedPlayerAction.StationNpcKilled:
                result = ApplyStation(StationIncidentKind.NpcKilled);
                break;
            case WantedPlayerAction.GuardAssault:
                result = ApplyStation(StationIncidentKind.GuardAssault);
                break;
            case WantedPlayerAction.ContrabandFound:
                result = ApplyStation(StationIncidentKind.ContrabandFound);
                break;
            case WantedPlayerAction.UnauthorizedDocking:
                result = ApplyStation(StationIncidentKind.UnauthorizedDocking);
                break;
            case WantedPlayerAction.CargoTheft:
                result = ReportSpace(WantedReason.PropertyDamage, witnesses: 2, cameras: 1, scanner: false);
                break;
            case WantedPlayerAction.PiracyAttack:
                result = ReportSpace(WantedReason.Piracy, witnesses: 1, cameras: 1, scanner: true);
                break;
            default:
                result = ReportSpace(WantedReason.Trespassing, witnesses: 1, cameras: 0, scanner: false);
                break;
        }

        ApplyIncidentNotices(result);
        return result;
    }

    /// <summary>Записывает произвольное правонарушение (для будущих систем: оружие, контрабанда, сеть).</summary>
    /// <param name="incident">Описание правонарушения.</param>
    /// <returns>Результат записи.</returns>
    public WantedIncidentResult ReportIncident(WantedIncident incident)
    {
        ArgumentNullException.ThrowIfNull(incident);
        WantedIncidentResult result = _law.ReportIncident(incident);
        ApplyIncidentNotices(result);
        return result;
    }

    /// <summary>Проверяет, назрело ли сканирование патрулём, и потребляет его.</summary>
    /// <param name="message">Готовый текст уведомления, если сканирование произошло.</param>
    /// <returns><see langword="true"/>, если патруль сканирует игрока на этой секунде.</returns>
    public bool TryConsumeScan(out string message)
    {
        message = string.Empty;
        if (!_law.TryConsumeScan())
        {
            return false;
        }

        WantedResponsePlan plan = _law.GetResponsePlan();
        string title = LawCatalog.GetLevelRule(plan.Level).Title;
        message = "ПАТРУЛЬ СКАНИРУЕТ ТРАНСПОНДЕР · розыск " + plan.Level.ToString(CultureInfo.InvariantCulture)
            + " «" + title + "» · штраф " + plan.FineDueCredits.ToString("0", CultureInfo.InvariantCulture) + " кр.";
        Push(WantedNoticeKind.Warning, message);
        return true;
    }

    /// <summary>Можно ли пристыковаться к станции по текущему розыску.</summary>
    /// <param name="decision">Решение с причиной отказа.</param>
    /// <returns><see langword="true"/>, если стыковка разрешена.</returns>
    public bool CheckDocking(out WantedDockDecision decision)
    {
        WantedResponsePlan plan = _law.GetResponsePlan();
        if (plan.DockAccess)
        {
            decision = new WantedDockDecision(true, string.Empty);
            return true;
        }

        string reason = WantedUiPolicy.DockRefusalReason(_law.CaptureSnapshot(), plan, _law.Config.MaxLevel);
        decision = new WantedDockDecision(false, reason);
        Push(WantedNoticeKind.Danger, "СТЫКОВКА ЗАПРЕЩЕНА · " + reason);
        return false;
    }

    /// <summary>Пробует сбросить розыск способом; ставит уведомление об итоге.</summary>
    /// <param name="method">Способ сброса.</param>
    /// <param name="amnestyFaction">Фракция для амнистии; <see langword="null"/> — без фракции.</param>
    /// <returns>Итог попытки (включая отказ с причиной).</returns>
    public WantedResetResult TryReset(WantedResetMethod method, FactionId? amnestyFaction = null)
    {
        var context = new WantedResetContext
        {
            Credits = Credits,
            InHideout = IsInHideout,
            HasCleanTransponder = true,
            TargetJurisdiction = LawJurisdictionKind.Frontier,
            Faction = method == WantedResetMethod.Amnesty ? amnestyFaction : null,
        };
        WantedResetResult result = _law.TryReset(method, context);
        if (result.CostCredits > 0)
        {
            Credits = Math.Max(0L, Credits - result.CostCredits);
        }

        WantedNoticeKind kind = result.Status switch
        {
            WantedResetStatus.Applied => WantedNoticeKind.Good,
            WantedResetStatus.Failed => WantedNoticeKind.Danger,
            _ => WantedNoticeKind.Warning,
        };
        Push(kind, "СБРОС РОЗЫСКА: " + result.Message);
        return result;
    }

    /// <summary>Забирает накопленные уведомления (очередь очищается).</summary>
    public IReadOnlyList<WantedSessionNotice> DrainNotices()
    {
        if (_notices.Count == 0)
        {
            return Array.Empty<WantedSessionNotice>();
        }

        var copy = _notices.ToArray();
        _notices.Clear();
        return copy;
    }

    /// <summary>Ставит локальное уведомление в очередь (используется хостом UI).</summary>
    /// <param name="kind">Важность.</param>
    /// <param name="text">Готовый текст.</param>
    public void Push(WantedNoticeKind kind, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _notices.Add(new WantedSessionNotice(kind, text));
    }

    /// <summary>Строит модель экрана/индикаторов розыска для UI.</summary>
    /// <param name="inHideout">Считать ли текущее место укрытием.</param>
    /// <param name="amnestyFaction">Фракция для амнистии; <see langword="null"/> — недоступна.</param>
    public WantedUiModel Describe(bool inHideout = false, FactionId? amnestyFaction = null)
    {
        var input = new WantedUiInput
        {
            Credits = Credits,
            InHideout = inHideout || IsInHideout,
            HasCleanTransponder = true,
            AmnestyFaction = amnestyFaction,
        };
        return WantedUiPolicy.Build(_law, input);
    }

    /// <summary>Сохраняемое JSON-состояние розыска (аддитивный блок сейва).</summary>
    public string CaptureJson() => _law.ToJson();

    private WantedIncidentResult ApplyStation(StationIncidentKind kind)
    {
        var context = new StationIncidentContext
        {
            Jurisdiction = _law.Jurisdiction,
            AuthorityFaction = null,
            VictimFaction = null,
            GalaxyIndex = _galaxyIndex,
            SystemIndex = _systemIndex,
            LocationLabel = _location,
            ExtraWitnesses = _atStation ? 1 : 0,
            ExtraCameras = _atStation ? 1 : 0,
        };
        StationIncidentResult station = _law.ApplyStationIncident(kind, context);
        if (station.GuardSpawnCount > 0 && station.Incident.Status != WantedIncidentStatus.Suppressed)
        {
            Push(WantedNoticeKind.Danger,
                "ОХРАНА: " + station.GuardSpawnCount.ToString(CultureInfo.InvariantCulture)
                + " ед. · " + station.Rule.Description);
        }

        if (station.FineCredits > 0)
        {
            Push(WantedNoticeKind.Warning,
                "Штраф на месте: " + station.FineCredits.ToString("0", CultureInfo.InvariantCulture) + " кр.");
        }

        return station.Incident;
    }

    private WantedIncidentResult ReportSpace(WantedReason reason, int witnesses, int cameras, bool scanner)
    {
        var incident = new WantedIncident
        {
            Reason = reason,
            Jurisdiction = _law.Jurisdiction,
            Area = _atStation ? LawAreaKind.StationDock : LawAreaKind.SystemSpace,
            AuthorityFaction = null,
            VictimFaction = null,
            GalaxyIndex = _galaxyIndex,
            SystemIndex = _systemIndex,
            LocationLabel = _location,
            Witnesses = witnesses,
            Cameras = cameras,
            WitnessKind = witnesses > 0 ? WitnessKind.Pilot : WitnessKind.None,
            ShipScannerConfirmed = scanner,
            FactionReport = false,
        };
        return _law.ReportIncident(incident);
    }

    private void ApplyIncidentNotices(WantedIncidentResult result)
    {
        if (result.Status == WantedIncidentStatus.Suppressed)
        {
            Push(WantedNoticeKind.Info, "Инцидент не записан: " + result.Message);
            return;
        }

        if (result.FineDeltaCredits > 0)
        {
            Push(WantedNoticeKind.Warning,
                "Штраф " + result.FineDeltaCredits.ToString("0", CultureInfo.InvariantCulture) + " кр. · долг "
                + _law.FineDueCredits.ToString("0", CultureInfo.InvariantCulture) + " кр.");
        }

        if (result.NewLevel > result.PreviousLevel)
        {
            WantedLevelRule rule = LawCatalog.GetLevelRule(result.NewLevel);
            Push(WantedNoticeKind.Danger,
                "РОЗЫСК УСИЛЕН: " + result.NewLevel.ToString(CultureInfo.InvariantCulture) + "/"
                + Math.Max(result.NewLevel, _law.Config.MaxLevel).ToString(CultureInfo.InvariantCulture)
                + " «" + rule.Title + "» · " + rule.Description);
        }
        else if (result.Status == WantedIncidentStatus.Mitigated)
        {
            Push(WantedNoticeKind.Info, result.Message);
        }
    }

    private void ApplyAdvance(WantedAdvanceResult result)
    {
        if (result.ReleasedFromPrison)
        {
            Push(WantedNoticeKind.Good, "Срок отбыт: журнал закрыт, вы на свободе.");
            return;
        }

        if (!result.LevelChanged)
        {
            return;
        }

        if (result.Level <= 0)
        {
            Push(WantedNoticeKind.Good, "РОЗЫСК СНЯТ: вы снова чистый. Пока.");
            return;
        }

        WantedLevelRule rule = LawCatalog.GetLevelRule(result.Level);
        Push(WantedNoticeKind.Info,
            "Розыск снизился до " + result.Level.ToString(CultureInfo.InvariantCulture) + "/"
            + Math.Max(result.Level, _law.Config.MaxLevel).ToString(CultureInfo.InvariantCulture)
            + " «" + rule.Title + "».");
    }
}