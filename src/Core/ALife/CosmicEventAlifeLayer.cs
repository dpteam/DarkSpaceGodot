using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Производный A-Life слой редких космических событий: двигает <see cref="CosmicEventDirector"/>,
/// определяет, когда свет события дошёл до наблюдателя, и превращает его в объявления и новости
/// <see cref="NewsQueue"/> с точным адресом, временем, каналами и последствиями.
/// </summary>
/// <remarks>
/// <para>
/// Слой отдельный и презентационный. Он не пишет в состояние симуляции, не меняет снимок мира,
/// digest, golden-регрессию, рынок, орбиты и население. Последствия доступны как контракт
/// <see cref="CosmicEventConsequence"/> в каждом объявлении, но применяются только будущими
/// системами через явные приёмники эффектов.
/// </para>
/// <para>
/// События идут и без игрока: расписание строится от мирового сида, адреса и времени. Слой собирает
/// кандидатов из плана директора и объявляет событие тогда, когда его свет/сигнал достигает
/// наблюдателя: в своей системе — сразу, для прямых дальних каналов — <c>start + lightDelay</c>,
/// для слухов — <c>start</c>. Затем новость распространяется каналом
/// <see cref="NewsDeliveryChannel"/>: локально, регионально или галактически. Поэтому далёкое
/// событие может «дойти» до игрока спустя много игровых суток.
/// </para>
/// <para>
/// Детерминизм: результат зависит только от <c>(worldSeed, startSecond, регион, наблюдатель,
/// конфигурации, последовательность Step)</c>. Внутри нет системных часов, случайных
/// генераторов, глобальных идентификаторов, строковых хешей и текущей культуры. Сдвиг часов
/// за вызов ограничен <see cref="CosmicEventAlifeConfig.MaxAdvanceSecondsPerCall"/>; повторный
/// вызов продолжает с того же места.
/// </para>
/// </remarks>
public sealed class CosmicEventAlifeLayer
{
    private const int MaxAnnouncedIds = 4_096;

    private readonly CosmicEventAlifeConfig _config;
    private readonly NewsQueue? _news;
    private readonly CosmicEventDirector _director;
    private readonly List<CosmicEventAlifeAnnouncement> _feed = new();
    private readonly IReadOnlyList<CosmicEventAlifeAnnouncement> _feedView;
    private readonly HashSet<ulong> _announcedIds = new();
    private CosmicEventAddress? _observer;
    private long _clockSecond;

    /// <summary>
    /// Создаёт слой и строит начальное расписание.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="news">Очередь новостей A-Life или <see langword="null"/> (только лента объявлений).</param>
    /// <param name="config">Настройки слоя; <see langword="null"/> — по умолчанию.</param>
    /// <param name="planConfig">Настройки планировщика; <see langword="null"/> — по умолчанию.</param>
    /// <param name="startSecond">Стартовое игровое время (≥ 0).</param>
    /// <param name="region">Регион локальных событий или <see langword="null"/>.</param>
    /// <param name="observer">Адрес наблюдателя; <see langword="null"/> — центр региона, если он задан.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время/настройки некорректны.</exception>
    /// <exception cref="ArgumentException">Если очередь новостей принадлежит другому миру.</exception>
    public CosmicEventAlifeLayer(
        ulong worldSeed,
        NewsQueue? news = null,
        CosmicEventAlifeConfig? config = null,
        CosmicEventPlanConfig? planConfig = null,
        long startSecond = 0,
        CosmicEventRegion? region = null,
        CosmicEventAddress? observer = null)
        : this(
            new CosmicEventDirector(worldSeed, planConfig, startSecond, region, observer ?? region?.Center),
            news,
            config)
    {
    }

    private CosmicEventAlifeLayer(
        CosmicEventDirector director,
        NewsQueue? news,
        CosmicEventAlifeConfig? config)
    {
        ArgumentNullException.ThrowIfNull(director);
        _director = director;
        _news = news;
        _config = config ?? CosmicEventAlifeConfig.Default;
        _config.Validate();
        if (news != null && news.WorldSeed != director.WorldSeed)
        {
            throw new ArgumentException("Очередь новостей принадлежит другому мировому сиду.", nameof(news));
        }

        _observer = director.Observer;
        _clockSecond = director.ClockSecond;
        _feedView = _feed.AsReadOnly();
    }

