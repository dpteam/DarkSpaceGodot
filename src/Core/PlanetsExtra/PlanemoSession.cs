using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.PlanetsExtra;

/// <summary>Фильтр отображения планет-сирот на карте системы.</summary>
public enum PlanemoMapFilter
{
    /// <summary>Показывать все планеты-сироты системы.</summary>
    All = 0,

    /// <summary>Только тела на окраине системы.</summary>
    Outskirts = 1,

    /// <summary>Только тела в межзвёздном дрейфе.</summary>
    Drift = 2,

    /// <summary>Только ещё не открытые сканированием.</summary>
    Undiscovered = 3,

    /// <summary>Только заявленные находки (забрана награда или поставлена стоянка).</summary>
    Claimed = 4,
}

/// <summary>Планета-сирота с вычисленной позицией и дистанцией до корабля.</summary>
/// <param name="Instance">Экземпляр планеты-сироты.</param>
/// <param name="Position">Позиция в инерциальной системе, AU.</param>
/// <param name="DistanceAu">Дистанция от корабля, AU.</param>
/// <param name="Discovered">Открыта ли планета сканированием.</param>
/// <param name="Claimed">Заявлена ли находка.</param>
public readonly record struct PlanemoDistance(
    PlanemoInstance Instance,
    Vector3D Position,
    double DistanceAu,
    bool Discovered,
    bool Claimed);

/// <summary>Исход попытки сканирования планеты-сироты.</summary>
public enum PlanemoScanOutcomeKind
{
    /// <summary>В радиусе сканирования нет планеты-сироты.</summary>
    NoTargetInRange = 0,

    /// <summary>Планета-сирота открыта впервые.</summary>
    Discovered = 1,

    /// <summary>Планета-сирота уже была открыта; счётчик сканирований увеличен.</summary>
    Rescanned = 2,
}

/// <summary>Результат сканирования планеты-сироты.</summary>
/// <param name="Kind">Исход сканирования.</param>
/// <param name="Instance">Просканированная планета-сирота или <see langword="null"/>.</param>
/// <param name="Entry">Запись журнала или <see langword="null"/>.</param>
/// <param name="HasSignal">
/// Есть ли на объекте полезный сигнал (результат 50/50). Доступен только после сканирования;
/// что именно лежит на поверхности, остаётся скрытым до заявки.
/// </param>
/// <param name="DistanceAu">Дистанция в момент сканирования, AU.</param>
public sealed record PlanemoScanOutcome(
    PlanemoScanOutcomeKind Kind,
    PlanemoInstance? Instance,
    PlanemoJournalEntry? Entry,
    bool HasSignal,
    double DistanceAu)
{
    /// <summary>Истина, если это первое открытие.</summary>
    public bool IsNewDiscovery => Kind == PlanemoScanOutcomeKind.Discovered;

    /// <summary>Пустой исход «в радиусе никого нет».</summary>
    public static PlanemoScanOutcome NoTarget { get; } =
        new(PlanemoScanOutcomeKind.NoTargetInRange, null, null, false, double.PositiveInfinity);
}

/// <summary>Исход попытки заявки находки планеты-сироты.</summary>
public enum PlanemoClaimOutcomeKind
{
    /// <summary>В радиусе заявки нет планеты-сироты.</summary>
    NoTargetInRange = 0,

    /// <summary>Объект найден, но ещё не просканирован.</summary>
    NotDiscovered = 1,

    /// <summary>На объект нельзя сесть (например, субкоричневый карлик).</summary>
    NotLandable = 2,

    /// <summary>Находка уже заявлена ранее.</summary>
    AlreadyClaimed = 3,

    /// <summary>Находка заявлена сейчас.</summary>
    Claimed = 4,
}

