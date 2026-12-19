using System;
using System.Collections.Generic;
using DarkSpace.Core.ALife;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Media;

/// <summary>
/// Живой стол инопланетных СМИ станции: детерминированно создаёт издания региона и превращает
/// новости A-Life станции в статьи <see cref="MediaState"/>.
/// </summary>
/// <remarks>
/// <para>
/// Стол — мост между миром и панелью чтения: он не хранит собственных правил генерации, а
/// вызывает публичное API ядра СМИ (<see cref="MediaState.GenerateOutlets"/>,
/// <see cref="MediaState.Publish"/>). Новости табло станции (<see cref="LivingStationNews"/>)
/// отображаются на типы событий СМИ по категории, важность масштабируется в шкалу 0..1000, а
/// идентификатор события выводится из <c>(мировой сид, код новости, станция, секунда)</c>,
/// поэтому повторный вызов с теми же данными ничего не дублирует.
/// </para>
/// <para>
/// Детерминизм: никаких системных часов, ГПСЧ, глобальных идентификаторов, строковых хешей
/// платформы и текущей культуры. Часы только двигаются вперёд; после публикации стол выравнивает
/// часы на самую позднюю опубликованную статью, чтобы свежий выпуск не «висел» в будущем из-за
/// задержки доставки издания (это задержка ленты, а не реальное время).
/// </para>
/// <para>
/// Бесшовный мир: стол не является отдельным уровнем и не подменяет сцену — он живёт в том же
/// хабе/терминале, получает игровое время от симуляции и не пишет в снимок мира, digest или
/// golden-регрессию.
/// </para>
/// </remarks>
public sealed class MediaStationDesk
{
    /// <summary>Число изданий станции (в пределах <see cref="MediaState.MaxOutlets"/>).</summary>
    public const int OutletCount = 16;

    /// <summary>Максимальное число заголовков для CRT-табло.</summary>
    public const int MaxHeadlineCount = 4;

    /// <summary>Нижняя граница важности станционной новости в шкале СМИ.</summary>
    private const int ImportanceFloor = 350;

    /// <summary>Ширина шкалы важности станционной новости поверх нижней границы.</summary>
    private const int ImportanceSpan = 650;

    /// <summary>Максимальная длина имени актора в сигнале СМИ.</summary>
    private const int MaxActorNameLength = 96;

    private readonly ulong _root;
    private readonly ulong _stationKey;
    private readonly string _stationName;
    private readonly HashSet<ulong> _publishedEvents = new();

