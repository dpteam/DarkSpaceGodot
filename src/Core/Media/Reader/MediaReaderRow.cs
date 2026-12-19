using System.Collections.Generic;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Готовая строка списка статей: заголовок в выбранном режиме, подпись, бейджи и флаги.
/// </summary>
/// <remarks>
/// Строка не ссылается на <see cref="MediaArticle"/> и не меняется: панель рисует её как есть,
/// а действия отправляет обратно в <see cref="MediaReaderModel"/> по идентификатору статьи.
/// </remarks>
public sealed record MediaReaderRow
{
    /// <summary>Позиция строки в текущей выдаче (с нуля).</summary>
    public required int Index { get; init; }

    /// <summary>Идентификатор статьи.</summary>
    public required ulong ArticleId { get; init; }

    /// <summary>Идентификатор издания.</summary>
    public required ulong OutletId { get; init; }

    /// <summary>Название издания.</summary>
    public required string OutletName { get; init; }

    /// <summary>Заголовок в выбранном режиме (перевод или инопланетный оригинал).</summary>
    public required string Title { get; init; }

    /// <summary>Подпись строки: дата, тема и важность.</summary>
    public required string Meta { get; init; }

    /// <summary>Компактная строка бейджей для списка.</summary>
    public required string BadgeLine { get; init; }

    /// <summary>Строка выбрана курсором.</summary>
    public required bool IsSelected { get; init; }

    /// <summary>Статья ещё не прочитана.</summary>
    public required bool IsUnread { get; init; }

    /// <summary>Издание в подписке.</summary>
    public required bool IsSubscribed { get; init; }

    /// <summary>Статья в закладках.</summary>
    public required bool IsBookmarked { get; init; }

    /// <summary>Приоритет публикации.</summary>
    public required MediaPriority Priority { get; init; }

    /// <summary>Важность события 0..1000.</summary>
    public required int Importance { get; init; }

    /// <summary>Статус достоверности.</summary>
    public required MediaVerification Verification { get; init; }

    /// <summary>Тема публикации.</summary>
    public required MediaTopic Topic { get; init; }

    /// <summary>Игровая секунда публикации.</summary>
    public required long PublishedSecond { get; init; }

    /// <summary>Полный набор бейджей строки.</summary>
    public required IReadOnlyList<MediaReaderBadge> Badges { get; init; }
}

/// <summary>Строка списка изданий: подписка, приоритет и счётчики статей.</summary>
public sealed record MediaReaderOutletRow
{
    /// <summary>Позиция строки в списке изданий (с нуля).</summary>
    public required int Index { get; init; }

    /// <summary>Идентификатор издания.</summary>
    public required ulong OutletId { get; init; }

    /// <summary>Название издания.</summary>
    public required string Name { get; init; }

    /// <summary>Архетип издания.</summary>
    public required MediaOutletKind Kind { get; init; }

    /// <summary>Подпись архетипа.</summary>
    public required string KindLabel { get; init; }

    /// <summary>Подпись строки: владелец, доверие и частота выпусков.</summary>
    public required string Meta { get; init; }

    /// <summary>Строка выбрана курсором.</summary>
    public required bool IsSelected { get; init; }

    /// <summary>Издание в подписке.</summary>
    public required bool IsSubscribed { get; init; }

    /// <summary>Приоритет подписки 0..3.</summary>
    public required int SubscriptionPriority { get; init; }

    /// <summary>Число статей издания в ленте.</summary>
    public required int ArticleCount { get; init; }

    /// <summary>Число непрочитанных статей издания.</summary>
    public required int UnreadCount { get; init; }

    /// <summary>Наблюдаемая надёжность издания 0..1.</summary>
    public required double Accuracy01 { get; init; }

    /// <summary>Подпись надёжности: «надёжное», «сомнительное» и т.д.</summary>
    public required string AccuracyLabel { get; init; }

    /// <summary>Условия доступа к изданию.</summary>
    public required string AccessLabel { get; init; }
}

/// <summary>Версия события у конкретного издания.</summary>
/// <param name="OutletId">Идентификатор издания.</param>
/// <param name="OutletName">Название издания.</param>
/// <param name="Verification">Достоверность версии.</param>
/// <param name="Title">Заголовок версии.</param>
/// <param name="IsCurrent">Это версия открытой статьи.</param>
public sealed record MediaReaderVersion(
    ulong OutletId,
    string OutletName,
    MediaVerification Verification,
    string Title,
    bool IsCurrent);