/// <summary>Забранная находка планеты-сироты с производными наградами.</summary>
/// <param name="Id">Идентификатор экземпляра.</param>
/// <param name="Outcome">Итог 50/50: находка или пустышка.</param>
/// <param name="RewardKind">Тип награды (для пустышки <see cref="PlanemoRewardKind.None"/>).</param>
/// <param name="RewardText">Лорный текст награды/предупреждения.</param>
/// <param name="RewardQuantity">Количество единиц лута.</param>
/// <param name="RewardItemId">Идентификатор предмета из <c>ItemDefs</c> (0 — прямого предмета нет).</param>
/// <param name="Research">Отчёт об исследовательской ценности.</param>
/// <param name="Contract">Предложение контракта или <see langword="null"/>.</param>
/// <param name="BaseSite">Стоянка для заявленной сажаемой находки или <see langword="null"/>.</param>
public sealed record PlanemoClaim(
    ulong Id,
    PlanemoOutcome Outcome,
    PlanemoRewardKind RewardKind,
    string RewardText,
    int RewardQuantity,
    int RewardItemId,
    PlanemoResearchReport Research,
    PlanemoContractOffer? Contract,
    PlanemoBaseSite? BaseSite)
{
    /// <summary>Есть ли полезная находка (не пустышка).</summary>
    public bool HasPayload => Outcome == PlanemoOutcome.Payload;
}

/// <summary>Результат попытки заявки находки планеты-сироты.</summary>
/// <param name="Kind">Исход заявки.</param>
/// <param name="Instance">Планета-сирота или <see langword="null"/>.</param>
/// <param name="Claim">Забранная находка или <see langword="null"/>.</param>
/// <param name="Entry">Обновлённая запись журнала или <see langword="null"/>.</param>
/// <param name="DistanceAu">Дистанция в момент заявки, AU.</param>
/// <param name="Reason">Короткая русская причина отказа для HUD.</param>
public sealed record PlanemoClaimOutcome(
    PlanemoClaimOutcomeKind Kind,
    PlanemoInstance? Instance,
    PlanemoClaim? Claim,
    PlanemoJournalEntry? Entry,
    double DistanceAu,
    string Reason)
{
    /// <summary>Истина, если находка заявлена именно сейчас.</summary>
    public bool IsClaimed => Kind == PlanemoClaimOutcomeKind.Claimed;

    /// <summary>Пустой исход «в радиусе никого нет».</summary>
    public static PlanemoClaimOutcome NoTarget { get; } =
        new(PlanemoClaimOutcomeKind.NoTargetInRange, null, null, null, double.PositiveInfinity, "РЯДОМ НЕТ ПЛАНЕТ-СИРОТ");
}

/// <summary>
/// Чистая сессия планет-сирот: текущая система, журнал открытий и операции скана/заявки.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от движка и часов реального времени: все операции детерминированы и
/// используют только переданные позицию корабля, игровое время и производные сиды модуля.
/// Генерация выполняется через <see cref="PlanemoGenerator.GenerateSystem"/>, журнал открытий
/// хранится в <see cref="Journal"/> и сериализуется в JSON через <see cref="PlanemoJournal.ToJson"/>.
/// </para>
/// <para>
/// Сканирование показывает только наличие сигнала (итог 50/50), а содержимое находки выдаётся
/// при заявке (<see cref="TryClaimNearest"/>): так планета-сирота остаётся «сюрпризом» и после скана.
/// Сессия не меняет <c>SimulationSnapshot</c>, golden-снимок и сейв мира.
/// </para>
/// </remarks>
public sealed class PlanemoSession
{
    /// <summary>Радиус сканирования планеты-сироты по умолчанию, AU.</summary>
    public const double ScanRadiusAu = 0.05;

    /// <summary>Радиус заявки находки по умолчанию, AU.</summary>
    public const double ClaimRadiusAu = 0.05;

    private readonly List<PlanemoInstance> _system = new();
    private bool _hasWorld;
    private ulong _worldSeed;
    private int _galaxyIndex = -1;
    private int _systemIndex = -1;

    /// <summary>Журнал открытий и заявок (переживает смену системы в рамках мира).</summary>
    public PlanemoJournal Journal { get; private set; } = new();

    /// <summary>Задан ли мировой сид сессии.</summary>
    public bool HasWorld => _hasWorld;

    /// <summary>Мировой сид текущей сессии.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Индекс галактики загруженной системы (или −1).</summary>
    public int GalaxyIndex => _galaxyIndex;

    /// <summary>Индекс загруженной системы (или −1).</summary>
    public int SystemIndex => _systemIndex;

    /// <summary>Планеты-сироты загруженной системы в порядке генерации.</summary>
    public IReadOnlyList<PlanemoInstance> Planemos => _system;

