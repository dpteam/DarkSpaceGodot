using System;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>
/// Русские подписи и текстовые представления инопланетных СМИ для HUD, терминала и газеты.
/// </summary>
/// <remarks>
/// Все строки детерминированы: числа форматируются в <see cref="CultureInfo.InvariantCulture"/>,
/// текущая культура не используется. Это позволяет сравнивать вывод в тестах, кооперативе и
/// одиночной игре.
/// </remarks>
public static class MediaText
{
    /// <summary>Название фракции для подписи владельца.</summary>
    /// <param name="faction">Фракция.</param>
    public static string FactionLabel(FactionId faction) => faction switch
    {
        FactionId.OrderOfKeepers => "Орден Хранителей",
        FactionId.VoidSyndicate => "Синдикат Пустоты",
        FactionId.EmpireOfDawn => "Империя Зари",
        FactionId.GreatArchitectCult => "Приход Великого Архитектора",
        FactionId.FreeTradersGuild => "Гильдия вольных торговцев",
        _ => "Ржавые",
    };

    /// <summary>Название архетипа издания.</summary>
    /// <param name="kind">Архетип.</param>
    public static string OutletKindLabel(MediaOutletKind kind) => kind switch
    {
        MediaOutletKind.NewsAgency => "Новостное агентство",
        MediaOutletKind.Tabloid => "Таблоид",
        MediaOutletKind.StateBroadcaster => "Государственное вещание",
        MediaOutletKind.PirateRadio => "Пиратское радио",
        MediaOutletKind.ScienceJournal => "Научный журнал",
        MediaOutletKind.SocialNetwork => "Социальная сеть",
        MediaOutletKind.ReligiousChannel => "Религиозный канал",
        MediaOutletKind.CorporateWire => "Корпоративный телеграф",
        MediaOutletKind.LocalBulletin => "Местный бюллетень",
        MediaOutletKind.OppositionLeaflet => "Оппозиционный листок",
        MediaOutletKind.SatiricalReview => "Сатирическое обозрение",
        MediaOutletKind.TradeBulletin => "Торговый бюллетень",
        MediaOutletKind.MilitaryCommunique => "Военная сводка",
        MediaOutletKind.GossipColumn => "Светская хроника",
        MediaOutletKind.FrontierChronicle => "Хроника фронтира",
        _ => "Информационный брокер",
    };

    /// <summary>Название предвзятости.</summary>
    /// <param name="bias">Предвзятость.</param>
    public static string BiasLabel(MediaBias bias) => bias switch
    {
        MediaBias.Objective => "Объективность",
        MediaBias.Sensational => "Сенсационность",
        MediaBias.Propaganda => "Пропаганда",
        _ => "Оппозиция",
    };

    /// <summary>Название тона.</summary>
    /// <param name="tone">Тон.</param>
    public static string ToneLabel(MediaTone tone) => tone switch
    {
        MediaTone.Neutral => "Нейтральный",
        MediaTone.Sensational => "Сенсационный",
        MediaTone.Official => "Официальный",
        MediaTone.Academic => "Научный",
        MediaTone.Religious => "Религиозный",
        MediaTone.Pirate => "Пиратский",
        MediaTone.Corporate => "Корпоративный",
        MediaTone.Satirical => "Сатирический",
        MediaTone.Military => "Военный",
        _ => "Светский",
    };

    /// <summary>Название аудитории.</summary>
    /// <param name="audience">Аудитория.</param>
    public static string AudienceLabel(MediaAudience audience) => audience switch
    {
        MediaAudience.Local => "Локальная",
        MediaAudience.Regional => "Региональная",
        MediaAudience.Galactic => "Галактическая",
        MediaAudience.Faction => "Фракционная",
        MediaAudience.Religious => "Религиозная",
        MediaAudience.Scientific => "Научная",
        MediaAudience.Underground => "Подпольная",
        MediaAudience.Trade => "Торговая",
        _ => "Военная",
    };

    /// <summary>Название дальности.</summary>
    /// <param name="reach">Дальность.</param>
    public static string ReachLabel(MediaReach reach) => reach switch
    {
        MediaReach.Local => "Локальная",
        MediaReach.Regional => "Регион",
        _ => "Галактика",
    };

