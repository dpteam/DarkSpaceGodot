using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.ALife;

/// <summary>Канал доставки новости (влияет на задержку распространения).</summary>
public enum NewsDeliveryChannel
{
    /// <summary>Локальная новость системы/станции (задержка 0).</summary>
    Local = 0,

    /// <summary>Региональная новость: задержка на каждый «хоп» расстояния.</summary>
    Regional = 1,

    /// <summary>Галактическая новость: базовая задержка плюс задержка на «хоп».</summary>
    Galactic = 2,
}

/// <summary>Запрос на публикацию новости с доставкой в конкретную систему/станцию.</summary>
/// <param name="Category">Категория новости.</param>
/// <param name="OccurredSecond">Секунда события (T), с которой считается задержка.</param>
/// <param name="Code">Стабильный строковый код шаблона.</param>
/// <param name="Text">Готовый русский текст (инвариантная культура).</param>
/// <param name="SourceSystem">Система-источник события.</param>
/// <param name="DestinationSystem">Система-получатель.</param>
/// <param name="Channel">Канал доставки.</param>
/// <param name="HopDistance">Расстояние в «хопах» для расчёта задержки (≥ 0).</param>
/// <param name="Importance">Важность 0..1000.</param>
/// <param name="LifetimeSeconds">Срок жизни после события (≤ 0 — значение по умолчанию).</param>
/// <param name="StationIndex">Индекс станции-получателя (−1 — вся система, 0 — станция).</param>
/// <param name="EventIndex">Индекс события в ту же секунду/систему для детерминированного NewsId.</param>
public sealed record NewsPublishRequest(
    NewsCategory Category,
    long OccurredSecond,
    string Code,
    string Text,
    SystemKey SourceSystem,
    SystemKey DestinationSystem,
    NewsDeliveryChannel Channel,
    int HopDistance = 0,
    int Importance = 500,
    long LifetimeSeconds = 0,
    int StationIndex = 0,
    int EventIndex = 0);

/// <summary>Доставленная новость с метаданными задержки (только чтение).</summary>
/// <param name="NewsId">Идентификатор события/новости.</param>
/// <param name="DeliveryId">Идентификатор конкретной доставки в систему/станцию.</param>
/// <param name="CreatedSecond">Секунда события (T).</param>
/// <param name="DeliverSecond">Расчётная секунда доставки (T + delay).</param>
/// <param name="DeliveredSecond">Фактическая секунда доставки.</param>
/// <param name="Category">Категория.</param>
/// <param name="Code">Стабильный код шаблона.</param>
/// <param name="Text">Готовый текст.</param>
/// <param name="SourceSystem">Система-источник.</param>
/// <param name="DestinationSystem">Система-получатель.</param>
/// <param name="StationIndex">Индекс станции-получателя (−1 — вся система).</param>
/// <param name="Channel">Канал доставки.</param>
/// <param name="Importance">Важность 0..1000.</param>
/// <param name="ExpireSecond">Секунда устаревания.</param>
/// <param name="HopDistance">Расстояние в «хопах».</param>
public sealed record DelayedNewsItem(
    ulong NewsId,
    ulong DeliveryId,
    long CreatedSecond,
    long DeliverSecond,
    long DeliveredSecond,
    NewsCategory Category,
    string Code,
    string Text,
    SystemKey SourceSystem,
    SystemKey DestinationSystem,
    int StationIndex,
    NewsDeliveryChannel Channel,
    int Importance,
    long ExpireSecond,
    int HopDistance)
{
    /// <summary>
    /// Преобразует доставленную новость в совместимую запись Phase 0 <see cref="WorldNewsItem"/>
    /// (время создания — секунда доставки). Исходный <see cref="WorldNewsItem"/> Phase 0 не меняется.
    /// </summary>
    public WorldNewsItem ToWorldNewsItem()
        => new(NewsId, DeliveredSecond, Category, Code, SourceSystem, Text, Importance, ExpireSecond);
}

/// <summary>Снимок ленты новостей для CRT-табло/слухов (только чтение).</summary>
public sealed class NewsBoardSnapshot
{
    /// <summary>Максимальная длина строки табло, символы.</summary>
    public const int MaxLineLength = 52;

    /// <summary>Система-получатель табло.</summary>
    public SystemKey DestinationSystem { get; init; }

    /// <summary>Индекс станции табло.</summary>
    public int StationIndex { get; init; }

    /// <summary>Секунда, на которую построен снимок.</summary>
    public long AsOfSecond { get; init; }

    /// <summary>Сколько новостей ещё ждёт доставки в эту область.</summary>
    public int PendingCount { get; init; }

    /// <summary>Доставленные и ещё не устаревшие новости (по важности, затем по свежести).</summary>
    public DelayedNewsItem[] Items { get; init; } = Array.Empty<DelayedNewsItem>();

    /// <summary>Заголовок табло: текст первой новости либо нейтральная сводка.</summary>
    public string Headline { get; init; } = string.Empty;