    /// <summary>Число планет-сирот в загруженной системе.</summary>
    public int Count => _system.Count;

    /// <summary>Полностью сбрасывает сессию: журнал и загруженную систему.</summary>
    public void Reset()
    {
        _system.Clear();
        _hasWorld = false;
        _worldSeed = 0UL;
        _galaxyIndex = -1;
        _systemIndex = -1;
        Journal = new PlanemoJournal();
    }

    /// <summary>Сбрасывает журнал и систему и задаёт новый мировой сид.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public void Reset(ulong worldSeed)
    {
        Reset();
        _hasWorld = true;
        _worldSeed = worldSeed;
    }

    /// <summary>Заменяет журнал (загрузка сейва) без сброса сида.</summary>
    /// <param name="journal">Восстановленный журнал.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="journal"/> равен <see langword="null"/>.</exception>
    public void RestoreJournal(PlanemoJournal journal)
    {
        ArgumentNullException.ThrowIfNull(journal);
        Journal = journal;
    }

    /// <summary>
    /// Загружает (или пересчитывает) планеты-сироты системы. Журнал сохраняется, если мировой
    /// сид не изменился; при смене сида мира журнал сбрасывается.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public void LoadSystem(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        PlanetsExtraConfig? config = null)
    {
        if (_hasWorld && _worldSeed != worldSeed)
        {
            Reset();
        }

        // Сначала считаем список (он может бросить исключение), затем меняем состояние сессии.
        IReadOnlyList<PlanemoInstance> generated =
            PlanemoGenerator.GenerateSystem(worldSeed, galaxyIndex, systemIndex, config);
        _system.Clear();
        for (int i = 0; i < generated.Count; i++)
        {
            _system.Add(generated[i]);
        }

        _hasWorld = true;
        _worldSeed = worldSeed;
        _galaxyIndex = galaxyIndex;
        _systemIndex = systemIndex;
    }

    /// <summary>Открыта ли планета-сирота с заданным идентификатором.</summary>
    /// <param name="planemoId">Идентификатор экземпляра.</param>
    public bool IsDiscovered(ulong planemoId) => Journal.IsDiscovered(planemoId);

    /// <summary>Заявлена ли находка с заданным идентификатором.</summary>
    /// <param name="planemoId">Идентификатор экземпляра.</param>
    public bool IsClaimed(ulong planemoId) => Journal.IsClaimed(planemoId);