    /// <summary>Название темы.</summary>
    /// <param name="topic">Тема.</param>
    public static string TopicLabel(MediaTopic topic) => topic switch
    {
        MediaTopic.Cosmic => "Космос",
        MediaTopic.War => "Война",
        MediaTopic.Politics => "Политика",
        MediaTopic.Economy => "Экономика",
        MediaTopic.Crime => "Преступления",
        MediaTopic.Science => "Наука",
        MediaTopic.Culture => "Культура",
        MediaTopic.Religion => "Религия",
        MediaTopic.Disaster => "Катастрофы",
        _ => "Открытия",
    };

    /// <summary>Название статуса достоверности.</summary>
    /// <param name="verification">Статус.</param>
    public static string VerificationLabel(MediaVerification verification) => verification switch
    {
        MediaVerification.Confirmed => "Подтверждено",
        MediaVerification.Unconfirmed => "Не подтверждено",
        MediaVerification.Rumor => "Слух",
        MediaVerification.Disputed => "Оспорено",
        _ => "Опровергнуто",
    };

    /// <summary>Название приоритета.</summary>
    /// <param name="priority">Приоритет.</param>
    public static string PriorityLabel(MediaPriority priority) => priority switch
    {
        MediaPriority.Low => "Низкий",
        MediaPriority.Normal => "Обычный",
        MediaPriority.High => "Высокий",
        _ => "Срочный",
    };

    /// <summary>Название языка издания.</summary>
    /// <param name="language">Язык.</param>
    public static string LanguageLabel(MediaLanguage language) => language switch
    {
        MediaLanguage.Imperial => "Имперский общий",
        MediaLanguage.KeeperCant => "Канцелярский говор",
        MediaLanguage.SyndicateCode => "Код Синдиката",
        MediaLanguage.ArchitectLiturgical => "Литургический",
        MediaLanguage.TradePidgin => "Торговый пиджин",
        MediaLanguage.ClanPidgin => "Говор кланов",
        MediaLanguage.MachineBinary => "Машинный протокол",
        _ => "Хоровой язык",
    };

    /// <summary>Название типа события.</summary>
    /// <param name="kind">Тип.</param>
    public static string EventKindLabel(MediaEventKind kind) => kind switch
    {
        MediaEventKind.BlackHoleMerger => "Слияние ЧД",
        MediaEventKind.Supernova => "Сверхновая",
        MediaEventKind.Hypernova => "Гиперновая",
        MediaEventKind.GammaRayBurst => "Гамма-всплеск",
        MediaEventKind.StarCollision => "Столкновение звёзд",
        MediaEventKind.PlanetCollision => "Столкновение планет",
        MediaEventKind.AsteroidImpact => "Падение астероида",
        MediaEventKind.PlanetCapture => "Захват планеты",
        MediaEventKind.StarBirth => "Рождение звезды",
        MediaEventKind.StarDeath => "Смерть звезды",
        MediaEventKind.PulsarGlitch => "Глитч пульсара",
        MediaEventKind.MagneticStorm => "Магнитная буря",
        MediaEventKind.RoguePlanet => "Блуждающая планета",
        MediaEventKind.WanderingComet => "Блуждающая комета",
        MediaEventKind.StationDestroyed => "Разрушение станции",
        MediaEventKind.SettlementDestroyed => "Разрушение поселения",
        MediaEventKind.Revolt => "Бунт",
        MediaEventKind.Epidemic => "Эпидемия",
        MediaEventKind.Blockade => "Блокада",
        MediaEventKind.SolarFlare => "Солнечная вспышка",
        MediaEventKind.RadiationStorm => "Радиационный шторм",
        MediaEventKind.GravityAnomaly => "Гравитационная аномалия",
        MediaEventKind.GravitationalLens => "Гравитационная линза",
        MediaEventKind.Wormhole => "Червоточина",
        MediaEventKind.SpaceRift => "Разлом пространства",
        MediaEventKind.SignalSilence => "Тишина в эфире",
        MediaEventKind.Disappearance => "Исчезновение",
        MediaEventKind.War => "Война",
        MediaEventKind.Contract => "Контракт",
        MediaEventKind.PlayerWanted => "Розыск",
        MediaEventKind.RulerChange => "Смена правителя",
        MediaEventKind.Riot => "Беспорядки",
        MediaEventKind.Disaster => "Катастрофа",
        MediaEventKind.Discovery => "Открытие",
        _ => "Событие",
    };

