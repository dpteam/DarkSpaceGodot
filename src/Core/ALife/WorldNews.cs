namespace DarkSpace.Core.ALife;

/// <summary>Категория новости мира (для фильтрации/UI в Phase 1).</summary>
public enum NewsCategory
{
    /// <summary>Экономика/рынок.</summary>
    Economy = 0,

    /// <summary>Культура/праздники.</summary>
    Culture = 1,

    /// <summary>Безопасность/забастовки.</summary>
    Security = 2,

    /// <summary>Дефицит товара.</summary>
    Shortage = 3,

/// <summary>Война, фронт, блокада, военный заказ.</summary>
    War = 4,

    /// <summary>Дипломатия: союзы, перемирия, разрыв соглашений.</summary>
    Diplomacy = 5,

    /// <summary>Потоки беженцев и гуманитарные последствия войны.</summary>
    Refugee = 6,

    /// <summary>Космическое событие A-Life: сверхновая, слияние ЧД, магнитная буря, разрушение станции.</summary>
    Cosmic = 7,
}

/// <summary>
/// Новость мира A-Life (детерминированная запись для ленты станции/UI).
/// </summary>
/// <param name="NewsId">Детерминированный идентификатор новости (хеш от сида/клетки/секунды/счётчика).</param>
/// <param name="CreatedSecond">Игровая секунда создания.</param>
/// <param name="Category">Категория.</param>
/// <param name="Code">Стабильный строковый код шаблона (например, <c>festival-start</c>).</param>
/// <param name="SourceSystem">Система-источник.</param>
/// <param name="Text">Готовый русский текст (инвариантная культура).</param>
/// <param name="Importance">Важность 0..1000.</param>
/// <param name="ExpireSecond">Секунда, после которой новость можно считать устаревшей.</param>
public sealed record WorldNewsItem(
    ulong NewsId,
    long CreatedSecond,
    NewsCategory Category,
    string Code,
    SystemKey SourceSystem,
    string Text,
    int Importance,
    long ExpireSecond);