    /// <summary>Возвращает планету-сироту по идентификатору среди загруженной системы.</summary>
    /// <param name="planemoId">Идентификатор экземпляра.</param>
    public PlanemoInstance? FindById(ulong planemoId)
    {
        for (int i = 0; i < _system.Count; i++)
        {
            if (_system[i].Id == planemoId)
            {
                return _system[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает снимки планет-сирот системы с текущими флагами журнала.</summary>
    public IReadOnlyList<PlanemoSnapshot> ToSnapshots()
    {
        var result = new List<PlanemoSnapshot>(_system.Count);
        for (int i = 0; i < _system.Count; i++)
        {
            PlanemoInstance item = _system[i];
            PlanemoJournalEntry? entry = Journal.GetEntry(item.Id);
            result.Add(new PlanemoSnapshot
            {
                Planemo = item,
                Discovered = entry is not null,
                Claimed = entry?.Claimed ?? false,
                FirstSeenGameSecond = entry?.FirstSeenGameSecond ?? 0L,
            });
        }

        return result;
    }

    /// <summary>Проверяет, проходит ли планета-сирота фильтр карты.</summary>
    /// <param name="item">Экземпляр планеты-сироты.</param>
    /// <param name="journal">Журнал открытий (может быть <see langword="null"/> — тогда всё считается неоткрытым).</param>
    /// <param name="filter">Режим фильтра.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="item"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если режим фильтра неизвестен.</exception>
    public static bool MatchesFilter(PlanemoInstance item, PlanemoJournal? journal, PlanemoMapFilter filter)
    {
        ArgumentNullException.ThrowIfNull(item);
        RequireFilter(filter);
        return filter switch
        {
            PlanemoMapFilter.All => true,
            PlanemoMapFilter.Outskirts => item.Anchor == PlanemoAnchor.SystemOutskirts,
            PlanemoMapFilter.Drift => item.Anchor == PlanemoAnchor.InterstellarDrift,
            PlanemoMapFilter.Undiscovered => journal is null || !journal.IsDiscovered(item.Id),
            PlanemoMapFilter.Claimed => journal is not null && journal.IsClaimed(item.Id),
            _ => false,
        };
    }

    /// <summary>Фильтрует список планет-сирот, сохраняя порядок.</summary>
    /// <param name="items">Исходный список.</param>
    /// <param name="journal">Журнал открытий для фильтров открытия/заявки.</param>
    /// <param name="filter">Режим фильтра.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="items"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если режим фильтра неизвестен.</exception>
    public static IReadOnlyList<PlanemoInstance> ApplyFilter(
        IReadOnlyList<PlanemoInstance> items,
        PlanemoJournal? journal,
        PlanemoMapFilter filter)
    {
        ArgumentNullException.ThrowIfNull(items);
        RequireFilter(filter);
        var result = new List<PlanemoInstance>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            if (MatchesFilter(items[i], journal, filter))
            {
                result.Add(items[i]);
            }
        }

        return result;
    }

    /// <summary>
    /// Возвращает планеты-сироты системы, прошедшие фильтр и отсортированные по дистанции
    /// (при равенстве — по возрастанию идентификатора).
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="filter">Режим фильтра карты.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время или фильтр некорректны.</exception>
    public IReadOnlyList<PlanemoDistance> RankByDistance(
        Vector3D shipPosition,
        double timeSeconds,
        PlanemoMapFilter filter = PlanemoMapFilter.All)
    {
        RequireFilter(filter);
        var ranked = new List<PlanemoDistance>(_system.Count);
        for (int i = 0; i < _system.Count; i++)
        {
            PlanemoInstance item = _system[i];
            if (!MatchesFilter(item, Journal, filter))
            {
                continue;
            }

            Vector3D position = item.PositionAt(timeSeconds);
            double distance = (position - shipPosition).Length;
            ranked.Add(new PlanemoDistance(
                item,
                position,
                distance,
                Journal.IsDiscovered(item.Id),
                Journal.IsClaimed(item.Id)));
        }

        ranked.Sort(CompareByDistance);
        return ranked;
    }

    /// <summary>
    /// Находит ближайшую планету-сироту в радиусе сканирования; неоткрытые имеют приоритет
    /// над уже открытыми, чтобы повторное нажатие не мешало открыть новую находку.
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="scanRadiusAu">Радиус сканирования, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время или радиус некорректны.</exception>
    public PlanemoDistance? FindScanCandidate(
        Vector3D shipPosition,
        double timeSeconds,
        double scanRadiusAu = ScanRadiusAu)
    {
        RequireRadius(scanRadiusAu, nameof(scanRadiusAu));
        PlanemoDistance? best = null;
        for (int i = 0; i < _system.Count; i++)
        {
            PlanemoDistance candidate = BuildDistance(_system[i], shipPosition, timeSeconds);
            if (candidate.DistanceAu > scanRadiusAu)
            {
                continue;
            }

            if (best is null || CompareScanCandidates(candidate, best.Value) < 0)
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// Сканирует ближайшую планету-сироту в радиусе и записывает открытие в журнал.
    /// Показывает только наличие сигнала: что именно лежит на поверхности, станет ясно при заявке.
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="simTime">Игровое время, с (неотрицательное).</param>
    /// <param name="scanRadiusAu">Радиус сканирования, AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время или радиус некорректны.</exception>
    public PlanemoScanOutcome TryScanNearest(
        Vector3D shipPosition,
        double simTime,
        double scanRadiusAu = ScanRadiusAu)
    {
        PlanemoDistance? candidate = FindScanCandidate(shipPosition, simTime, scanRadiusAu);
        if (candidate is not { } target)
        {
            return PlanemoScanOutcome.NoTarget;
        }

        return ScanResolved(target, simTime);
    }

    /// <summary>Сканирует конкретную планету-сироту, если она в радиусе сканирования.</summary>
    /// <param name="instance">Экземпляр планеты-сироты.</param>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="simTime">Игровое время, с (неотрицательное).</param>
    /// <param name="scanRadiusAu">Радиус сканирования, AU.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время или радиус некорректны.</exception>
    public PlanemoScanOutcome TryScan(
        PlanemoInstance instance,
        Vector3D shipPosition,
        double simTime,
        double scanRadiusAu = ScanRadiusAu)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireRadius(scanRadiusAu, nameof(scanRadiusAu));
        PlanemoDistance target = BuildDistance(instance, shipPosition, simTime);
        return target.DistanceAu > scanRadiusAu
            ? PlanemoScanOutcome.NoTarget
            : ScanResolved(target, simTime);
    }

    /// <summary>
    /// Находит ближайшую не заявленную планету-сироту в радиусе заявки.
    /// Приоритет: сначала открытые, затем ближайшие.
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="claimRadiusAu">Радиус заявки, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время или радиус некорректны.</exception>
    public PlanemoDistance? FindClaimCandidate(
        Vector3D shipPosition,
        double timeSeconds,
        double claimRadiusAu = ClaimRadiusAu)
    {
        RequireRadius(claimRadiusAu, nameof(claimRadiusAu));
        PlanemoDistance? best = null;
        for (int i = 0; i < _system.Count; i++)
        {
            PlanemoDistance candidate = BuildDistance(_system[i], shipPosition, timeSeconds);
            if (candidate.DistanceAu > claimRadiusAu)
            {
                continue;
            }

            if (best is null || CompareClaimCandidates(candidate, best.Value) < 0)
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// Заявляет ближайшую находку в радиусе: выдаёт награду 50/50, исследовательский отчёт,
    /// контракт и стоянку и фиксирует это в журнале. Требует предварительного сканирования.
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="simTime">Игровое время, с (неотрицательное).</param>
    /// <param name="claimRadiusAu">Радиус заявки, AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время или радиус некорректны.</exception>
    public PlanemoClaimOutcome TryClaimNearest(
        Vector3D shipPosition,
        double simTime,
        double claimRadiusAu = ClaimRadiusAu)
    {
        PlanemoDistance? candidate = FindClaimCandidate(shipPosition, simTime, claimRadiusAu);
        if (candidate is not { } target)
        {
            return PlanemoClaimOutcome.NoTarget;
        }

        PlanemoInstance instance = target.Instance;
        if (!Journal.IsDiscovered(instance.Id))
        {
            return new PlanemoClaimOutcome(
                PlanemoClaimOutcomeKind.NotDiscovered,
                instance,
                null,
                null,
                target.DistanceAu,
                "СНАЧАЛА ПРОСКАНИРУЙТЕ ОБЪЕКТ (Z)");
        }

        if (!instance.IsLandable)
        {
            return new PlanemoClaimOutcome(
                PlanemoClaimOutcomeKind.NotLandable,
                instance,
                null,
                Journal.GetEntry(instance.Id),
                target.DistanceAu,
                "ПОСАДКА НЕВОЗМОЖНА: У ОБЪЕКТА НЕТ ПОВЕРХНОСТИ");
        }

        if (Journal.IsClaimed(instance.Id))
        {
            return new PlanemoClaimOutcome(
                PlanemoClaimOutcomeKind.AlreadyClaimed,
                instance,
                null,
                Journal.GetEntry(instance.Id),
                target.DistanceAu,
                "НАХОДКА УЖЕ ЗАЯВЛЕНА");
        }

        long second = GameSecond(simTime);
        bool payload = instance.HasPayload;
        PlanemoResearchReport research = PlanemoSurvey.Research(_worldSeed, instance);
        PlanemoContractOffer? contract = payload ? PlanemoSurvey.Contract(_worldSeed, instance) : null;
        PlanemoBaseSite? baseSite = payload ? PlanemoSurvey.BaseSite(_worldSeed, instance) : null;
        PlanemoJournalEntry entry = Journal.RecordClaim(
            instance,
            second,
            researchRecorded: payload && research.IsWorthPublishing,
            contractRecorded: contract is not null,
            baseRecorded: baseSite is not null);
        var claim = new PlanemoClaim(
            instance.Id,
            instance.Outcome,
            payload ? instance.RewardKind : PlanemoRewardKind.None,
            payload ? instance.RewardText : string.Empty,
            payload ? instance.RewardQuantity : 0,
            payload ? instance.RewardItemId : 0,
            research,
            contract,
            baseSite);
        return new PlanemoClaimOutcome(
            PlanemoClaimOutcomeKind.Claimed,
            instance,
            claim,
            entry,
            target.DistanceAu,
            string.Empty);
    }

    /// <summary>Сериализует журнал открытий сессии в детерминированный JSON.</summary>
    public string ExportJson() => Journal.ToJson();

    /// <summary>
    /// Восстанавливает сессию из JSON журнала и заново строит планеты-сироты системы по сиду.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="json">JSON журнала, полученный из <see cref="ExportJson"/>.</param>
    /// <param name="config">Настройки генерации; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Сессия с восстановленным журналом и загруженной системой.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="System.IO.InvalidDataException">Если JSON журнала повреждён или несовместим.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы системы некорректны.</exception>
    public static PlanemoSession FromJson(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        string json,
        PlanetsExtraConfig? config = null)
    {
        PlanemoJournal journal = PlanemoJournal.FromJson(json);
        var session = new PlanemoSession { Journal = journal };
        session.LoadSystem(worldSeed, galaxyIndex, systemIndex, config);
        return session;
    }

    /// <summary>Преобразует игровое время в неотрицательную целую секунду журнала.</summary>
    /// <param name="simTime">Игровое время, с.</param>
    public static long GameSecond(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime <= 0.0)
        {
            return 0L;
        }

        double rounded = Math.Floor(simTime);
        return rounded >= long.MaxValue ? long.MaxValue : (long)rounded;
    }

    private PlanemoScanOutcome ScanResolved(PlanemoDistance target, double simTime)
    {
        (bool isNew, int _) = Journal.RecordScan(target.Instance, GameSecond(simTime));
        PlanemoJournalEntry? entry = Journal.GetEntry(target.Instance.Id);
        PlanemoScanOutcomeKind kind = isNew
            ? PlanemoScanOutcomeKind.Discovered
            : PlanemoScanOutcomeKind.Rescanned;
        return new PlanemoScanOutcome(kind, target.Instance, entry, target.Instance.HasPayload, target.DistanceAu);
    }

    private PlanemoDistance BuildDistance(PlanemoInstance item, Vector3D shipPosition, double timeSeconds)
    {
        Vector3D position = item.PositionAt(timeSeconds);
        double distance = (position - shipPosition).Length;
        return new PlanemoDistance(
            item,
            position,
            distance,
            Journal.IsDiscovered(item.Id),
            Journal.IsClaimed(item.Id));
    }

    private static int CompareByDistance(PlanemoDistance a, PlanemoDistance b)
    {
        int byDistance = a.DistanceAu.CompareTo(b.DistanceAu);
        return byDistance != 0 ? byDistance : a.Instance.Id.CompareTo(b.Instance.Id);
    }

    private static int CompareScanCandidates(PlanemoDistance a, PlanemoDistance b)
    {
        // Неоткрытые находки важнее уже открытых, затем — ближайшая, затем стабильный Id.
        int byDiscovered = (a.Discovered ? 1 : 0).CompareTo(b.Discovered ? 1 : 0);
        return byDiscovered != 0 ? byDiscovered : CompareByDistance(a, b);
    }

    private static int CompareClaimCandidates(PlanemoDistance a, PlanemoDistance b)
    {
        // Открытые важнее неоткрытых (их можно заявить сразу), затем ближайшая, затем стабильный Id.
        int byDiscovered = (b.Discovered ? 1 : 0).CompareTo(a.Discovered ? 1 : 0);
        return byDiscovered != 0 ? byDiscovered : CompareByDistance(a, b);
    }

    private static void RequireFilter(PlanemoMapFilter filter)
    {
        if (!Enum.IsDefined(typeof(PlanemoMapFilter), filter))
        {
            throw new ArgumentOutOfRangeException(nameof(filter), filter, "Неизвестный фильтр карты планет-сирот.");
        }
    }

    private static void RequireRadius(double radiusAu, string parameterName)
    {
        if (!double.IsFinite(radiusAu) || radiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                radiusAu,
                "Радиус должен быть положительным и конечным.");
        }
    }
}