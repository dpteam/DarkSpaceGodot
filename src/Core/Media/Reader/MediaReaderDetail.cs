using System.Collections.Generic;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Развёрнутая статья для панели чтения: заголовок и оригинал, издание, дата, точные координаты,
/// бейджи версий/слухов, тело, цитата, мнение, другие версии и сценарий озвучки.
/// </summary>
/// <remarks>
/// Все строки уже отформатированы в инвариантной культуре ядром СМИ
/// (<see cref="MediaAddressFormatter"/>, <see cref="MediaText"/>) и не зависят от шрифта.
/// Панель только рисует поля и не собирает текст сама.
/// </remarks>
public sealed record MediaReaderDetail
{
    /// <summary>Исходная статья.</summary>
    public required MediaArticle Article { get; init; }

    /// <summary>Заголовок в выбранном режиме.</summary>
    public required string Title { get; init; }

    /// <summary>Инопланетное начертание заголовка.</summary>
    public required string AlienTitle { get; init; }

    /// <summary>Вторая строка заголовка: перевод или подпись оригинала.</summary>
    public required string SubtitleLine { get; init; }

    /// <summary>Строка издания: логотип, название, владелец, предвзятость.</summary>
    public required string OutletLine { get; init; }

    /// <summary>Строка даты публикации по игровому времени.</summary>
    public required string DateLine { get; init; }

    /// <summary>Полные координаты события: уровни, дистанция, направление и дата.</summary>
    public required string CoordinatesLine { get; init; }

    /// <summary>Короткие координаты для компактной подписи.</summary>
    public required string CoordinatesShortLine { get; init; }

    /// <summary>Строка статуса: достоверность, уверенность, опасность и важность.</summary>
    public required string StatusLine { get; init; }

    /// <summary>Бейджи статьи (версия, приоритет, слух, свежесть и т.д.).</summary>
    public required IReadOnlyList<MediaReaderBadge> Badges { get; init; }

    /// <summary>Лид статьи.</summary>
    public required string Lead { get; init; }

    /// <summary>Абзацы тела статьи.</summary>
    public required IReadOnlyList<string> Paragraphs { get; init; }

    /// <summary>Цитата источника.</summary>
    public required string Quote { get; init; }

    /// <summary>Мнение редакции.</summary>
    public required string Opinion { get; init; }

    /// <summary>Строка источника и владельца.</summary>
    public required string SourceLine { get; init; }

    /// <summary>Свежесть 0..1 на момент выдачи.</summary>
    public required double Freshness01 { get; init; }

    /// <summary>Статья прочитана.</summary>
    public required bool IsRead { get; init; }

    /// <summary>Издание в подписке.</summary>
    public required bool IsSubscribed { get; init; }

    /// <summary>Статья в закладках.</summary>
    public required bool IsBookmarked { get; init; }

    /// <summary>Номер версии события (с нуля) или −1, если версия одна.</summary>
    public required int VersionIndex { get; init; }

    /// <summary>Число версий события в ленте.</summary>
    public required int VersionCount { get; init; }

    /// <summary>Версии того же события у других изданий (включая текущую).</summary>
    public required IReadOnlyList<MediaReaderVersion> Versions { get; init; }

    /// <summary>Сценарий чтения вслух для TTS read-along.</summary>
    public required MediaReadAlongScript ReadAlong { get; init; }

    /// <summary>Перевод и словарь инопланетного заголовка.</summary>
    public required MediaTranslationResult Translation { get; init; }

    /// <summary>Редакционная линия издания.</summary>
    public required string EditorialLine { get; init; }

    /// <summary>Строка репутации издания по ленте.</summary>
    public required string StandingLine { get; init; }

    /// <summary>Строка доступа: свободный, подписка или допуск.</summary>
    public required string AccessLine { get; init; }

    /// <summary>Строка версий: слухи и опровержения по тому же событию.</summary>
    public required string CorrectionLine { get; init; }

    /// <summary>Строка наводки на миссию или пустая строка.</summary>
    public required string MissionLine { get; init; }

    /// <summary>Есть ли несколько версий события.</summary>
    public bool HasVersions => VersionCount > 1;
}