    /// <summary>Название семейства событий.</summary>
    /// <param name="family">Семейство.</param>
    public static string EventFamilyLabel(MediaEventFamily family) => family switch
    {
        MediaEventFamily.BlackHole => "Чёрные дыры",
        MediaEventFamily.Stellar => "Звёзды",
        MediaEventFamily.Collision => "Столкновения",
        MediaEventFamily.Civilization => "Цивилизация",
        MediaEventFamily.Social => "Общество",
        MediaEventFamily.Crime => "Преступления",
        MediaEventFamily.Science => "Наука",
        MediaEventFamily.Silence => "Тишина",
        MediaEventFamily.Disaster => "Катастрофы",
        _ => "Прочее",
    };

    /// <summary>Подпись частоты выпусков: «каждые 15 мин».</summary>
    /// <param name="seconds">Интервал, игровые секунды.</param>
    public static string FrequencyLabel(long seconds)
    {
        long safe = Math.Max(60L, seconds);
        if (safe < 3_600L)
        {
            long minutes = Math.Max(1L, (safe + 59L) / 60L);
            return "каждые " + minutes.ToString(CultureInfo.InvariantCulture) + " мин";
        }

        if (safe < 86_400L)
        {
            long hours = Math.Max(1L, (safe + 3_599L) / 3_600L);
            return "каждые " + hours.ToString(CultureInfo.InvariantCulture) + " ч";
        }

        long days = Math.Max(1L, (safe + 86_399L) / 86_400L);
        return "каждые " + days.ToString(CultureInfo.InvariantCulture) + " сут";
    }

    /// <summary>Подпись свежести 0..1.</summary>
    /// <param name="freshness">Свежесть.</param>
    public static string FreshnessLabel(double freshness)
    {
        if (!double.IsFinite(freshness) || freshness <= 0.0)
        {
            return "устарело";
        }

        if (freshness >= 0.75)
        {
            return "свежая";
        }

        return freshness >= 0.35 ? "остывает" : "старая";
    }

    /// <summary>Строка издания для списка подписок.</summary>
    /// <param name="outlet">Издание.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outlet"/> равен <see langword="null"/>.</exception>
    public static string OutletLine(MediaOutlet outlet)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{outlet.Logo} {outlet.Name} · {OutletKindLabel(outlet.Kind)} · {outlet.OwnerName} · "
            + $"доверие {outlet.Trust}/100 · {FrequencyLabel(outlet.PublicationIntervalSeconds)}");
    }

    /// <summary>Короткая строка статьи для HUD.</summary>
    /// <param name="article">Статья.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public static string ArticleHudLine(MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        string title = Trim(article.Title, 64);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"[{VerificationLabel(article.Verification)}] {title} — {article.OutletName} · {article.CoordinatesShort}");
    }

    /// <summary>Строка ленты с приоритетом и временем.</summary>
    /// <param name="article">Статья.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public static string FeedLine(MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{PriorityLabel(article.Priority)} · {MediaAddressFormatter.FormatDateShort(article.PublishedSecond)} · "
            + $"{article.OutletName} · {article.Title}");
    }

    /// <summary>Полный текст для терминала: заголовок, лид, тело, цитата, мнение и статус.</summary>
    /// <param name="article">Статья.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public static string ArticleTerminalText(MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        var builder = new StringBuilder(1_024);
        builder.AppendLine(article.Title);
        builder.AppendLine(article.OutletName + " · " + MediaAddressFormatter.FormatDate(article.PublishedSecond));
        builder.AppendLine(article.CoordinatesFull);
        builder.AppendLine();
        builder.AppendLine(article.Lead);
        for (int i = 0; i < article.Paragraphs.Count; i++)
        {
            builder.AppendLine();
            builder.AppendLine(article.Paragraphs[i]);
        }

        builder.AppendLine();
        builder.AppendLine(article.Quote);
        builder.AppendLine(article.Opinion);
        builder.AppendLine(article.SourceLine);
        builder.AppendLine("Статус: " + VerificationLabel(article.Verification));
        return builder.ToString();
    }

    /// <summary>Текст «газеты»: заголовок, лид и тело без служебных строк.</summary>
    /// <param name="article">Статья.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public static string ArticleNewspaperText(MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        var builder = new StringBuilder(1_024);
        builder.AppendLine(article.Title);
        builder.AppendLine(article.Lead);
        for (int i = 0; i < article.Paragraphs.Count; i++)
        {
            builder.AppendLine();
            builder.AppendLine(article.Paragraphs[i]);
        }

        builder.AppendLine();
        builder.AppendLine(article.SourceLine);
        return builder.ToString();
    }

    private static string Trim(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        return maxLength <= 1 ? text.Substring(0, maxLength) : text.Substring(0, maxLength - 1) + "…";
    }
}