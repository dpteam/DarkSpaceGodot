using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Media.Reader;

/// <summary>Сегмент озвучки статьи: что читать, с какой миллисекунды и сколько.</summary>
/// <param name="Index">Порядковый номер сегмента (с нуля).</param>
/// <param name="Kind">Тип сегмента.</param>
/// <param name="Text">Текст для TTS и субтитра.</param>
/// <param name="StartMs">Начало сегмента от старта чтения, миллисекунды.</param>
/// <param name="DurationMs">Длительность сегмента, миллисекунды.</param>
public sealed record MediaReadAlongSegment(
    int Index,
    MediaReadAlongSegmentKind Kind,
    string Text,
    long StartMs,
    long DurationMs)
{
    /// <summary>Конец сегмента, миллисекунды.</summary>
    public long EndMs => StartMs + DurationMs;
}

/// <summary>
/// Готовый сценарий чтения статьи вслух: сегменты, общая длительность, число слов и плоский
/// текст для TTS.
/// </summary>
/// <remarks>
/// Сценарий не содержит таймера и не читает системные часы: позицию ведёт
/// <see cref="MediaReadAlongSession"/>, которой время передаёт вызывающая сторона (дельта кадра
/// в UI или явные миллисекунды в тестах).
/// </remarks>
public sealed class MediaReadAlongScript
{
    /// <summary>Пустой сценарий.</summary>
    public static MediaReadAlongScript Empty { get; } = new(Array.Empty<MediaReadAlongSegment>(), 0L, 0, string.Empty, 0L);

    /// <summary>Создаёт сценарий чтения.</summary>
    /// <param name="segments">Сегменты в порядке чтения.</param>
    /// <param name="totalDurationMs">Общая длительность, миллисекунды.</param>
    /// <param name="wordCount">Число слов.</param>
    /// <param name="speechText">Плоский текст для TTS.</param>
    /// <param name="articleId">Идентификатор статьи.</param>
    public MediaReadAlongScript(
        IReadOnlyList<MediaReadAlongSegment> segments,
        long totalDurationMs,
        int wordCount,
        string speechText,
        ulong articleId)
    {
        Segments = segments;
        TotalDurationMs = totalDurationMs;
        WordCount = wordCount;
        SpeechText = speechText;
        ArticleId = articleId;
    }

    /// <summary>Сегменты в порядке чтения.</summary>
    public IReadOnlyList<MediaReadAlongSegment> Segments { get; }

    /// <summary>Общая длительность чтения, миллисекунды.</summary>
    public long TotalDurationMs { get; }

    /// <summary>Число слов в сценарии.</summary>
    public int WordCount { get; }

    /// <summary>Плоский текст для TTS.</summary>
    public string SpeechText { get; }

    /// <summary>Идентификатор статьи.</summary>
    public ulong ArticleId { get; }

    /// <summary>Есть ли что читать.</summary>
    public bool HasSpeech => Segments.Count > 0 && TotalDurationMs > 0L;

    /// <summary>Индекс сегмента на указанный момент; −1 после конца.</summary>
    /// <param name="elapsedMs">Прошедшие миллисекунды.</param>
    public int SegmentIndexAt(long elapsedMs)
    {
        if (!HasSpeech || elapsedMs < 0L)
        {
            return -1;
        }

        for (int i = 0; i < Segments.Count; i++)
        {
            MediaReadAlongSegment segment = Segments[i];
            if (elapsedMs >= segment.StartMs && elapsedMs < segment.EndMs)
            {
                return i;
            }
        }

        return elapsedMs >= TotalDurationMs ? -1 : Segments.Count - 1;
    }

    /// <summary>Сегмент на указанный момент или <see langword="null"/>.</summary>
    /// <param name="elapsedMs">Прошедшие миллисекунды.</param>
    public MediaReadAlongSegment? SegmentAt(long elapsedMs)
    {
        int index = SegmentIndexAt(elapsedMs);
        return index < 0 ? null : Segments[index];
    }
}

