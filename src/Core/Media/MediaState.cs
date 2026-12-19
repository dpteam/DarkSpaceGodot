using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>
/// Состояние инопланетных СМИ: каталог изданий, лента и операции публикации.
/// </summary>
/// <remarks>
/// <para>
/// Класс объединяет генератор изданий, генератор статей и ленту. Он не входит в снимок мира,
/// не меняет физику/экономику и не зависит от движка: это автономный слой Phase 0.
/// </para>
/// <para>
/// Детерминизм обеспечивается сидами: одинаковые <c>(worldSeed, ownerSeed, index, signal)</c>
/// дают одинаковые издания и статьи. Восстановление из JSON проверяет схему, версии и мировой
/// сид, а повреждённые записи отбрасываются с типизированным статусом.
/// </para>
/// </remarks>
public sealed class MediaState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = MediaSaveState.CurrentSchemaVersion;

    /// <summary>Максимальное число изданий в состоянии.</summary>
    public const int MaxOutlets = 64;

    private readonly List<MediaOutlet> _outlets = new(MaxOutlets);

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Лента новостей.</summary>
    public MediaFeed Feed { get; }

    /// <summary>Генератор изданий.</summary>
    public MediaOutletGenerator OutletGenerator { get; }

    /// <summary>Генератор статей.</summary>
    public MediaArticleGenerator ArticleGenerator { get; }

    /// <summary>Генератор уточнений и опровержений.</summary>
    public MediaCorrectionGenerator CorrectionGenerator { get; }

    /// <summary>Текущая игровая секунда.</summary>
    public long ClockSecond => Feed.ClockSecond;

    /// <summary>Издания в стабильном порядке добавления.</summary>
    public IReadOnlyList<MediaOutlet> Outlets => _outlets;

    /// <summary>Создаёт пустое состояние СМИ.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время отрицательно.</exception>
    public MediaState(ulong worldSeed, long startSecond = 0L)
    {
        WorldSeed = worldSeed;
        Feed = new MediaFeed(startSecond);
        OutletGenerator = new MediaOutletGenerator(worldSeed);
        ArticleGenerator = new MediaArticleGenerator(worldSeed);
        CorrectionGenerator = new MediaCorrectionGenerator(worldSeed);
    }

    /// <summary>Добавляет издание; дубликат по идентификатору игнорируется.</summary>
    /// <param name="outlet">Издание.</param>
    /// <returns><see langword="true"/>, если издание добавлено.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="outlet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если превышен лимит изданий.</exception>
    public bool AddOutlet(MediaOutlet outlet)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        outlet.Validate();
        if (FindOutlet(outlet.Id) != null)
        {
            return false;
        }

        if (_outlets.Count >= MaxOutlets)
        {
            throw new InvalidOperationException("Превышен лимит изданий в состоянии СМИ.");
        }

        _outlets.Add(outlet);
        return true;
    }

    /// <summary>Добавляет набор изданий и возвращает число добавленных.</summary>
    /// <param name="outlets">Издания.</param>
    /// <exception cref="ArgumentNullException">Если набор равен <see langword="null"/>.</exception>
    public int AddOutlets(IEnumerable<MediaOutlet> outlets)
    {
        ArgumentNullException.ThrowIfNull(outlets);
        int added = 0;
        foreach (MediaOutlet outlet in outlets)
        {
            if (AddOutlet(outlet))
            {
                added++;
            }
        }

        return added;
    }

    /// <summary>Генерирует и добавляет набор изданий владельца.</summary>
    /// <param name="ownerSeed">Сид расы, фракции, религии или города.</param>
    /// <param name="count">Число изданий.</param>
    /// <param name="faction">Фракция-владелец.</param>
    /// <returns>Сгенерированные издания.</returns>
    public IReadOnlyList<MediaOutlet> GenerateOutlets(ulong ownerSeed, int count, FactionId faction)
    {
        IReadOnlyList<MediaOutlet> generated = OutletGenerator.GenerateSet(ownerSeed, count, faction);
        AddOutlets(generated);
        return generated;
    }

    /// <summary>Находит издание по идентификатору.</summary>
    /// <param name="outletId">Идентификатор.</param>
    public MediaOutlet? FindOutlet(ulong outletId)
    {
        for (int i = 0; i < _outlets.Count; i++)
        {
            if (_outlets[i].Id == outletId)
            {
                return _outlets[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Публикует событие от выбранных изданий и добавляет статьи в ленту.
    /// </summary>
    /// <param name="signal">Событие.</param>
    /// <param name="outlets">Издания или <see langword="null"/> для всех изданий состояния.</param>
    /// <param name="observer">Наблюдатель для дистанции и направления.</param>
    /// <returns>Выпуск с опубликованными версиями и списком промолчавших изданий.</returns>
    /// <exception cref="ArgumentNullException">Если сигнал равен <see langword="null"/>.</exception>
    public MediaEdition Publish(
        MediaEventSignal signal,
        IReadOnlyList<MediaOutlet>? outlets = null,
        CosmicEventAddress? observer = null)
    {
        ArgumentNullException.ThrowIfNull(signal);
        IReadOnlyList<MediaOutlet> source = outlets ?? _outlets;
        MediaEdition edition = ArticleGenerator.GenerateEdition(source, signal, observer);
        for (int i = 0; i < edition.Articles.Count; i++)
        {
            Feed.Add(edition.Articles[i]);
        }

        return edition;
    }

    /// <summary>Продвигает часы состояния и ленты.</summary>
    /// <param name="targetSecond">Целевая игровая секунда.</param>
    public void AdvanceTo(long targetSecond) => Feed.AdvanceTo(targetSecond);

    /// <summary>Добавляет в состояние готовую медиасеть фракций.</summary>
    /// <param name="network">Медиасеть.</param>
    /// <returns>Число добавленных изданий.</returns>
    /// <exception cref="ArgumentNullException">Если сеть равна <see langword="null"/>.</exception>
    public int AddNetwork(MediaNetwork network)
    {
        ArgumentNullException.ThrowIfNull(network);
        return AddOutlets(network.Outlets);
    }

    /// <summary>
    /// Пытается опубликовать уточнение или опровержение по статье. Если издание решает
    /// промолчать, лента не меняется и возвращается <see langword="null"/>.
    /// </summary>
    /// <param name="original">Исходная статья.</param>
    /// <param name="outlet">Издание, выпускающее уточнение.</param>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    /// <param name="rival">Версия другого издания или <see langword="null"/>.</param>
    /// <returns>Уточнение или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если статья или издание равны <see langword="null"/>.</exception>
    public MediaCorrection? PublishCorrection(
        MediaArticle original,
        MediaOutlet outlet,
        long nowSecond,
        MediaArticle? rival = null)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(outlet);
        MediaCorrection? correction = CorrectionGenerator.TryGenerate(original, outlet, nowSecond, rival);
        if (correction == null)
        {
            return null;
        }

        MediaArticle article = CorrectionGenerator.ToArticle(correction, original, outlet);
        Feed.Add(article);
        return correction;
    }

    /// <summary>Публикует розыскной бюллетень в ленту.</summary>
    /// <param name="bulletin">Бюллетень.</param>
    /// <param name="outlets">Издания или <see langword="null"/> для всех.</param>
    /// <param name="observer">Наблюдатель для координат.</param>
    /// <exception cref="ArgumentNullException">Если бюллетень равен <see langword="null"/>.</exception>
    public MediaEdition PublishWanted(
        MediaWantedBulletin bulletin,
        IReadOnlyList<MediaOutlet>? outlets = null,
        CosmicEventAddress? observer = null)
    {
        ArgumentNullException.ThrowIfNull(bulletin);
        return Publish(bulletin.ToSignal(), outlets, observer);
    }

    /// <summary>Создаёт сохраняемое состояние.</summary>
    public MediaSaveState CaptureSave() => MediaSaveState.Create(WorldSeed, _outlets, Feed);

    /// <summary>Восстанавливает состояние из сохранения с полной проверкой.</summary>
    /// <param name="data">Сохраняемое состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="data"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если схема/версии/сид не совпадают или данные битые.</exception>
    public void RestoreFromSave(MediaSaveState data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы СМИ: {data.SchemaVersion}.");
        }

        if (data.ContentVersion != MediaSeeds.ContentVersion || data.RulesetVersion != MediaSeeds.RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил СМИ не совпадают с конфигурацией.");
        }

        if (data.WorldSeed != WorldSeed)
        {
            throw new InvalidDataException("Мировой сид СМИ не совпадает.");
        }

        MediaSaveState repaired = data.Clamped();
        var outlets = new List<MediaOutlet>(repaired.Outlets.Count);
        var outletIds = new HashSet<ulong>();
        for (int i = 0; i < repaired.Outlets.Count; i++)
        {
            MediaOutletSaveData? outletData = repaired.Outlets[i];
            if (outletData == null || !outletData.TryToOutlet(out MediaOutlet? outlet) || outlet == null
                || !outletIds.Add(outlet.Id))
            {
                throw new InvalidDataException("Некорректное издание в сохранении СМИ.");
            }

            outlets.Add(outlet);
        }

        MediaFeedSaveData feedData = repaired.Feed;
        var articles = new List<MediaArticle>(feedData.Articles.Count);
        var articleIds = new HashSet<ulong>();
        for (int i = 0; i < feedData.Articles.Count; i++)
        {
            MediaArticleSaveData? articleData = feedData.Articles[i];
            if (articleData == null || !articleData.TryToArticle(out MediaArticle? article) || article == null
                || !articleIds.Add(article.Id))
            {
                throw new InvalidDataException("Некорректная статья в сохранении СМИ.");
            }

            articles.Add(article);
        }

        var subscriptions = new List<MediaSubscription>(feedData.Subscriptions.Count);
        var subscriptionIds = new HashSet<ulong>();
        for (int i = 0; i < feedData.Subscriptions.Count; i++)
        {
            MediaSubscriptionSaveData? subscriptionData = feedData.Subscriptions[i];
            if (subscriptionData == null || !outletIds.Contains(subscriptionData.OutletId)
                || !subscriptionIds.Add(subscriptionData.OutletId)
                || subscriptionData.Priority is < 0 or > 3)
            {
                throw new InvalidDataException("Некорректная подписка в сохранении СМИ.");
            }

            subscriptions.Add(new MediaSubscription(
                subscriptionData.OutletId,
                subscriptionData.Enabled,
                subscriptionData.Priority));
        }

        var readIds = new List<ulong>(feedData.ReadArticleIds.Count);
        var readSet = new HashSet<ulong>();
        for (int i = 0; i < feedData.ReadArticleIds.Count; i++)
        {
            ulong readId = feedData.ReadArticleIds[i];
            if (!articleIds.Contains(readId) || !readSet.Add(readId))
            {
                throw new InvalidDataException("Некорректный прочитанный идентификатор в сохранении СМИ.");
            }

            readIds.Add(readId);
        }

        _outlets.Clear();
        _outlets.AddRange(outlets);
        Feed.Restore(
            articles,
            subscriptions,
            readIds,
            feedData.ClockSecond,
            feedData.AddedTotal,
            feedData.DroppedTotal,
            feedData.ReadTotal);
    }

    /// <summary>Сериализует состояние в JSON.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(MediaState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return MediaSaveState.ToJson(state.CaptureSave());
    }

    /// <summary>Десериализует состояние из JSON без исправлений.</summary>
    /// <param name="json">JSON.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версии не совпадают.</exception>
    public static MediaState FromJson(string json)
    {
        MediaSaveState data = MediaSaveState.FromJson(json);
        if (data.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException("Версия схемы СМИ не поддерживается.");
        }

        var state = new MediaState(data.WorldSeed, data.Feed?.ClockSecond ?? 0L);
        state.RestoreFromSave(data);
        return state;
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и типизированный
    /// статус, а частично испорченные поля — <see cref="MediaStateLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON (может быть <see langword="null"/>).</param>
    /// <param name="worldSeed">Ожидаемый мировой сид.</param>
    /// <param name="state">Загруженное состояние; никогда не <see langword="null"/>.</param>
    public static MediaStateLoadStatus TryLoad(string? json, ulong worldSeed, out MediaState state)
    {
        MediaStateLoadStatus status = MediaSaveState.TryLoad(json, out MediaSaveState data);
        if (status is MediaStateLoadStatus.Empty or MediaStateLoadStatus.Corrupt)
        {
            state = new MediaState(worldSeed);
            return status;
        }

        if (data.WorldSeed != worldSeed
            || data.ContentVersion != MediaSeeds.ContentVersion
            || data.RulesetVersion != MediaSeeds.RulesetVersion)
        {
            state = new MediaState(worldSeed);
            return MediaStateLoadStatus.Corrupt;
        }

        try
        {
            var loaded = new MediaState(worldSeed, data.Feed?.ClockSecond ?? 0L);
            loaded.RestoreFromSave(data);
            state = loaded;
            return status;
        }
        catch (InvalidDataException)
        {
            state = new MediaState(worldSeed);
            return MediaStateLoadStatus.Corrupt;
        }
    }
}