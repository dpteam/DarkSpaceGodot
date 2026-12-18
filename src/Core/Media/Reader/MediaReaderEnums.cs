namespace DarkSpace.Core.Media.Reader;

/// <summary>Вкладка панели чтения инопланетных СМИ.</summary>
public enum MediaReaderTab
{
    /// <summary>Лента: все статьи по фильтрам и поиску.</summary>
    Feed = 0,

    /// <summary>Издания: 16 каналов, подписки, приоритеты и счётчики.</summary>
    Outlets = 1,

    /// <summary>Закладки: отложенные статьи.</summary>
    Bookmarks = 2,
}

/// <summary>Порядок сортировки ленты читателя.</summary>
/// <remarks>
/// Все режимы детерминированы и заканчиваются сравнением идентификатора статьи, поэтому
/// одинаковый набор данных всегда даёт одинаковый список.
/// </remarks>
public enum MediaReaderSort
{
    /// <summary>Приоритет подписки, важность, свежесть, идентификатор.</summary>
    Feed = 0,

    /// <summary>Сначала новые публикации.</summary>
    Newest = 1,

    /// <summary>Сначала важные события.</summary>
    Importance = 2,

    /// <summary>Сначала по названию издания, затем по времени.</summary>
    Outlet = 3,
}

/// <summary>Режим заголовка статьи: перевод или инопланетный оригинал.</summary>
public enum MediaReaderTitleMode
{
    /// <summary>Русский перевод заголовка.</summary>
    Translated = 0,

    /// <summary>Инопланетный оригинал, детерминированно выведенный из сида статьи и языка издания.</summary>
    Alien = 1,
}

/// <summary>Вид бейджа статьи или издания.</summary>
public enum MediaReaderBadgeKind
{
    /// <summary>Приоритет публикации (срочно, важно).</summary>
    Priority = 0,

    /// <summary>Статус достоверности.</summary>
    Verification = 1,

    /// <summary>Слух.</summary>
    Rumor = 2,

    /// <summary>Опровержение.</summary>
    Retraction = 3,

    /// <summary>Номер версии события у разных изданий.</summary>
    Version = 4,

    /// <summary>Активная подписка на издание.</summary>
    Subscription = 5,

    /// <summary>Статья в закладках.</summary>
    Bookmark = 6,

    /// <summary>Непрочитанная статья.</summary>
    Unread = 7,

    /// <summary>Свежесть публикации.</summary>
    Freshness = 8,

    /// <summary>Тема публикации.</summary>
    Topic = 9,
}

/// <summary>Тип сегмента озвучки статьи для TTS read-along.</summary>
public enum MediaReadAlongSegmentKind
{
    /// <summary>Заголовок.</summary>
    Headline = 0,

    /// <summary>Лид.</summary>
    Lead = 1,

    /// <summary>Абзац тела.</summary>
    Paragraph = 2,

    /// <summary>Цитата источника.</summary>
    Quote = 3,

    /// <summary>Мнение редакции.</summary>
    Opinion = 4,

    /// <summary>Строка источника.</summary>
    Source = 5,

    /// <summary>Точные координаты и дата.</summary>
    Coordinates = 6,
}