    /// <summary>Включён ли слой.</summary>
    public bool Enabled => _config.Enabled;

    /// <summary>Настройки слоя.</summary>
    public CosmicEventAlifeConfig Config => _config;

    /// <summary>Директор событий (расписание, журнал, сохранение).</summary>
    public CosmicEventDirector Director => _director;

    /// <summary>Очередь новостей или <see langword="null"/>.</summary>
    public NewsQueue? News => _news;

    /// <summary>Текущая секунда слоя.</summary>
    public long ClockSecond => _clockSecond;

    /// <summary>Адрес наблюдателя или <see langword="null"/>.</summary>
    public CosmicEventAddress? Observer => _observer;

    /// <summary>Регион локальных событий или <see langword="null"/>.</summary>
    public CosmicEventRegion? Region => _director.Region;

    /// <summary>Лента объявлений от старых к новым (только чтение, ограничена настройкой).</summary>
    public IReadOnlyList<CosmicEventAlifeAnnouncement> Feed => _feedView;

    /// <summary>Последние объявления слоя от новых к старым.</summary>
    /// <param name="maxCount">Максимум записей (≤ 0 — пусто).</param>
    public IReadOnlyList<CosmicEventAlifeAnnouncement> GetRecent(int maxCount = 16)
    {
        if (maxCount <= 0 || _feed.Count == 0)
        {
            return Array.Empty<CosmicEventAlifeAnnouncement>();
        }

        int count = Math.Min(maxCount, _feed.Count);
        var result = new CosmicEventAlifeAnnouncement[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = _feed[_feed.Count - 1 - i];
        }

        return result;
    }

    /// <summary>Меняет адрес наблюдателя и пересобирает расписание на текущем времени.</summary>
    /// <param name="observer">Новый наблюдатель или <see langword="null"/>.</param>
    public void SetObserver(CosmicEventAddress? observer)
    {
        _observer = observer;
        _director.SetObserver(observer);
    }

    /// <summary>Меняет регион локальных событий; наблюдатель остаётся прежним.</summary>
    /// <param name="region">Новый регион или <see langword="null"/>.</param>
    public void SetRegion(CosmicEventRegion? region) => _director.SetRegion(region);