    /// <summary>Создаёт стол СМИ для станции и сразу генерирует каталог изданий.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (≥ 0).</param>
    /// <param name="systemIndex">Индекс звёздной системы станции (≥ 0).</param>
    /// <param name="systemName">Название системы для координат статей.</param>
    /// <param name="stationName">Название станции (входит в сид изданий и в тексты).</param>
    /// <param name="faction">Фракция-владелец изданий станции.</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    public MediaStationDesk(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        string systemName,
        string stationName,
        FactionId faction,
        long startSecond = 0L)
    {
        int galaxy = Math.Max(0, galaxyIndex);
        int system = Math.Max(0, systemIndex);
        string systemLine = systemName ?? string.Empty;
        _stationName = NormalizeStationName(stationName);
        _root = MediaSeeds.Root(worldSeed);
        _stationKey = SeedHelper.Combine(
            SeedHelper.FromString(_stationName),
            SeedHelper.FromString(systemLine),
            (ulong)(uint)system,
            (ulong)(uint)galaxy);
        Observer = CosmicEventAddress.System(0, 0, galaxy, -1, system, systemLine);
        long start = Math.Max(0L, startSecond);
        State = new MediaState(worldSeed, start);
        State.GenerateOutlets(_stationKey, OutletCount, faction);
        State.AdvanceTo(start);
    }

    /// <summary>Состояние СМИ станции: издания, лента, подписки и прочитанное.</summary>
    public MediaState State { get; }

    /// <summary>Наблюдатель для координат статей (текущая система станции).</summary>
    public CosmicEventAddress Observer { get; }

    /// <summary>Сколько выпусков было опубликовано столом (для диагностики).</summary>
    public int PublishedEditions { get; private set; }

    /// <summary>Сколько статей было добавлено в ленту столом.</summary>
    public int PublishedArticles { get; private set; }

    /// <summary>Публикует новость табло станции как событие СМИ.</summary>
    /// <param name="news">Новость A-Life (не <see langword="null"/>).</param>
    /// <returns><see langword="true"/>, если новость была опубликована впервые.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="news"/> равен <see langword="null"/>.</exception>
    public bool PublishNews(LivingStationNews news)
    {
        ArgumentNullException.ThrowIfNull(news);
        return PublishNews(news.Code, news.Category, news.Text, news.CreatedSecond, news.ImportancePermille);
    }

    /// <summary>Публикует новость станции, заданную примитивами (удобно для тестов и других источников).</summary>
    /// <param name="code">Стабильный код шаблона новости.</param>
    /// <param name="category">Категория новости A-Life.</param>
    /// <param name="subject">Готовая строка новости (станет темой события).</param>
    /// <param name="createdSecond">Игровая секунда новости (≥ 0).</param>
    /// <param name="importancePermille">Важность новости 0..999.</param>
    /// <returns><see langword="true"/>, если новость была опубликована впервые.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="subject"/> равен <see langword="null"/>.</exception>
    public bool PublishNews(
        string code,
        NewsCategory category,
        string subject,
        long createdSecond,
        int importancePermille)
    {
        ArgumentNullException.ThrowIfNull(subject);
        string text = subject.Trim();
        if (text.Length == 0)
        {
            return false;
        }

        long second = Math.Max(0L, createdSecond);
        ulong eventId = BuildEventId(code, second);
        MediaEventSignal signal = MediaEventSignal.Create(
            KindOf(category),
            Truncate(text, MediaEventSignal.MaxSubjectLength),
            Observer,
            second,
            eventId,
            ImportanceOf(importancePermille),
            DangerOf(category),
            Truncate("Табло станции «" + _stationName + "»: " + text, MediaEventSignal.MaxDetailLength),
            Truncate(_stationName, MaxActorNameLength));
        return PublishSignal(signal);
    }

    /// <summary>
    /// Публикует готовое событие СМИ (война, розыск, контракт, космическое явление) от изданий
    /// станции. Повторное событие с тем же идентификатором игнорируется.
    /// </summary>
    /// <param name="signal">Событие.</param>
    /// <returns><see langword="true"/>, если событие опубликовано впервые.</returns>
    /// <exception cref="ArgumentNullException">Если сигнал равен <see langword="null"/>.</exception>
    public bool PublishSignal(MediaEventSignal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        signal.Validate();
        MediaEventSignal effective = signal.EventId == 0UL
            ? signal with { EventId = DeriveEventId(signal) }
            : signal;
        if (!_publishedEvents.Add(effective.EventId))
        {
            return false;
        }

        MediaEdition edition = State.Publish(effective, null, Observer);
        PublishedEditions++;
        PublishedArticles += edition.Articles.Count;
        AdvanceTo(effective.EventSecond);
        AlignToLatestPublished();
        return true;
    }

    /// <summary>Публикует пачку новостей табло станции, пропуская уже известные.</summary>
    /// <param name="news">Новости (может быть <see langword="null"/>).</param>
    /// <returns>Число впервые опубликованных новостей.</returns>
    public int PublishNews(IReadOnlyList<LivingStationNews>? news)
    {
        if (news is null || news.Count == 0)
        {
            return 0;
        }

        int published = 0;
        for (int i = 0; i < news.Count; i++)
        {
            if (news[i] is not null && PublishNews(news[i]))
            {
                published++;
            }
        }

        return published;
    }

    /// <summary>Продвигает часы стола и ленты вперёд (обратный ход игнорируется).</summary>
    /// <param name="second">Текущая игровая секунда.</param>
    public void AdvanceTo(long second)
    {
        if (second > State.ClockSecond)
        {
            State.AdvanceTo(second);
        }
    }

    /// <summary>Верхние заголовки ленты для CRT-табло терминала.</summary>
    /// <param name="count">Желаемое число строк (1..<see cref="MaxHeadlineCount"/>).</param>
    public string[] CaptureHeadlines(int count = MaxHeadlineCount)
    {
        int limit = Math.Clamp(count, 1, MaxHeadlineCount);
        MediaArticle[] top = State.Feed.CaptureTop(limit);
        var lines = new string[top.Length];
        for (int i = 0; i < top.Length; i++)
        {
            lines[i] = MediaText.FeedLine(top[i]);
        }

        return lines;
    }

    /// <summary>Утренняя сводка Галнета по текущей ленте станции.</summary>
    public MediaGalnetDigest CaptureDigest() => MediaIntegration.BuildDigest(State, State.ClockSecond);

    /// <summary>Метки карты по свежим новостям станции.</summary>
    /// <param name="count">Желаемое число меток (1..64).</param>
    public MediaMapMarker[] CaptureMapMarkers(int count = MediaIntegration.DefaultMarkerLimit)
    {
        int limit = Math.Clamp(count, 1, 64);
        return MediaIntegration.BuildMapMarkers(State, State.ClockSecond, null, limit);
    }

    /// <summary>Наводки на миссии по новостям станции.</summary>
    /// <param name="count">Желаемое число наводок (1..16).</param>
    public MediaMissionLead[] CaptureMissionLeads(int count = MediaIntegration.DefaultMissionLimit)
    {
        int limit = Math.Clamp(count, 1, 16);
        return MediaIntegration.BuildMissionLeads(State, State.ClockSecond, limit);
    }

    private void AlignToLatestPublished()
    {
        MediaArticle[] articles = State.Feed.CaptureArticles();
        long latest = State.ClockSecond;
        for (int i = 0; i < articles.Length; i++)
        {
            if (articles[i].PublishedSecond > latest)
            {
                latest = articles[i].PublishedSecond;
            }
        }

        if (latest > State.ClockSecond)
        {
            State.AdvanceTo(latest);
        }
    }

    private ulong BuildEventId(string code, long second)
    {
        string normalized = string.IsNullOrWhiteSpace(code) ? "station-news" : code.Trim();
        ulong key = SeedHelper.Combine(_stationKey, SeedHelper.FromString(normalized));
        ulong id = MediaSeeds.For(_root, MediaSeedPurpose.ArticleId, key, second, 0);
        return id == 0UL ? 1UL : id;
    }

    private ulong DeriveEventId(MediaEventSignal signal)
    {
        ulong key = SeedHelper.Combine(
            _stationKey,
            SeedHelper.FromString(signal.Subject),
            (ulong)(uint)signal.Kind);
        ulong id = MediaSeeds.For(_root, MediaSeedPurpose.ArticleId, key, signal.EventSecond, 1);
        return id == 0UL ? 1UL : id;
    }

    private static MediaEventKind KindOf(NewsCategory category) => category switch
    {
        NewsCategory.Economy => MediaEventKind.Contract,
        NewsCategory.Security => MediaEventKind.Riot,
        NewsCategory.Shortage => MediaEventKind.Blockade,
        NewsCategory.War => MediaEventKind.War,
        NewsCategory.Diplomacy => MediaEventKind.Generic,
        NewsCategory.Refugee => MediaEventKind.War,
        _ => MediaEventKind.Generic,
    };

    private static int DangerOf(NewsCategory category) => category switch
    {
        NewsCategory.War => 5,
        NewsCategory.Security => 3,
        NewsCategory.Refugee => 3,
        NewsCategory.Shortage => 2,
        NewsCategory.Diplomacy => 2,
        NewsCategory.Economy => 1,
        _ => 0,
    };

    private static int ImportanceOf(int importancePermille)
    {
        int permille = Math.Clamp(importancePermille, 0, 999);
        return Math.Clamp(ImportanceFloor + ((permille * ImportanceSpan) / 1000), 0, 1000);
    }

    private static string NormalizeStationName(string? stationName)
    {
        string name = (stationName ?? string.Empty).Trim();
        return name.Length == 0 ? "ТИХАЯ ПРИСТАНЬ" : Truncate(name, MaxActorNameLength);
    }

    private static string Truncate(string text, int maxLength)
        => text.Length <= maxLength ? text : text[..maxLength];
}