    /// <summary>Короткие строки для CRT-табло (обрезаны до <see cref="MaxLineLength"/>).</summary>
    public string[] Lines { get; init; } = Array.Empty<string>();
}

/// <summary>Результат одного вызова продвижения очереди новостей.</summary>
/// <param name="FromSecond">Секунда очереди до вызова.</param>
/// <param name="ToSecond">Секунда очереди после вызова.</param>
/// <param name="Delivered">Сколько новостей доставлено за вызов.</param>
/// <param name="DroppedExpired">Сколько записей отброшено по истечении срока за вызов.</param>
/// <param name="BudgetExhausted">Был ли исчерпан бюджет доставок за вызов.</param>
public readonly record struct NewsQueueAdvanceResult(
    long FromSecond,
    long ToSecond,
    int Delivered,
    int DroppedExpired,
    bool BudgetExhausted);

/// <summary>
/// Детерминированная очередь новостей с задержкой доставки Phase 2a.
/// </summary>
/// <remarks>
/// <para>
/// Событие регистрируется один раз (<see cref="EnqueueEvent"/>) с детерминированным
/// <c>NewsId</c>, затем для каждой системы/станции планируется доставка
/// (<see cref="ScheduleDelivery"/> или <see cref="Publish"/>) на секунду
/// <c>OccurredSecond + ComputeDelaySeconds(channel, hopDistance)</c>. До этой секунды
/// новость не видна в выборках и на табло; после <see cref="AdvanceTo"/> — появляется.
/// </para>
/// <para>
/// Задержка зависит только от канала и числа «хопов»; дедупликация — по <c>NewsId</c> события
/// и по <c>DeliveryId</c> доставки. Очередь ожидающих и кольцо доставленных ограничены
/// <see cref="WorldDirectorConfig.MaxPendingNewsDeliveries"/> и
/// <see cref="WorldDirectorConfig.MaxDeliveredNews"/>; просроченные ожидающие отбрасываются.
/// Внутри нет системных часов и системного ГПСЧ — только целые секунды и stateless-хеши.
/// </para>
/// </remarks>
public sealed class NewsQueue
{
    private const ulong PurposeEventId = 206;
    private const ulong PurposeDeliveryId = 207;
    private const int MaxHopDistance = 10_000;
    private const string EmptyBoardHeadline = "Сводка: новых сообщений нет.";

