using System;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Media;

/// <summary>Отношение издания к событию и его актору.</summary>
public enum MediaStance
{
    /// <summary>Поддержка: издание на стороне актора.</summary>
    Supportive = 0,

    /// <summary>Сочувствие: мягкая подача и контекст в пользу актора.</summary>
    Sympathetic = 1,

    /// <summary>Нейтральное наблюдение.</summary>
    Neutral = 2,

    /// <summary>Скепсис: вопросы, оговорки и поиск мотивов.</summary>
    Skeptical = 3,

    /// <summary>Враждебность: обвинения, разоблачения и требовательные заголовки.</summary>
    Hostile = 4,
}

/// <summary>Готовая редакционная линия издания для карточки статьи.</summary>
/// <param name="Stance">Отношение к событию.</param>
/// <param name="StanceLabel">Русская подпись отношения.</param>
/// <param name="Frame">Рамка подачи (сенсация, проверка, официальная линия).</param>
/// <param name="Line">Готовая строка для UI.</param>
public sealed record MediaEditorialView(
    MediaStance Stance,
    string StanceLabel,
    string Frame,
    string Line);

/// <summary>
/// Редакционная линия издания: предвзятость, тон и отношения фракций, сведённые в позицию
/// по конкретному событию.
/// </summary>
/// <remarks>
/// <para>
/// Линия — производная величина: она не меняет текст статьи и не хранится в сейве. Она нужна
/// Галнету, карточке события и миссиям, чтобы игрок видел, почему два издания пишут об одном
/// событии по-разному.
/// </para>
/// <para>
/// Все решения детерминированы таблицей отношений фракций и стилем издания; системные часы,
/// ГПСЧ и строковые хеши не используются.
/// </para>
/// </remarks>
public static class MediaEditorialLine
{
    /// <summary>Строит линию издания по событию.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="signal">Событие.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static MediaEditorialView Describe(MediaOutlet outlet, MediaEventSignal signal)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(signal);
        MediaStance stance = StanceOf(outlet.Bias, outlet.OwnerFaction, signal.ActorFaction, signal.Topic, outlet.Kind);
        string frame = FrameLabel(outlet.Bias, outlet.Tone, signal.Topic);
        string label = StanceLabel(stance);
        string line = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"Линия: {outlet.OwnerName} — {label} · {frame}");
        return new MediaEditorialView(stance, label, frame, line);
    }

    /// <summary>Строит линию издания по уже опубликованной статье.</summary>
    /// <param name="outlet">Издание.</param>
    /// <param name="article">Статья.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static MediaEditorialView Describe(MediaOutlet outlet, MediaArticle article)
    {
        ArgumentNullException.ThrowIfNull(outlet);
        ArgumentNullException.ThrowIfNull(article);
        MediaStance stance = StanceOf(outlet.Bias, outlet.OwnerFaction, null, article.Topic, outlet.Kind);
        string frame = FrameLabel(outlet.Bias, outlet.Tone, article.Topic);
        string label = StanceLabel(stance);
        string line = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"Линия: {outlet.OwnerName} — {label} · {frame}");
        return new MediaEditorialView(stance, label, frame, line);
    }

    /// <summary>Вычисляет отношение издания к событию.</summary>
    /// <param name="bias">Предвзятость издания.</param>
    /// <param name="owner">Фракция-владелец.</param>
    /// <param name="actor">Фракция актора или <see langword="null"/>.</param>
    /// <param name="topic">Тема события.</param>
    /// <param name="kind">Архетип издания.</param>
    public static MediaStance StanceOf(
        MediaBias bias,
        FactionId owner,
        FactionId? actor,
        MediaTopic topic,
        MediaOutletKind kind)
    {
        int score = 0;
        if (actor.HasValue)
        {
            score += FactionRelation(owner, actor.Value);
        }

        score += bias switch
        {
            MediaBias.Propaganda => 1,
            MediaBias.Opposition => -1,
            MediaBias.Sensational => 0,
            _ => 0,
        };

        if (kind == MediaOutletKind.StateBroadcaster)
        {
            score += topic is MediaTopic.Politics or MediaTopic.War ? 1 : 0;
        }
        else if (kind == MediaOutletKind.MilitaryCommunique)
        {
            score += topic is MediaTopic.War or MediaTopic.Crime ? 1 : 0;
        }
        else if (kind is MediaOutletKind.PirateRadio or MediaOutletKind.OppositionLeaflet)
        {
            score -= topic is MediaTopic.Politics or MediaTopic.War ? 1 : 0;
        }
        else if (kind == MediaOutletKind.SatiricalReview)
        {
            score -= 1;
        }

        return score switch
        {
            >= 2 => MediaStance.Supportive,
            1 => MediaStance.Sympathetic,
            0 => MediaStance.Neutral,
            -1 => MediaStance.Skeptical,
            _ => MediaStance.Hostile,
        };
    }

    /// <summary>Рамка подачи издания по теме.</summary>
    /// <param name="bias">Предвзятость.</param>
    /// <param name="tone">Тон.</param>
    /// <param name="topic">Тема.</param>
    public static string FrameLabel(MediaBias bias, MediaTone tone, MediaTopic topic)
    {
        if (bias == MediaBias.Propaganda)
        {
            return topic is MediaTopic.War or MediaTopic.Politics ? "официальная линия фронта" : "официальная линия";
        }

        if (bias == MediaBias.Opposition)
        {
            return topic is MediaTopic.Politics or MediaTopic.War ? "недоверие к власти" : "поиск скрытых мотивов";
        }

        if (bias == MediaBias.Sensational || tone is MediaTone.Sensational or MediaTone.Gossip)
        {
            return "сенсация и слухи";
        }

        return tone switch
        {
            MediaTone.Academic => "проверка приборов",
            MediaTone.Official => "сводка без эмоций",
            MediaTone.Corporate => "рыночная аналитика",
            MediaTone.Religious => "знамение и толкование",
            MediaTone.Pirate => "прямой эфир",
            MediaTone.Satirical => "ирония и пародия",
            MediaTone.Military => "фронтовая сводка",
            _ => "наблюдение и факты",
        };
    }

    /// <summary>Русская подпись отношения.</summary>
    /// <param name="stance">Отношение.</param>
    public static string StanceLabel(MediaStance stance) => stance switch
    {
        MediaStance.Supportive => "поддержка",
        MediaStance.Sympathetic => "сочувствие",
        MediaStance.Neutral => "нейтрально",
        MediaStance.Skeptical => "скепсис",
        _ => "враждебно",
    };

    /// <summary>
    /// Отношение двух фракций от −2 (вражда) до 2 (союз). Таблица симметрична.
    /// </summary>
    /// <param name="left">Первая фракция.</param>
    /// <param name="right">Вторая фракция.</param>
    public static int FactionRelation(FactionId left, FactionId right)
    {
        if (left == right)
        {
            return 2;
        }

        FactionId low = left < right ? left : right;
        FactionId high = left < right ? right : left;
        return (low, high) switch
        {
            (FactionId.OrderOfKeepers, FactionId.VoidSyndicate) => -2,
            (FactionId.OrderOfKeepers, FactionId.EmpireOfDawn) => -1,
            (FactionId.OrderOfKeepers, FactionId.GreatArchitectCult) => -2,
            (FactionId.OrderOfKeepers, FactionId.FreeTradersGuild) => 0,
            (FactionId.OrderOfKeepers, FactionId.RustRaiders) => -1,
            (FactionId.VoidSyndicate, FactionId.EmpireOfDawn) => -2,
            (FactionId.VoidSyndicate, FactionId.GreatArchitectCult) => 0,
            (FactionId.VoidSyndicate, FactionId.FreeTradersGuild) => 0,
            (FactionId.VoidSyndicate, FactionId.RustRaiders) => 1,
            (FactionId.EmpireOfDawn, FactionId.GreatArchitectCult) => 1,
            (FactionId.EmpireOfDawn, FactionId.FreeTradersGuild) => 0,
            (FactionId.EmpireOfDawn, FactionId.RustRaiders) => -2,
            (FactionId.GreatArchitectCult, FactionId.FreeTradersGuild) => 0,
            (FactionId.GreatArchitectCult, FactionId.RustRaiders) => -1,
            _ => -1,
        };
    }
}