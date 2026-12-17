using System;
using System.Collections.Generic;
using DarkSpace.Core.CosmicEvents;

namespace DarkSpace.Core.Media;

/// <summary>
/// Публикация инопланетного СМИ: заголовок, лид, тело, источник, цитата, мнение, достоверность,
/// точные координаты и время публикации.
/// </summary>
/// <remarks>
/// Статья — неизменяемая запись. Она не входит в снимок мира и не влияет на симуляцию;
/// лента (<see cref="MediaFeed"/>) хранит её копии и отметки о прочтении.
/// </remarks>
public sealed record MediaArticle
{
    /// <summary>Максимальная длина заголовка, символы.</summary>
    public const int MaxTitleLength = 120;

    /// <summary>Максимальная длина лида, символы.</summary>
    public const int MaxLeadLength = 700;

    /// <summary>Максимальная длина абзаца, символы.</summary>
    public const int MaxParagraphLength = 600;

    /// <summary>Минимальное число абзацев тела.</summary>
    public const int MinParagraphs = 2;

    /// <summary>Максимальное число абзацев тела.</summary>
    public const int MaxParagraphs = 5;

    /// <summary>Идентификатор статьи.</summary>
    public required ulong Id { get; init; }

    /// <summary>Идентификатор издания.</summary>
    public required ulong OutletId { get; init; }

    /// <summary>Название издания.</summary>
    public required string OutletName { get; init; }

    /// <summary>Архетип издания.</summary>
    public required MediaOutletKind OutletKind { get; init; }

    /// <summary>Предвзятость издания.</summary>
    public required MediaBias Bias { get; init; }

    /// <summary>Тон издания.</summary>
    public required MediaTone Tone { get; init; }

    /// <summary>Тема публикации.</summary>
    public required MediaTopic Topic { get; init; }

    /// <summary>Тип события.</summary>
    public required MediaEventKind EventKind { get; init; }

    /// <summary>Идентификатор события.</summary>
    public required ulong EventId { get; init; }

    /// <summary>Краткая тема события.</summary>
    public required string Subject { get; init; }

    /// <summary>Точный адрес события.</summary>
    public required CosmicEventAddress Address { get; init; }

    /// <summary>Полная строка координат со всеми уровнями, дистанцией, направлением и датой.</summary>
    public required string CoordinatesFull { get; init; }

    /// <summary>Короткая строка координат для HUD.</summary>
    public required string CoordinatesShort { get; init; }

    /// <summary>Заголовок.</summary>
    public required string Title { get; init; }

    /// <summary>Лид: первый абзац новости.</summary>
    public required string Lead { get; init; }

    /// <summary>Тело статьи: 2–5 абзацев.</summary>
    public required IReadOnlyList<string> Paragraphs { get; init; }

    /// <summary>Строка источника и владельца.</summary>
    public required string SourceLine { get; init; }

    /// <summary>Цитата или комментарий источника.</summary>
    public required string Quote { get; init; }

    /// <summary>Мнение редакции.</summary>
    public required string Opinion { get; init; }

    /// <summary>Статус достоверности.</summary>
    public required MediaVerification Verification { get; init; }

    /// <summary>Важность 0..1000.</summary>
    public required int Importance { get; init; }

    /// <summary>Опасность 0..5.</summary>
    public required int DangerLevel { get; init; }

    /// <summary>Игровая секунда события.</summary>
    public required long EventSecond { get; init; }

    /// <summary>Игровая секунда публикации.</summary>
    public required long PublishedSecond { get; init; }

    /// <summary>Задержка публикации, игровые секунды.</summary>
    public required long DelaySeconds { get; init; }

    /// <summary>Секунда, после которой статья считается устаревшей.</summary>
    public required long ExpireSecond { get; init; }

    /// <summary>Является ли публикация опровержением.</summary>
    public required bool IsRetraction { get; init; }

    /// <summary>Является ли публикация слухом.</summary>
    public required bool IsRumor { get; init; }

    /// <summary>Теги для поиска и фильтров.</summary>
    public required IReadOnlyList<string> Tags { get; init; }

    /// <summary>Уверенность в данных 0..1.</summary>
    public required double Confidence01 { get; init; }

    /// <summary>Сид, из которого построена статья.</summary>
    public required ulong Seed { get; init; }

    /// <summary>Приоритет, выведенный из важности.</summary>
    public MediaPriority Priority => Importance switch
    {
        >= 800 => MediaPriority.Breaking,
        >= 550 => MediaPriority.High,
        >= 300 => MediaPriority.Normal,
        _ => MediaPriority.Low,
    };

    /// <summary>Возраст публикации на указанный момент, секунды.</summary>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    public long AgeSeconds(long nowSecond) => nowSecond <= PublishedSecond ? 0L : nowSecond - PublishedSecond;