    /// <summary>
    /// Продвигает слой до заданного времени: объявляет события, чей свет дошёл, пишет новости
    /// и двигает очередь новостей.
    /// </summary>
    /// <remarks>
    /// Сдвиг за вызов ограничен <see cref="CosmicEventAlifeConfig.MaxAdvanceSecondsPerCall"/>.
    /// При выключенном слое вызов ничего не делает. Событие объявляется один раз и попадает в
    /// журнал директора; повторный шаг не создаёт дубликатов.
    /// </remarks>
    /// <param name="targetSecond">Целевое игровое время (≥ 0).</param>
    /// <returns>Начавшиеся/закончившиеся/активные события и число новых новостей.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если время отрицательно.</exception>
    public CosmicEventAlifeStepResult Step(long targetSecond)
    {
        if (targetSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetSecond), targetSecond, "Время не может быть отрицательным.");
        }

        if (!Enabled)
        {
            return CosmicEventAlifeStepResult.Disabled(_clockSecond);
        }

        long from = _clockSecond;
        if (targetSecond <= from)
        {
            return new CosmicEventAlifeStepResult(
                true,
                from,
                from,
                Array.Empty<CosmicEventAlifeAnnouncement>(),
                Array.Empty<ulong>(),
                _director.Active,
                0,
                false);
        }

        bool clamped = targetSecond - from > _config.MaxAdvanceSecondsPerCall;
        long effective = clamped ? from + _config.MaxAdvanceSecondsPerCall : targetSecond;

        CosmicEventPlan before = _director.Plan;
        CosmicEventStepResult step = _director.Step(effective);
        CosmicEventPlan after = _director.Plan;

        var started = new List<CosmicEventAlifeAnnouncement>();
        int newsEnqueued = 0;
        if (_observer != null)
        {
            var candidates = new SortedDictionary<long, List<CosmicEventInstance>>();
            CollectCandidates(before, from, effective, candidates);
            if (!ReferenceEquals(before, after))
            {
                CollectCandidates(after, from, effective, candidates);
            }

            foreach (KeyValuePair<long, List<CosmicEventInstance>> bucket in candidates)
            {
                List<CosmicEventInstance> events = bucket.Value;
                events.Sort(static (left, right) => left.Id.CompareTo(right.Id));
                for (int i = 0; i < events.Count; i++)
                {
                    CosmicEventInstance instance = events[i];
                    if (_announcedIds.Contains(instance.Id) || instance.Rarity < _config.MinRarity)
                    {
                        continue;
                    }

                    CosmicEventObservation observation = CosmicEventObservation.Build(
                        instance,
                        _observer,
                        bucket.Key,
                        _director.Config.InstrumentRangeLy,
                        _director.Config.SkyRangeLy);
                    if (!observation.HasAnyChannel)
                    {
                        continue;
                    }

                    _director.RecordObservation(instance, observation, bucket.Key);
                    CosmicEventAlifeAnnouncement announcement = CosmicEventAlifeNews.Compose(
                        instance,
                        observation,
                        ResolveSourceSystem(instance),
                        ResolveDestinationSystem(instance),
                        _config);
                    announcement = announcement with { ObservedSecond = bucket.Key };
                    if (_news != null)
                    {
                        announcement = PublishNews(announcement, instance, ref newsEnqueued);
                    }

                    AddAnnouncement(announcement);
                    started.Add(announcement);
                }
            }
        }

        ulong[] ended = CollectEnded(before, after, step, from, effective);
        if (_news != null)
        {
            _news.AdvanceTo(effective);
        }

        _clockSecond = effective;
        return new CosmicEventAlifeStepResult(
            true,
            from,
            effective,
            started,
            ended,
            step.Active,
            newsEnqueued,
            clamped);
    }

    /// <summary>Захватывает состояние директора (часы, привязка, журнал).</summary>
    public CosmicEventState CaptureSave() => _director.CaptureSave();

    /// <summary>Сериализует состояние директора в детерминированный JSON.</summary>
    public string WriteState() => _director.WriteState();

    /// <summary>
    /// Восстанавливает слой из JSON директора; лента объявлений пересобирается из журнала.
    /// </summary>
    /// <param name="json">JSON состояния, созданный <see cref="WriteState"/>.</param>
    /// <param name="news">Очередь новостей того же мира или <see langword="null"/>.</param>
    /// <param name="config">Настройки слоя; <see langword="null"/> — по умолчанию.</param>
    /// <param name="planConfig">Настройки планировщика; <see langword="null"/> — по умолчанию.</param>
    /// <returns>Восстановленный слой.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или несовместим.</exception>
    /// <exception cref="ArgumentException">Если очередь новостей принадлежит другому миру.</exception>
    public static CosmicEventAlifeLayer ReadState(
        string json,
        NewsQueue? news = null,
        CosmicEventAlifeConfig? config = null,
        CosmicEventPlanConfig? planConfig = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        CosmicEventDirector director = CosmicEventDirector.ReadState(json, planConfig);
        var layer = new CosmicEventAlifeLayer(director, news, config);
        layer.RebuildFeedFromLog();
        return layer;
    }

    private void CollectCandidates(
        CosmicEventPlan plan,
        long from,
        long to,
        SortedDictionary<long, List<CosmicEventInstance>> destination)
    {
        CosmicEventAddress observer = _observer!;
        for (int i = 0; i < plan.Events.Count; i++)
        {
            CosmicEventInstance instance = plan.Events[i];
            if (_announcedIds.Contains(instance.Id) || instance.Rarity < _config.MinRarity)
            {
                continue;
            }

            CosmicEventObservation probe = CosmicEventObservation.Build(
                instance,
                observer,
                instance.StartSecond,
                _director.Config.InstrumentRangeLy,
                _director.Config.SkyRangeLy);
            if (!probe.HasAnyChannel)
            {
                continue;
            }

            long arrival = probe.FromOrbit
                ? instance.StartSecond
                : probe.IsDirect
                    ? SaturatingAdd(instance.StartSecond, probe.LightDelaySeconds)
                    : instance.StartSecond;
            if (arrival < from || arrival > to)
            {
                continue;
            }

            if (!destination.TryGetValue(arrival, out List<CosmicEventInstance>? list))
            {
                list = new List<CosmicEventInstance>(2);
                destination.Add(arrival, list);
            }

            list.Add(instance);
        }
    }

    private static ulong[] CollectEnded(
        CosmicEventPlan before,
        CosmicEventPlan after,
        CosmicEventStepResult step,
        long from,
        long to)
    {
        var ids = new SortedSet<ulong>();
        for (int i = 0; i < step.Ended.Count; i++)
        {
            ids.Add(step.Ended[i].Id);
        }

        AddEndedFromPlan(before, ids, from, to);
        if (!ReferenceEquals(before, after))
        {
            AddEndedFromPlan(after, ids, from, to);
        }

        if (ids.Count == 0)
        {
            return Array.Empty<ulong>();
        }

        var array = new ulong[ids.Count];
        ids.CopyTo(array);
        return array;
    }

    private static void AddEndedFromPlan(CosmicEventPlan plan, SortedSet<ulong> ids, long from, long to)
    {
        for (int i = 0; i < plan.Events.Count; i++)
        {
            CosmicEventInstance instance = plan.Events[i];
            if (instance.EndSecond > from && instance.EndSecond <= to)
            {
                ids.Add(instance.Id);
            }
        }
    }

    private CosmicEventAlifeAnnouncement PublishNews(
        CosmicEventAlifeAnnouncement announcement,
        CosmicEventInstance instance,
        ref int newsEnqueued)
    {
        NewsQueue queue = _news!;
        long occurred = announcement.ObservedSecond;
        SystemKey source = announcement.SourceSystem;
        SystemKey destination = announcement.DestinationSystem;
        long expire = SaturatingAdd(occurred, _config.NewsLifetimeSeconds);
        ulong newsId = queue.EnqueueEvent(
            NewsCategory.Cosmic,
            occurred,
            CosmicEventAlifeNews.BuildCode(instance.TypeId),
            announcement.NewsText,
            source,
            announcement.Importance,
            expire,
            BuildEventIndex(instance.Id));
        if (newsId == 0UL)
        {
            return announcement;
        }

        newsEnqueued++;
        long deliverSecond = SaturatingAdd(
            occurred,
            queue.ComputeDelaySeconds(announcement.DeliveryChannel, announcement.HopDistance));
        if (_config.PublishToObserverSystem || destination.Equals(source))
        {
            queue.ScheduleDelivery(
                newsId,
                destination,
                announcement.DeliveryChannel,
                announcement.HopDistance,
                _config.StationIndex);
        }

        if (_config.PublishToSourceSystem && !destination.Equals(source))
        {
            long sourceDeliver = SaturatingAdd(
                occurred,
                queue.ComputeDelaySeconds(NewsDeliveryChannel.Local, 0));
            queue.ScheduleDelivery(
                newsId,
                source,
                NewsDeliveryChannel.Local,
                0,
                _config.StationIndex);
            if (!_config.PublishToObserverSystem)
            {
                deliverSecond = sourceDeliver;
            }
        }

        return announcement with
        {
            NewsId = newsId,
            DeliverSecond = deliverSecond,
        };
    }

    private void AddAnnouncement(CosmicEventAlifeAnnouncement announcement)
    {
        _feed.Add(announcement);
        _announcedIds.Add(announcement.EventId);
        while (_feed.Count > _config.MaxAnnouncements)
        {
            _feed.RemoveAt(0);
        }

        if (_announcedIds.Count > MaxAnnouncedIds)
        {
            // Давние события уже позади часов слоя и не будут пересобраны; сброс ограничивает память.
            _announcedIds.Clear();
            for (int i = 0; i < _feed.Count; i++)
            {
                _announcedIds.Add(_feed[i].EventId);
            }
        }
    }

    private void RebuildFeedFromLog()
    {
        _feed.Clear();
        _announcedIds.Clear();
        IReadOnlyList<CosmicEventLogEntry> entries = _director.Log.Entries;
        int startIndex = Math.Max(0, entries.Count - _config.MaxAnnouncements);
        for (int i = startIndex; i < entries.Count; i++)
        {
            CosmicEventLogEntry entry = entries[i];
            CosmicEventDefinition? definition = CosmicEventCatalog.ById(entry.TypeId);
            var announcement = new CosmicEventAlifeAnnouncement
            {
                EventId = entry.EventId,
                TypeId = entry.TypeId,
                Title = entry.Title,
                Kind = definition?.Kind ?? CosmicEventKind.Supernova,
                Category = definition?.Category ?? CosmicEventCategory.Stellar,
                Rarity = definition?.Rarity ?? CosmicEventRarity.Rare,
                Scale = definition?.Scale ?? CosmicEventScale.System,
                Address = entry.Address,
                StartSecond = entry.StartSecond,
                PeakSecond = entry.StartSecond,
                EndSecond = entry.StartSecond,
                ObservedSecond = entry.ObservedSecond,
                Channels = entry.Channels,
                DangerLevel = entry.DangerLevel,
                NewsText = entry.Text,
                SourceSystem = ResolveSystem(entry.Address, entry.EventId),
            };
            _feed.Add(announcement);
            _announcedIds.Add(announcement.EventId);
        }
    }

    private SystemKey ResolveSourceSystem(CosmicEventInstance instance)
        => ResolveSystem(instance.Address, instance.Id);

    private SystemKey ResolveDestinationSystem(CosmicEventInstance instance)
    {
        if (TryResolveObserverSystem(out SystemKey observerSystem))
        {
            return observerSystem;
        }

        return ResolveSourceSystem(instance);
    }

    private bool TryResolveObserverSystem(out SystemKey key)
    {
        CosmicEventAddress? observer = _observer;
        if (observer != null
            && observer.GalaxyIndex >= 0
            && observer.SystemIndex >= 0)
        {
            key = new SystemKey(observer.GalaxyIndex, observer.SystemIndex);
            return true;
        }

        key = default;
        return false;
    }

    /// <summary>
    /// Сопоставляет иерархический адрес системе A-Life: система события, затем система региона
    /// или наблюдателя той же галактики, затем детерминированный индекс от идентификатора.
    /// </summary>
    private SystemKey ResolveSystem(CosmicEventAddress address, ulong eventId)
    {
        if (address.GalaxyIndex < 0)
        {
            return TryResolveObserverSystem(out SystemKey observer) ? observer : default;
        }

        int galaxy = address.GalaxyIndex;
        int system = address.SystemIndex;
        if (system < 0)
        {
            CosmicEventRegion? region = _director.Region;
            if (region != null
                && region.Center.GalaxyIndex == galaxy
                && region.Center.SystemIndex >= 0)
            {
                system = region.Center.SystemIndex;
            }
            else if (_observer != null
                && _observer.GalaxyIndex == galaxy
                && _observer.SystemIndex >= 0)
            {
                system = _observer.SystemIndex;
            }
        }

        if (system < 0)
        {
            system = (int)(
                CosmicEventSeeds.Mix(eventId ^ 0x5EEDC05EUL)
                % (ulong)(CosmicEventAddress.MaxSystemIndex + 1));
        }

        return new SystemKey(galaxy, system);
    }

    private static int BuildEventIndex(ulong eventId)
        => unchecked((int)(eventId ^ (eventId >> 32)));

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0 && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        return left + right;
    }
}