    private readonly SortedDictionary<ulong, EventState> _events = new();
    private readonly SortedDictionary<ulong, DeliveryState> _pending = new();
    private readonly SortedDictionary<ulong, DeliveryState> _delivered = new();
    private long _clockSecond;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; }

    /// <summary>Корневой сид A-Life.</summary>
    public ulong RootSeed { get; }

    /// <summary>Конфигурация Phase 2a.</summary>
    public WorldDirectorConfig Config { get; }

    /// <summary>Текущая секунда очереди.</summary>
    public long ClockSeconds => _clockSecond;

    /// <summary>Число ожидающих доставки записей.</summary>
    public int PendingCount => _pending.Count;

    /// <summary>Число доставленных записей в кольце.</summary>
    public int DeliveredCount => _delivered.Count;

    /// <summary>Число известных событий.</summary>
    public int EventCount => _events.Count;

    /// <summary>Всего доставлено записей за всё время.</summary>
    public long DeliveredTotal { get; private set; }

    /// <summary>Всего отброшено просроченных записей.</summary>
    public long DroppedExpired { get; private set; }

    /// <summary>Сколько дублей событий отклонено.</summary>
    public long DuplicateEvents { get; private set; }

    /// <summary>Сколько дублей доставок отклонено.</summary>
    public long DuplicateDeliveries { get; private set; }

    /// <summary>Сколько доставок отклонено из-за лимита ожидающей очереди.</summary>
    public long RejectedDeliveries { get; private set; }

    /// <summary>Создаёт пустую детерминированную очередь новостей.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Конфигурация Phase 2a (по умолчанию <see cref="WorldDirectorConfig.Default"/>).</param>
    /// <param name="contentVersion">Версия контента (≥ 0).</param>
    /// <param name="rulesetVersion">Версия правил (≥ 0).</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если версии/время/конфигурация некорректны.</exception>
    public NewsQueue(
        ulong worldSeed,
        WorldDirectorConfig? config = null,
        int contentVersion = 1,
        int rulesetVersion = 1,
        long startSecond = 0)
    {
        if (contentVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(contentVersion), contentVersion, "Версия контента не может быть отрицательной.");
        }

        if (rulesetVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rulesetVersion), rulesetVersion, "Версия правил не может быть отрицательной.");
        }

        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Стартовое время не может быть отрицательным.");
        }

        Config = config ?? WorldDirectorConfig.Default;
        Config.Validate();
        WorldSeed = worldSeed;
        ContentVersion = contentVersion;
        RulesetVersion = rulesetVersion;
        RootSeed = ALifeSeeds.Root(worldSeed, contentVersion, rulesetVersion);
        _clockSecond = startSecond;
    }

    /// <summary>
    /// Задержка доставки по каналу и числу «хопов» в игровых секундах:
    /// <c>Local = 0</c>; <c>Regional = perHop · max(1, hops)</c>;
    /// <c>Galactic = galacticBase + perHop · hops</c>.
    /// </summary>
    /// <param name="channel">Канал доставки.</param>
    /// <param name="hopDistance">Расстояние в «хопах» (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если канал неизвестен или расстояние отрицательно.</exception>
    public long ComputeDelaySeconds(NewsDeliveryChannel channel, int hopDistance)
    {
        if (hopDistance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(hopDistance), hopDistance, "Расстояние не может быть отрицательным.");
        }

        int hops = Math.Min(hopDistance, MaxHopDistance);
        return channel switch
        {
            NewsDeliveryChannel.Local => 0,
            NewsDeliveryChannel.Regional => (long)Config.NewsDelayPerHopSeconds * Math.Max(1, hops),
            NewsDeliveryChannel.Galactic => Config.NewsGalacticBaseDelaySeconds + ((long)Config.NewsDelayPerHopSeconds * hops),
            _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Неизвестный канал доставки."),
        };
    }

    /// <summary>
    /// Регистрирует событие новости с детерминированным <c>NewsId</c>; дубликат игнорируется.
    /// </summary>
    /// <param name="category">Категория новости.</param>
    /// <param name="occurredSecond">Секунда события (≥ 0).</param>
    /// <param name="code">Стабильный код шаблона.</param>
    /// <param name="text">Готовый текст.</param>
    /// <param name="sourceSystem">Система-источник.</param>
    /// <param name="importance">Важность 0..1000.</param>
    /// <param name="expireSecond">Секунда устаревания (≤ 0 — срок по умолчанию от события).</param>
    /// <param name="eventIndex">Индекс события в ту же секунду/систему.</param>
    /// <returns>Детерминированный идентификатор новости.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="code"/> или <paramref name="text"/> равны null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время события отрицательно.</exception>
    public ulong EnqueueEvent(
        NewsCategory category,
        long occurredSecond,
        string code,
        string text,
        SystemKey sourceSystem,
        int importance,
        long expireSecond = 0,
        int eventIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(text);
        if (occurredSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(occurredSecond), occurredSecond, "Время события не может быть отрицательным.");
        }

        ulong newsId = ALifeSeeds.For(
            RootSeed,
            ALifeDomain.News,
            sourceSystem.Pack(),
            occurredSecond,
            PurposeEventId,
            eventIndex);
        if (_events.ContainsKey(newsId))
        {
            DuplicateEvents++;
            return newsId;
        }

        int maxEvents = Config.MaxPendingNewsDeliveries + Config.MaxDeliveredNews;
        if (_events.Count >= maxEvents)
        {
            TrimEvents(maxEvents - 1);
            if (_events.Count >= maxEvents)
            {
                return newsId;
            }
        }

        long effectiveExpire = expireSecond > 0
            ? expireSecond
            : SaturatingAdd(occurredSecond, Config.NewsDefaultLifetimeSeconds);
        _events.Add(newsId, new EventState
        {
            NewsId = newsId,
            CreatedSecond = occurredSecond,
            Category = category,
            Code = code,
            Text = text,
            SourceSystem = sourceSystem,
            Importance = EconomyModel.Clamp(importance, 0, 1000),
            ExpireSecond = effectiveExpire,
        });
        return newsId;
    }

    /// <summary>
    /// Планирует доставку зарегистрированного события в систему/станцию; дубликат доставки игнорируется.
    /// </summary>
    /// <param name="newsId">Идентификатор события из <see cref="EnqueueEvent"/>.</param>
    /// <param name="destinationSystem">Система-получатель.</param>
    /// <param name="channel">Канал доставки.</param>
    /// <param name="hopDistance">Расстояние в «хопах» (≥ 0).</param>
    /// <param name="stationIndex">Индекс станции (−1 — вся система, 0 — станция).</param>
    /// <returns><see langword="true"/>, если доставка запланирована; <see langword="false"/> при дубле/лимите/неизвестном событии.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если канал/расстояние/индекс станции некорректны.</exception>
    public bool ScheduleDelivery(
        ulong newsId,
        SystemKey destinationSystem,
        NewsDeliveryChannel channel,
        int hopDistance = 0,
        int stationIndex = 0)
    {
        if (!Enum.IsDefined(typeof(NewsDeliveryChannel), channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, "Неизвестный канал доставки.");
        }

        if (hopDistance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(hopDistance), hopDistance, "Расстояние не может быть отрицательным.");
        }

        if (stationIndex < -1)
        {
            throw new ArgumentOutOfRangeException(nameof(stationIndex), stationIndex, "Индекс станции должен быть ≥ −1.");
        }

        if (!_events.TryGetValue(newsId, out EventState? newsEvent))
        {
            return false;
        }

        ulong deliveryKey = ALifeSeeds.Mix(
            newsId
            ^ destinationSystem.Pack()
            ^ ((ulong)(uint)(channel + 1) << 48)
            ^ ((ulong)(uint)(stationIndex + 2) << 24));
        ulong deliveryId = ALifeSeeds.For(RootSeed, ALifeDomain.News, deliveryKey, 0, PurposeDeliveryId, stationIndex);
        if (_pending.ContainsKey(deliveryId) || _delivered.ContainsKey(deliveryId))
        {
            DuplicateDeliveries++;
            return false;
        }

        if (_pending.Count >= Config.MaxPendingNewsDeliveries)
        {
            DropExpiredPending();
            if (_pending.Count >= Config.MaxPendingNewsDeliveries)
            {
                RejectedDeliveries++;
                return false;
            }
        }

        long delay = ComputeDelaySeconds(channel, hopDistance);
        long deliverSecond = SaturatingAdd(newsEvent.CreatedSecond, delay);
        _pending.Add(deliveryId, new DeliveryState
        {
            DeliveryId = deliveryId,
            NewsId = newsEvent.NewsId,
            CreatedSecond = newsEvent.CreatedSecond,
            DeliverSecond = deliverSecond,
            DeliveredSecond = 0,
            Category = newsEvent.Category,
            Code = newsEvent.Code,
            Text = newsEvent.Text,
            SourceSystem = newsEvent.SourceSystem,
            DestinationSystem = destinationSystem,
            StationIndex = stationIndex,
            Channel = channel,
            Importance = newsEvent.Importance,
            ExpireSecond = newsEvent.ExpireSecond,
            HopDistance = hopDistance,
        });
        return true;
    }

    /// <summary>
    /// Публикует событие и планирует его доставку в одну систему/станцию (удобная обёртка).
    /// </summary>
    /// <param name="request">Параметры события и доставки.</param>
    /// <returns>Детерминированный идентификатор новости.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public ulong Publish(NewsPublishRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        long lifetime = request.LifetimeSeconds > 0 ? request.LifetimeSeconds : Config.NewsDefaultLifetimeSeconds;
        long expire = SaturatingAdd(request.OccurredSecond, lifetime);
        ulong newsId = EnqueueEvent(
            request.Category,
            request.OccurredSecond,
            request.Code,
            request.Text,
            request.SourceSystem,
            request.Importance,
            expire,
            request.EventIndex);
        ScheduleDelivery(newsId, request.DestinationSystem, request.Channel, request.HopDistance, request.StationIndex);
        return newsId;
    }

    /// <summary>Публикует локальную новость системы (задержка 0) для станции источника.</summary>
    /// <param name="category">Категория.</param>
    /// <param name="occurredSecond">Секунда события.</param>
    /// <param name="code">Код шаблона.</param>
    /// <param name="text">Текст.</param>
    /// <param name="sourceSystem">Система-источник и получатель локальной новости.</param>
    /// <param name="importance">Важность 0..1000.</param>
    /// <param name="lifetimeSeconds">Срок жизни (≤ 0 — по умолчанию).</param>
    /// <param name="stationIndex">Индекс станции.</param>
    /// <param name="eventIndex">Индекс события.</param>
    /// <returns>Идентификатор новости.</returns>
    public ulong PublishLocal(
        NewsCategory category,
        long occurredSecond,
        string code,
        string text,
        SystemKey sourceSystem,
        int importance = 500,
        long lifetimeSeconds = 0,
        int stationIndex = 0,
        int eventIndex = 0)
        => Publish(new NewsPublishRequest(
            category,
            occurredSecond,
            code,
            text,
            sourceSystem,
            sourceSystem,
            NewsDeliveryChannel.Local,
            HopDistance: 0,
            Importance: importance,
            LifetimeSeconds: lifetimeSeconds,
            StationIndex: stationIndex,
            EventIndex: eventIndex));

    /// <summary>
    /// Продвигает часы очереди и доставляет все наступившие новости (в пределах бюджета).
    /// </summary>
    /// <remarks>Порядок доставки — (DeliverSecond, DeliveryId); бюджет лишь откладывает доставку на следующий вызов.</remarks>
    public NewsQueueAdvanceResult AdvanceTo(long targetSecond)
    {
        int budget = Config.MaxNewsDeliveriesPerAdvance;
        return AdvanceToWithBudget(targetSecond, ref budget);
    }

    internal NewsQueueAdvanceResult AdvanceToWithBudget(long targetSecond, ref int deliveryBudget)
    {
        long from = _clockSecond;
        if (deliveryBudget < 0)
        {
            deliveryBudget = 0;
        }

        if (targetSecond > _clockSecond)
        {
            _clockSecond = targetSecond;
        }

        long limit = _clockSecond;
        int delivered = 0;
        int dropped = 0;
        bool exhausted = false;
        while (true)
        {
            DeliveryState? next = FindEarliestDuePending(limit);
            if (next == null)
            {
                break;
            }

            if (deliveryBudget <= 0)
            {
                exhausted = true;
                break;
            }

            _pending.Remove(next.DeliveryId);
            deliveryBudget--;
            if (next.ExpireSecond > 0 && next.DeliverSecond >= next.ExpireSecond)
            {
                DroppedExpired++;
                dropped++;
                continue;
            }

            next.DeliveredSecond = next.DeliverSecond;
            _delivered.Add(next.DeliveryId, next);
            DeliveredTotal++;
            delivered++;
            TrimDelivered();
        }

        dropped += DropExpiredPending();
        return new NewsQueueAdvanceResult(from, _clockSecond, delivered, dropped, exhausted);
    }

    /// <summary>Доставленные новости системы (или конкретной станции) от новых к старым.</summary>
    /// <param name="destination">Система-получатель.</param>
    /// <param name="stationIndex">Индекс станции (−1 — без фильтра по станции, иначе станция + системные новости).</param>
    /// <param name="maxCount">Максимум записей (≤ 0 → пусто).</param>
    public IReadOnlyList<DelayedNewsItem> GetDeliveredForSystem(SystemKey destination, int stationIndex = -1, int maxCount = 32)
    {
        if (maxCount <= 0 || _delivered.Count == 0)
        {
            return Array.Empty<DelayedNewsItem>();
        }

        var list = new List<DeliveryState>();
        foreach (KeyValuePair<ulong, DeliveryState> pair in _delivered)
        {
            DeliveryState item = pair.Value;
            if (!MatchesScope(item, destination, stationIndex))
            {
                continue;
            }

            if (item.ExpireSecond > 0 && item.ExpireSecond <= _clockSecond)
            {
                continue;
            }

            list.Add(item);
        }

        list.Sort(CompareNewestFirst);
        if (list.Count > maxCount)
        {
            list.RemoveRange(maxCount, list.Count - maxCount);
        }

        var result = new DelayedNewsItem[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            result[i] = ToItem(list[i]);
        }

        return result;
    }

    /// <summary>Доставленные новости конкретной станции (включая системные) от новых к старым.</summary>
    /// <param name="station">Ключ станции.</param>
    /// <param name="maxCount">Максимум записей (≤ 0 → пусто).</param>
    public IReadOnlyList<DelayedNewsItem> GetDeliveredForStation(StationKey station, int maxCount = 32)
        => GetDeliveredForSystem(station.System, station.StationIndex, maxCount);

    /// <summary>Строит снимок ленты для CRT-табло/слухов: только доставленные и не устаревшие новости.</summary>
    /// <param name="destination">Система-получатель.</param>
    /// <param name="stationIndex">Индекс станции (0 по умолчанию; −1 — вся система).</param>
    /// <param name="maxCount">Максимум строк (по умолчанию 4).</param>
    public NewsBoardSnapshot CaptureBoard(SystemKey destination, int stationIndex = 0, int maxCount = 4)
    {
        if (maxCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxCount), maxCount, "Число строк табло не может быть отрицательным.");
        }

        var list = new List<DeliveryState>();
        foreach (KeyValuePair<ulong, DeliveryState> pair in _delivered)
        {
            DeliveryState item = pair.Value;
            if (!MatchesScope(item, destination, stationIndex))
            {
                continue;
            }

            if (item.ExpireSecond > 0 && item.ExpireSecond <= _clockSecond)
            {
                continue;
            }

            list.Add(item);
        }

        list.Sort(CompareByImportance);
        if (list.Count > maxCount)
        {
            list.RemoveRange(maxCount, list.Count - maxCount);
        }

        int pending = 0;
        foreach (KeyValuePair<ulong, DeliveryState> pair in _pending)
        {
            if (MatchesScope(pair.Value, destination, stationIndex))
            {
                pending++;
            }
        }

        var items = new DelayedNewsItem[list.Count];
        var lines = new string[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            items[i] = ToItem(list[i]);
            lines[i] = TrimLine(list[i].Text, NewsBoardSnapshot.MaxLineLength);
        }

        return new NewsBoardSnapshot
        {
            DestinationSystem = destination,
            StationIndex = stationIndex,
            AsOfSecond = _clockSecond,
            PendingCount = pending,
            Items = items,
            Headline = items.Length > 0 ? items[0].Text : EmptyBoardHeadline,
            Lines = lines,
        };
    }

    /// <summary>Число ожидающих доставки записей в систему (или конкретную станцию).</summary>
    public int GetPendingCountForSystem(SystemKey destination, int stationIndex = -1)
    {
        int count = 0;
        foreach (KeyValuePair<ulong, DeliveryState> pair in _pending)
        {
            if (MatchesScope(pair.Value, destination, stationIndex))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Захватывает сохраняемое состояние очереди новостей.</summary>
    public NewsQueueSaveData CaptureSave()
    {
        var data = new NewsQueueSaveData
        {
            SchemaVersion = NewsQueueSaveData.CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            ClockSeconds = _clockSecond,
            DeliveredTotal = DeliveredTotal,
            DroppedExpired = DroppedExpired,
            DuplicateEvents = DuplicateEvents,
            DuplicateDeliveries = DuplicateDeliveries,
            RejectedDeliveries = RejectedDeliveries,
        };

        foreach (KeyValuePair<ulong, EventState> pair in _events)
        {
            EventState ev = pair.Value;
            data.Events.Add(new NewsEventSaveData
            {
                NewsId = ev.NewsId,
                CreatedSecond = ev.CreatedSecond,
                Category = ev.Category,
                Code = ev.Code,
                Text = ev.Text,
                SourceGalaxyIndex = ev.SourceSystem.GalaxyIndex,
                SourceSystemIndex = ev.SourceSystem.SystemIndex,
                Importance = ev.Importance,
                ExpireSecond = ev.ExpireSecond,
            });
        }

        foreach (KeyValuePair<ulong, DeliveryState> pair in _pending)
        {
            data.Pending.Add(SaveDelivery(pair.Value));
        }

        foreach (KeyValuePair<ulong, DeliveryState> pair in _delivered)
        {
            data.Delivered.Add(SaveDelivery(pair.Value));
        }

        return data;
    }

    /// <summary>Восстанавливает состояние очереди новостей из DTO с полной валидацией.</summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="data"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если данные повреждены или несовместимы.</exception>
    public void RestoreFromSave(NewsQueueSaveData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.SchemaVersion != NewsQueueSaveData.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы очереди новостей: {data.SchemaVersion}.");
        }

        if (data.ContentVersion != ContentVersion || data.RulesetVersion != RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил очереди новостей не совпадают с конфигурацией.");
        }

        if (data.WorldSeed != WorldSeed)
        {
            throw new InvalidDataException("Мировой сид очереди новостей не совпадает.");
        }

        if (data.ClockSeconds < 0 || data.DeliveredTotal < 0 || data.DroppedExpired < 0
            || data.DuplicateEvents < 0 || data.DuplicateDeliveries < 0 || data.RejectedDeliveries < 0)
        {
            throw new InvalidDataException("Отрицательные поля очереди новостей в сохранении.");
        }

        if (data.Events == null || data.Pending == null || data.Delivered == null)
        {
            throw new InvalidDataException("Очередь новостей не содержит списков событий/доставок.");
        }

        if (data.Pending.Count > Config.MaxPendingNewsDeliveries)
        {
            throw new InvalidDataException("Превышен лимит ожидающих новостей в сохранении.");
        }

        var events = new SortedDictionary<ulong, EventState>();
        foreach (NewsEventSaveData? evData in data.Events)
        {
            if (evData == null)
            {
                throw new InvalidDataException("Пустая запись события новости.");
            }

            if (evData.CreatedSecond < 0 || evData.ExpireSecond < 0
                || evData.SourceGalaxyIndex < 0 || evData.SourceSystemIndex < 0
                || evData.Importance < 0 || evData.Importance > 1000)
            {
                throw new InvalidDataException("Некорректные поля события новости.");
            }

            if (!Enum.IsDefined(typeof(NewsCategory), evData.Category))
            {
                throw new InvalidDataException("Неизвестная категория новости в сохранении.");
            }

            if (events.ContainsKey(evData.NewsId))
            {
                throw new InvalidDataException("Дубликат события новости в сохранении.");
            }

            events.Add(evData.NewsId, new EventState
            {
                NewsId = evData.NewsId,
                CreatedSecond = evData.CreatedSecond,
                Category = evData.Category,
                Code = evData.Code ?? string.Empty,
                Text = evData.Text ?? string.Empty,
                SourceSystem = new SystemKey(evData.SourceGalaxyIndex, evData.SourceSystemIndex),
                Importance = evData.Importance,
                ExpireSecond = evData.ExpireSecond,
            });
        }

        var pending = new SortedDictionary<ulong, DeliveryState>();
        foreach (NewsDeliverySaveData? deliveryData in data.Pending)
        {
            DeliveryState delivery = RestoreDelivery(deliveryData, events, delivered: false);
            if (pending.ContainsKey(delivery.DeliveryId))
            {
                throw new InvalidDataException("Дубликат ожидающей доставки новости в сохранении.");
            }

            pending.Add(delivery.DeliveryId, delivery);
        }

        var delivered = new SortedDictionary<ulong, DeliveryState>();
        foreach (NewsDeliverySaveData? deliveryData in data.Delivered)
        {
            DeliveryState delivery = RestoreDelivery(deliveryData, events, delivered: true);
            if (pending.ContainsKey(delivery.DeliveryId) || delivered.ContainsKey(delivery.DeliveryId))
            {
                throw new InvalidDataException("Дубликат доставки новости в сохранении.");
            }

            if (delivery.DeliverSecond > data.ClockSeconds)
            {
                throw new InvalidDataException("Доставленная новость из будущего в сохранении.");
            }

            delivered.Add(delivery.DeliveryId, delivery);
        }

        _events.Clear();
        foreach (KeyValuePair<ulong, EventState> pair in events)
        {
            _events.Add(pair.Key, pair.Value);
        }

        _pending.Clear();
        foreach (KeyValuePair<ulong, DeliveryState> pair in pending)
        {
            _pending.Add(pair.Key, pair.Value);
        }

        _delivered.Clear();
        foreach (KeyValuePair<ulong, DeliveryState> pair in delivered)
        {
            _delivered.Add(pair.Key, pair.Value);
        }

        _clockSecond = data.ClockSeconds;
        DeliveredTotal = data.DeliveredTotal;
        DroppedExpired = data.DroppedExpired;
        DuplicateEvents = data.DuplicateEvents;
        DuplicateDeliveries = data.DuplicateDeliveries;
        RejectedDeliveries = data.RejectedDeliveries;
        TrimDelivered();
    }

    private static DeliveryState RestoreDelivery(
        NewsDeliverySaveData? deliveryData,
        SortedDictionary<ulong, EventState> events,
        bool delivered)
    {
        if (deliveryData == null)
        {
            throw new InvalidDataException("Пустая запись доставки новости.");
        }

        if (deliveryData.CreatedSecond < 0 || deliveryData.DeliverSecond < deliveryData.CreatedSecond
            || deliveryData.ExpireSecond < 0
            || deliveryData.SourceGalaxyIndex < 0 || deliveryData.SourceSystemIndex < 0
            || deliveryData.DestinationGalaxyIndex < 0 || deliveryData.DestinationSystemIndex < 0
            || deliveryData.StationIndex < -1 || deliveryData.HopDistance < 0
            || deliveryData.Importance < 0 || deliveryData.Importance > 1000)
        {
            throw new InvalidDataException("Некорректные поля доставки новости.");
        }

        if (!Enum.IsDefined(typeof(NewsCategory), deliveryData.Category)
            || !Enum.IsDefined(typeof(NewsDeliveryChannel), deliveryData.Channel))
        {
            throw new InvalidDataException("Неизвестная категория/канал доставки новости в сохранении.");
        }

        if (!events.ContainsKey(deliveryData.NewsId))
        {
            throw new InvalidDataException("Доставка новости ссылается на отсутствующее событие.");
        }

        if (delivered)
        {
            if (deliveryData.DeliveredSecond != deliveryData.DeliverSecond)
            {
                throw new InvalidDataException("Некорректная секунда доставки новости в сохранении.");
            }
        }
        else if (deliveryData.DeliveredSecond != 0)
        {
            throw new InvalidDataException("Ожидающая новость не может иметь секунду доставки.");
        }

        return new DeliveryState
        {
            DeliveryId = deliveryData.DeliveryId,
            NewsId = deliveryData.NewsId,
            CreatedSecond = deliveryData.CreatedSecond,
            DeliverSecond = deliveryData.DeliverSecond,
            DeliveredSecond = deliveryData.DeliveredSecond,
            Category = deliveryData.Category,
            Code = deliveryData.Code ?? string.Empty,
            Text = deliveryData.Text ?? string.Empty,
            SourceSystem = new SystemKey(deliveryData.SourceGalaxyIndex, deliveryData.SourceSystemIndex),
            DestinationSystem = new SystemKey(deliveryData.DestinationGalaxyIndex, deliveryData.DestinationSystemIndex),
            StationIndex = deliveryData.StationIndex,
            Channel = deliveryData.Channel,
            Importance = deliveryData.Importance,
            ExpireSecond = deliveryData.ExpireSecond,
            HopDistance = deliveryData.HopDistance,
        };
    }

    private static NewsDeliverySaveData SaveDelivery(DeliveryState state)
        => new()
        {
            DeliveryId = state.DeliveryId,
            NewsId = state.NewsId,
            CreatedSecond = state.CreatedSecond,
            DeliverSecond = state.DeliverSecond,
            DeliveredSecond = state.DeliveredSecond,
            Category = state.Category,
            Code = state.Code,
            Text = state.Text,
            SourceGalaxyIndex = state.SourceSystem.GalaxyIndex,
            SourceSystemIndex = state.SourceSystem.SystemIndex,
            DestinationGalaxyIndex = state.DestinationSystem.GalaxyIndex,
            DestinationSystemIndex = state.DestinationSystem.SystemIndex,
            StationIndex = state.StationIndex,
            Channel = state.Channel,
            Importance = state.Importance,
            ExpireSecond = state.ExpireSecond,
            HopDistance = state.HopDistance,
        };

    private DeliveryState? FindEarliestDuePending(long limitSecond)
    {
        DeliveryState? best = null;
        foreach (KeyValuePair<ulong, DeliveryState> pair in _pending)
        {
            DeliveryState item = pair.Value;
            if (item.DeliverSecond > limitSecond)
            {
                continue;
            }

            if (best == null
                || item.DeliverSecond < best.DeliverSecond
                || (item.DeliverSecond == best.DeliverSecond && item.DeliveryId < best.DeliveryId))
            {
                best = item;
            }
        }

        return best;
    }

    private void TrimDelivered()
    {
        while (_delivered.Count > Config.MaxDeliveredNews)
        {
            ulong? oldestId = null;
            DeliveryState? oldest = null;
            foreach (KeyValuePair<ulong, DeliveryState> pair in _delivered)
            {
                DeliveryState item = pair.Value;
                if (oldest == null
                    || item.DeliverSecond < oldest.DeliverSecond
                    || (item.DeliverSecond == oldest.DeliverSecond && item.DeliveryId < oldest.DeliveryId))
                {
                    oldest = item;
                    oldestId = pair.Key;
                }
            }

            if (!oldestId.HasValue)
            {
                break;
            }

            _delivered.Remove(oldestId.Value);
        }
    }

    private void TrimEvents(int maxEvents)
    {
        if (_events.Count <= maxEvents)
        {
            return;
        }

        var referenced = new HashSet<ulong>();
        foreach (KeyValuePair<ulong, DeliveryState> pair in _pending)
        {
            referenced.Add(pair.Value.NewsId);
        }

        foreach (KeyValuePair<ulong, DeliveryState> pair in _delivered)
        {
            referenced.Add(pair.Value.NewsId);
        }

        var removable = new List<EventState>();
        foreach (KeyValuePair<ulong, EventState> pair in _events)
        {
            if (!referenced.Contains(pair.Key))
            {
                removable.Add(pair.Value);
            }
        }

        removable.Sort(static (left, right) =>
        {
            int created = left.CreatedSecond.CompareTo(right.CreatedSecond);
            return created != 0 ? created : left.NewsId.CompareTo(right.NewsId);
        });
        for (int i = 0; i < removable.Count && _events.Count > maxEvents; i++)
        {
            _events.Remove(removable[i].NewsId);
        }
    }

    private int DropExpiredPending()
    {
        if (_pending.Count == 0)
        {
            return 0;
        }

        // Запись, срок которой истекает раньше расчётной доставки, не может стать видимой;
        // валидные записи не удаляем из-за отставания часов по бюджету — их доставит следующий вызов.
        var expired = new List<ulong>();
        foreach (KeyValuePair<ulong, DeliveryState> pair in _pending)
        {
            DeliveryState item = pair.Value;
            if (item.ExpireSecond > 0 && item.DeliverSecond >= item.ExpireSecond)
            {
                expired.Add(pair.Key);
            }
        }

        for (int i = 0; i < expired.Count; i++)
        {
            _pending.Remove(expired[i]);
            DroppedExpired++;
        }

        return expired.Count;
    }

    private static bool MatchesScope(DeliveryState item, SystemKey destination, int stationIndex)
    {
        if (item.DestinationSystem != destination)
        {
            return false;
        }

        if (stationIndex < 0)
        {
            return true;
        }

        return item.StationIndex == stationIndex || item.StationIndex == -1;
    }

    private static int CompareNewestFirst(DeliveryState a, DeliveryState b)
    {
        int deliver = b.DeliverSecond.CompareTo(a.DeliverSecond);
        return deliver != 0 ? deliver : b.DeliveryId.CompareTo(a.DeliveryId);
    }

    private static int CompareByImportance(DeliveryState a, DeliveryState b)
    {
        int importance = b.Importance.CompareTo(a.Importance);
        if (importance != 0)
        {
            return importance;
        }

        int deliver = b.DeliverSecond.CompareTo(a.DeliverSecond);
        return deliver != 0 ? deliver : a.DeliveryId.CompareTo(b.DeliveryId);
    }

    private static string TrimLine(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        if (maxLength <= 1)
        {
            return text.Substring(0, maxLength);
        }

        return text.Substring(0, maxLength - 1) + "…";
    }

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0 && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        return left + right;
    }

    private static DelayedNewsItem ToItem(DeliveryState state)
        => new(
            state.NewsId,
            state.DeliveryId,
            state.CreatedSecond,
            state.DeliverSecond,
            state.DeliveredSecond,
            state.Category,
            state.Code,
            state.Text,
            state.SourceSystem,
            state.DestinationSystem,
            state.StationIndex,
            state.Channel,
            state.Importance,
            state.ExpireSecond,
            state.HopDistance);

    private sealed class EventState
    {
        public ulong NewsId { get; init; }

        public long CreatedSecond { get; init; }

        public NewsCategory Category { get; init; }

        public string Code { get; init; } = string.Empty;

        public string Text { get; init; } = string.Empty;

        public SystemKey SourceSystem { get; init; }

        public int Importance { get; init; }

        public long ExpireSecond { get; init; }
    }

    private sealed class DeliveryState
    {
        public ulong DeliveryId { get; init; }

        public ulong NewsId { get; init; }

        public long CreatedSecond { get; init; }

        public long DeliverSecond { get; init; }

        public long DeliveredSecond { get; set; }

        public NewsCategory Category { get; init; }

        public string Code { get; init; } = string.Empty;

        public string Text { get; init; } = string.Empty;

        public SystemKey SourceSystem { get; init; }

        public SystemKey DestinationSystem { get; init; }

        public int StationIndex { get; init; }

        public NewsDeliveryChannel Channel { get; init; }

        public int Importance { get; init; }

        public long ExpireSecond { get; init; }

        public int HopDistance { get; init; }
    }
}