/// <summary>
/// Детерминированный сценарий чтения статьи вслух: заголовок, лид, абзацы, цитата, мнение,
/// координаты и источник.
/// </summary>
/// <remarks>
/// Длительность сегмента оценивается по числу слов (<see cref="WordsPerMinute"/>) и паузам на
/// пунктуации, поэтому она не зависит от реального синтезатора и воспроизводится в тестах.
/// Никаких системных часов, ГПСЧ и культуры: только инвариантные числа и порядковое сравнение.
/// </remarks>
public static class MediaReadAlongBuilder
{
    /// <summary>Темп чтения диктора, слов в минуту.</summary>
    public const int WordsPerMinute = 150;

    /// <summary>Минимальная длительность сегмента, миллисекунды.</summary>
    public const long MinSegmentMs = 1_200L;

    /// <summary>Пауза на запятой или тире, миллисекунды.</summary>
    public const long ShortPauseMs = 120L;

    /// <summary>Пауза на конце предложения, миллисекунды.</summary>
    public const long SentencePauseMs = 260L;

    private static readonly char[] SentenceMarks = { '.', '!', '?', '…' };
    private static readonly char[] ShortPauseMarks = { ',', ';', ':', '—', '-' };

    /// <summary>Строит сценарий чтения статьи.</summary>
    /// <param name="article">Статья.</param>
    /// <param name="renderedTitle">Заголовок в выбранном режиме или <see langword="null"/> для русского.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="article"/> равен <see langword="null"/>.</exception>
    public static MediaReadAlongScript Build(MediaArticle article, string? renderedTitle = null)
    {
        ArgumentNullException.ThrowIfNull(article);
        var segments = new List<MediaReadAlongSegment>(MediaArticle.MaxParagraphs + 6);
        long cursor = 0L;
        int words = 0;

        string headline = string.IsNullOrWhiteSpace(renderedTitle) ? article.Title : renderedTitle;
        Add(segments, MediaReadAlongSegmentKind.Headline, headline, ref cursor, ref words);
        Add(segments, MediaReadAlongSegmentKind.Lead, article.Lead, ref cursor, ref words);
        for (int i = 0; i < article.Paragraphs.Count; i++)
        {
            Add(segments, MediaReadAlongSegmentKind.Paragraph, article.Paragraphs[i], ref cursor, ref words);
        }

        Add(segments, MediaReadAlongSegmentKind.Quote, article.Quote, ref cursor, ref words);
        Add(segments, MediaReadAlongSegmentKind.Opinion, article.Opinion, ref cursor, ref words);
        Add(segments, MediaReadAlongSegmentKind.Coordinates, article.CoordinatesFull, ref cursor, ref words);
        Add(segments, MediaReadAlongSegmentKind.Source, article.SourceLine, ref cursor, ref words);

        var speech = new StringBuilder(1_024);
        for (int i = 0; i < segments.Count; i++)
        {
            if (speech.Length > 0)
            {
                speech.Append(' ');
            }

            speech.Append(segments[i].Text);
        }

        return new MediaReadAlongScript(segments, cursor, words, speech.ToString(), article.Id);
    }

    /// <summary>Оценивает длительность чтения текста, миллисекунды.</summary>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    public static long EstimateDurationMs(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return MinSegmentMs;
        }

        long words = CountWords(text);
        long spoken = (words * 60_000L) / WordsPerMinute;
        long pauses = 0L;
        for (int i = 0; i < text.Length; i++)
        {
            char symbol = text[i];
            if (Array.IndexOf(SentenceMarks, symbol) >= 0)
            {
                pauses += SentencePauseMs;
            }
            else if (Array.IndexOf(ShortPauseMarks, symbol) >= 0)
            {
                pauses += ShortPauseMs;
            }
        }

        return Math.Max(MinSegmentMs, spoken + pauses);
    }

    /// <summary>Считает слова в тексте (разделитель — любой пробельный символ).</summary>
    /// <param name="text">Текст (может быть <see langword="null"/>).</param>
    public static int CountWords(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        int count = 0;
        bool inWord = false;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }

        return count;
    }

    private static void Add(
        List<MediaReadAlongSegment> segments,
        MediaReadAlongSegmentKind kind,
        string? text,
        ref long cursor,
        ref int words)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        long duration = EstimateDurationMs(text);
        segments.Add(new MediaReadAlongSegment(segments.Count, kind, text.Trim(), cursor, duration));
        cursor += duration;
        words += CountWords(text);
    }
}