    /// <summary>Свежесть 0..1: 1 в момент публикации, 0 после устаревания.</summary>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    public double Freshness01(long nowSecond)
    {
        if (nowSecond < PublishedSecond || nowSecond >= ExpireSecond || ExpireSecond <= PublishedSecond)
        {
            return 0.0;
        }

        long span = ExpireSecond - PublishedSecond;
        double value = 1.0 - ((nowSecond - PublishedSecond) / (double)span);
        return Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>Свежа ли статья на указанный момент.</summary>
    /// <param name="nowSecond">Текущая игровая секунда.</param>
    public bool IsFreshAt(long nowSecond) => nowSecond >= PublishedSecond && nowSecond < ExpireSecond;

    /// <summary>Проверяет инварианты статьи.</summary>
    /// <exception cref="ArgumentException">Если строки пусты, слишком длинны или абзацев не 2–5.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если числа или перечисления вне диапазона.</exception>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Address);
        if (!Enum.IsDefined(typeof(MediaOutletKind), OutletKind)
            || !Enum.IsDefined(typeof(MediaBias), Bias)
            || !Enum.IsDefined(typeof(MediaTone), Tone)
            || !Enum.IsDefined(typeof(MediaTopic), Topic)
            || !Enum.IsDefined(typeof(MediaEventKind), EventKind)
            || !Enum.IsDefined(typeof(MediaVerification), Verification))
        {
            throw new ArgumentOutOfRangeException(nameof(OutletKind), OutletKind, "Неизвестный архетип, стиль, тема или статус статьи.");
        }

        RequireText(OutletName, 96, nameof(OutletName), "Название издания");
        RequireText(Subject, MediaEventSignal.MaxSubjectLength, nameof(Subject), "Тема события");
        RequireText(CoordinatesFull, 1_024, nameof(CoordinatesFull), "Полные координаты");
        RequireText(CoordinatesShort, 512, nameof(CoordinatesShort), "Короткие координаты");
        RequireText(Title, MaxTitleLength, nameof(Title), "Заголовок");
        RequireText(Lead, MaxLeadLength, nameof(Lead), "Лид");
        RequireText(SourceLine, 240, nameof(SourceLine), "Строка источника");
        RequireText(Quote, 320, nameof(Quote), "Цитата");
        RequireText(Opinion, 320, nameof(Opinion), "Мнение");

        if (Paragraphs == null || Paragraphs.Count < MinParagraphs || Paragraphs.Count > MaxParagraphs)
        {
            throw new ArgumentException("Тело статьи должно содержать от 2 до 5 абзацев.", nameof(Paragraphs));
        }

        for (int i = 0; i < Paragraphs.Count; i++)
        {
            RequireText(Paragraphs[i], MaxParagraphLength, nameof(Paragraphs), "Абзац статьи");
        }

        if (Tags == null || Tags.Count > 12)
        {
            throw new ArgumentException("Число тегов статьи не должно превышать 12.", nameof(Tags));
        }

        for (int i = 0; i < Tags.Count; i++)
        {
            RequireText(Tags[i], 32, nameof(Tags), "Тег статьи");
        }

        if (Importance is < 0 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(Importance), Importance, "Важность должна быть 0..1000.");
        }

        if (DangerLevel is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(DangerLevel), DangerLevel, "Опасность должна быть 0..5.");
        }

        if (EventSecond < 0 || PublishedSecond < 0 || DelaySeconds < 0 || ExpireSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(EventSecond), EventSecond, "Время статьи не может быть отрицательным.");
        }

        if (PublishedSecond < EventSecond || DelaySeconds != PublishedSecond - EventSecond)
        {
            throw new ArgumentOutOfRangeException(nameof(DelaySeconds), DelaySeconds, "Задержка не совпадает с временем публикации.");
        }

        if (ExpireSecond < PublishedSecond)
        {
            throw new ArgumentOutOfRangeException(nameof(ExpireSecond), ExpireSecond, "Устаревание не может быть раньше публикации.");
        }

        if (IsRetraction != (Verification == MediaVerification.Retracted))
        {
            throw new ArgumentException("Флаг опровержения не совпадает со статусом достоверности.", nameof(IsRetraction));
        }

        if (IsRumor != (Verification == MediaVerification.Rumor))
        {
            throw new ArgumentException("Флаг слуха не совпадает со статусом достоверности.", nameof(IsRumor));
        }

        if (!double.IsFinite(Confidence01) || Confidence01 is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(Confidence01), Confidence01, "Уверенность должна быть 0..1.");
        }
    }

    private static void RequireText(string? value, int maxLength, string parameterName, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            throw new ArgumentException($"{label} обязателен и не должен превышать {maxLength} символов.", parameterName);
        }
    }
}