/// <summary>
/// Состояние чтения статьи вслух: позиция, текущий сегмент и прогресс.
/// </summary>
/// <remarks>
/// Время передаёт вызывающая сторона (<see cref="Advance"/>), поэтому сессия полностью
/// детерминирована и тестируется без движка и без реальных часов.
/// </remarks>
public sealed class MediaReadAlongSession
{
    /// <summary>Создаёт сессию чтения для сценария.</summary>
    /// <param name="script">Сценарий (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="script"/> равен <see langword="null"/>.</exception>
    public MediaReadAlongSession(MediaReadAlongScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        Script = script;
    }

    /// <summary>Сценарий чтения.</summary>
    public MediaReadAlongScript Script { get; }

    /// <summary>Прошедшие миллисекунды.</summary>
    public long ElapsedMs { get; private set; }

    /// <summary>Идёт ли чтение (не на паузе и не закончено).</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Текущий сегмент или <see langword="null"/>.</summary>
    public MediaReadAlongSegment? Current => Script.SegmentAt(ElapsedMs);

    /// <summary>Индекс текущего сегмента или −1.</summary>
    public int CurrentIndex => Script.SegmentIndexAt(ElapsedMs);

    /// <summary>Прогресс 0..1.</summary>
    public double Progress01
    {
        get
        {
            if (Script.TotalDurationMs <= 0L)
            {
                return 0.0;
            }

            double value = ElapsedMs / (double)Script.TotalDurationMs;
            return Math.Clamp(value, 0.0, 1.0);
        }
    }

    /// <summary>Чтение завершено.</summary>
    public bool IsFinished => Script.TotalDurationMs <= 0L || ElapsedMs >= Script.TotalDurationMs;

    /// <summary>Запускает или ставит чтение на паузу.</summary>
    public void TogglePlay()
    {
        if (IsFinished)
        {
            ElapsedMs = 0L;
            IsPlaying = Script.HasSpeech;
            return;
        }

        IsPlaying = !IsPlaying;
    }

    /// <summary>Продвигает чтение на дельту, если оно не на паузе.</summary>
    /// <param name="deltaMs">Дельта времени, миллисекунды (отрицательная игнорируется).</param>
    /// <returns>Текущий сегмент после продвижения.</returns>
    public MediaReadAlongSegment? Advance(long deltaMs)
    {
        if (deltaMs <= 0L || !IsPlaying)
        {
            return Current;
        }

        Seek(ElapsedMs + deltaMs);
        if (IsFinished)
        {
            IsPlaying = false;
        }

        return Current;
    }

    /// <summary>Перемещает чтение на указанную позицию.</summary>
    /// <param name="elapsedMs">Позиция, миллисекунды (клампится в 0..длительность).</param>
    public void Seek(long elapsedMs)
    {
        ElapsedMs = Math.Clamp(elapsedMs, 0L, Math.Max(0L, Script.TotalDurationMs));
    }

    /// <summary>Начинает чтение с начала.</summary>
    public void Restart()
    {
        ElapsedMs = 0L;
        IsPlaying = Script.HasSpeech;
    }

    /// <summary>Останавливает чтение и сбрасывает позицию.</summary>
    public void Reset()
    {
        ElapsedMs = 0L;
        IsPlaying = false;
    }
}
