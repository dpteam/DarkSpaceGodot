using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Karaoke;

/// <summary>Описание песни музыкального автомата «Хиты смены» (лор, темп, текст и музыкальная палитра).</summary>
public sealed class KaraokeSongDefinition
{
    /// <summary>Создаёт неизменяемое описание песни.</summary>
    /// <param name="id">Стабильный латинский идентификатор.</param>
    /// <param name="title">Название песни.</param>
    /// <param name="performer">Исполнитель по лору станции.</param>
    /// <param name="tagline">Короткий слоган на афише.</param>
    /// <param name="bpm">Темп, ударов в минуту.</param>
    /// <param name="colorRgb">Акцентный цвет 0xRRGGBB для панели.</param>
    /// <param name="lyricLines">Строки песни (по 4 доли каждая).</param>
    /// <param name="jokeLines">Шутливые реплики после номера (выбираются сидом).</param>
    /// <param name="rootMidi">Корневая нота MIDI для аккомпанемента.</param>
    /// <param name="minorScale">Минорная ли раскладка аккордов.</param>
    /// <param name="melodySemitones">Мелодия по долям (16 долей лупа, −99 — пауза), полутоны от корня.</param>
    /// <param name="bassSemitones">Корни баса по тактам (4 такта), полутоны от корня.</param>
    /// <param name="pickupChance">Вероятность дополнительной ноты на «и» доли (0..1).</param>
    public KaraokeSongDefinition(
        string id,
        string title,
        string performer,
        string tagline,
        int bpm,
        uint colorRgb,
        string[] lyricLines,
        string[] jokeLines,
        int rootMidi,
        bool minorScale,
        int[] melodySemitones,
        int[] bassSemitones,
        double pickupChance)
    {
        Id = id;
        Title = title;
        Performer = performer;
        Tagline = tagline;
        Bpm = bpm;
        ColorRgb = colorRgb;
        LyricLines = lyricLines;
        JokeLines = jokeLines;
        RootMidi = rootMidi;
        MinorScale = minorScale;
        MelodySemitones = melodySemitones;
        BassSemitones = bassSemitones;
        PickupChance = pickupChance;
    }

    /// <summary>Стабильный латинский идентификатор песни.</summary>
    public string Id { get; }

    /// <summary>Название песни.</summary>
    public string Title { get; }

    /// <summary>Исполнитель по лору станции.</summary>
    public string Performer { get; }

    /// <summary>Короткий слоган на афише.</summary>
    public string Tagline { get; }

    /// <summary>Темп, ударов в минуту.</summary>
    public int Bpm { get; }

    /// <summary>Акцентный цвет 0xRRGGBB для панели.</summary>
    public uint ColorRgb { get; }

    /// <summary>Строки песни (по 4 доли каждая).</summary>
    public IReadOnlyList<string> LyricLines { get; }

    /// <summary>Шутливые реплики после номера (выбираются сидом).</summary>
    public IReadOnlyList<string> JokeLines { get; }

    /// <summary>Корневая нота MIDI для аккомпанемента.</summary>
    public int RootMidi { get; }

    /// <summary>Минорная ли раскладка аккордов.</summary>
    public bool MinorScale { get; }

    /// <summary>Мелодия по долям 16-долевого лупа (полутоны от корня, −99 — пауза).</summary>
    public IReadOnlyList<int> MelodySemitones { get; }

    /// <summary>Корни баса по тактам 4-тактового лупа (полутоны от корня).</summary>
    public IReadOnlyList<int> BassSemitones { get; }

    /// <summary>Вероятность дополнительной ноты на «и» доли (0..1).</summary>
    public double PickupChance { get; }
}

/// <summary>Нота ритм-дорожки: момент времени (мс), дорожка 0..3 и порядковый номер.</summary>
/// <param name="Index">Порядковый номер ноты в чарте (с 0).</param>
/// <param name="TimeMs">Момент попадания от начала песни, мс.</param>
/// <param name="Lane">Визуальная дорожка 0..3.</param>
public readonly record struct KaraokeNote(int Index, int TimeMs, int Lane);

/// <summary>Строка текста с временным окном показа и подсветки.</summary>
/// <param name="Index">Порядковый номер строки.</param>
/// <param name="Text">Текст строки.</param>
/// <param name="StartMs">Начало строки, мс от начала песни.</param>
/// <param name="EndMs">Конец строки, мс от начала песни.</param>
public readonly record struct KaraokeLyricLine(int Index, string Text, int StartMs, int EndMs);

/// <summary>Детерминированный чарт песни: ноты, строки текста, длительность и сид.</summary>
public sealed class KaraokeChart
{
    /// <summary>Создаёт чарт песни.</summary>
    /// <param name="songIndex">Индекс песни в каталоге.</param>
    /// <param name="song">Описание песни.</param>
    /// <param name="chartSeed">Сид, из которого построены ноты и реплика.</param>
    /// <param name="beatMs">Длительность доли, мс.</param>
    /// <param name="durationMs">Полная длительность номера, мс.</param>
    /// <param name="notes">Ноты чарта по возрастанию времени.</param>
    /// <param name="lines">Строки текста с окнами.</param>
    public KaraokeChart(
        int songIndex,
        KaraokeSongDefinition song,
        ulong chartSeed,
        int beatMs,
        int durationMs,
        IReadOnlyList<KaraokeNote> notes,
        IReadOnlyList<KaraokeLyricLine> lines)
    {
        SongIndex = songIndex;
        Song = song;
        ChartSeed = chartSeed;
        BeatMs = beatMs;
        DurationMs = durationMs;
        Notes = notes;
        Lines = lines;
    }

    /// <summary>Индекс песни в каталоге (0..<see cref="KaraokeCatalog.SongCount"/>−1).</summary>
    public int SongIndex { get; }

    /// <summary>Описание песни.</summary>
    public KaraokeSongDefinition Song { get; }

    /// <summary>Сид, из которого построены ноты и реплика.</summary>
    public ulong ChartSeed { get; }

    /// <summary>Длительность доли, мс.</summary>
    public int BeatMs { get; }

    /// <summary>Полная длительность номера, мс (включая проигрыш и хвост).</summary>
    public int DurationMs { get; }

    /// <summary>Ноты чарта по возрастанию времени.</summary>
    public IReadOnlyList<KaraokeNote> Notes { get; }

    /// <summary>Строки текста с временными окнами.</summary>
    public IReadOnlyList<KaraokeLyricLine> Lines { get; }
}

/// <summary>
/// Каталог песен автомата «Хиты смены» и детерминированный генератор чартов.
/// Без Godot, без <see cref="System.Random"/> и без <see cref="DateTime"/>: всё выводится из
/// <c>worldSeed</c>, индекса системы, названия станции и индекса песни.
/// </summary>
public static class KaraokeCatalog
{
    /// <summary>Число песен в автомате.</summary>
    public const int SongCount = 5;

    /// <summary>Число визуальных дорожек ритм-дорожки.</summary>
    public const int LaneCount = 4;

    /// <summary>Сколько долей длится вступление (до первой ноты).</summary>
    public const int LeadInBeats = 4;

    /// <summary>Сколько долей длится одна строка текста.</summary>
    public const int BeatsPerLine = 4;

    /// <summary>Сколько долей длится проигрыш после последней строки.</summary>
    public const int OutroBeats = 4;

    /// <summary>Хвост длительности после последней доли, мс (чтобы финальный аккорд дозвучал).</summary>
    public const int TailMs = 900;

    /// <summary>Пауза в мелодии (нет ноты на доле).</summary>
    public const int Rest = -99;

    private static readonly KaraokeSongDefinition[] Definitions =
    {
        new(
            "gimn-arkhitektoru",
            "Гимн Архитектору",
            "Хор Вселенского Православия",
            "Торжественно. Как отчёт перед проверкой.",
            84,
            0xFFB347u,
            new[]
            {
                "Славься, Тот, Кто собрал этот мир из нулей,",
                "Кто поставил нам люк и сказал: «Закрывай!»",
                "Ты прости нам опять незакрытый шлюз,",
                "И бэкап нашей души сохрани, не теряй!",
                "Архитектор, храни этот ржавый причал,",
                "Мы вернёмся с рейса — ты нас уже ждал!",
            },
            new[]
            {
                "Архитектор услышал. Сказал: «Неплохо, но лог проверю».",
                "Хор в восторге. Люк всё ещё открыт.",
                "Торжественно. Бэкап души сделан.",
            },
            48,
            false,
            new[] { 0, 4, 7, 12, 11, 7, 9, 7, 4, 5, 7, 9, 7, 4, 2, 0 },
            new[] { 0, -3, 5, 7 },
            0.20),
        new(
            "utro-na-utrenney-zvezde",
            "Утро на «Утренней Звезде»",
            "Экипаж смены «Б», буфет",
            "Кофе, перегрузка и немного надежды.",
            104,
            0x3FE0FFu,
            new[]
            {
                "Утро на «Утренней Звезде» — снова встаём,",
                "Кофе «Перегрузка» — и в рейс, и вдвоём!",
                "За окном проплывает чужая луна,",
                "А в буфете опять борщ «Орбита» сполна,",
                "Мы отстыкуемся ровно в семь ноль-ноль,",
                "Да хранит нас Архитектор и его протокол!",
            },
            new[]
            {
                "Бармен говорит, что утро удалось.",
                "Кофе закончился, но надежда осталась.",
                "Экипаж смены «Б» требует encore.",
            },
            52,
            false,
            new[] { 7, 7, 9, 7, 4, 7, 11, 9, 7, 4, 2, 4, 5, 7, 4, 0 },
            new[] { 0, -3, 5, 7 },
            0.30),
        new(
            "bufet-ustalogo-shturmana",
            "Буфет усталого штурмана",
            "Бармен и хор посетителей",
            "Борщ «Орбита» — сегодня есть.",
            116,
            0xFF7A3Du,
            new[]
            {
                "В буфете «Усталый штурман» свет не погас,",
                "Бармен наливает компот в этот час,",
                "Борщ «Орбита» сегодня есть — не зевай,",
                "Пельмени «Гиперскорость» — и не проливай!",
                "Тот, кто с рейса вернулся, садись к нам сюда,",
                "Здесь всегда есть место и есть еда!",
            },
            new[]
            {
                "Борщ «Орбита» сегодня точно есть.",
                "Штурман кивнул — это высшая похвала.",
                "Кухонный дрон подпевал в унисон.",
            },
            57,
            true,
            new[] { 0, 3, 5, 7, 8, 7, 5, 3, 0, 3, 7, 10, 8, 7, 5, 3 },
            new[] { 0, -4, -7, -5 },
            0.35),
        new(
            "shlyuz-3",
            "Шлюз 3",
            "Диспетчерская служба станции",
            "Посадка по расписанию. Почти.",
            128,
            0xFF4D6Du,
            new[]
            {
                "Шлюз три, шлюз три — посадка по расписанию,",
                "Створки разъедутся, цифры «0» и «3»,",
                "Утренняя Звезда у причала ждёт,",
                "Диспетчерский голос зовёт и зовёт:",
                "Не задерживайся, колобок, не зевай,",
                "Шлюз три, шлюз три — по расписанию, давай!",
            },
            new[]
            {
                "Диспетчер поставил печать «было» и «как раз».",
                "Створки разъехались в такт. Почти по расписанию.",
                "Следующий рейс не ждёт, но ты молодец.",
            },
            50,
            true,
            new[] { 12, 7, 5, 7, 10, 8, 7, 5, 3, 5, 7, 10, 12, 10, 7, 5 },
            new[] { 0, 5, -4, -2 },
            0.42),
        new(
            "prikhod-idyot",
            "Приход идёт",
            "Хор храма и один очень уставший дрон",
            "Калибровка души — 10:00, не опаздывайте.",
            138,
            0xB58BFFu,
            new[]
            {
                "Приход идёт, и кадило мигает,",
                "Дрон-пономарь уже всех созывает,",
                "Калибровка души ровно в десять утра,",
                "Не забудь удалить лишние логи вчера!",
                "Вселенское Православие снова в строю,",
                "Приход идёт — подпевай и не спорь!",
            },
            new[]
            {
                "Дрон-пономарь благословил твой частотный диапазон.",
                "Калибровка души прошла успешно.",
                "Хор храма просит не путать приход с приходом груза.",
            },
            53,
            false,
            new[] { 0, 4, 7, 4, 5, 7, 9, 7, 11, 12, 11, 9, 7, 5, 4, 0 },
            new[] { 0, 5, -3, 7 },
            0.50),
    };

    /// <summary>Все песни автомата в порядке меню.</summary>
    public static IReadOnlyList<KaraokeSongDefinition> Songs => Definitions;

    /// <summary>Приводит индекс песни к диапазону 0..<see cref="SongCount"/>−1 по модулю (отрицательные — с конца).</summary>
    /// <param name="index">Индекс (может быть отрицательным или больше числа песен).</param>
    /// <returns>Нормализованный индекс.</returns>
    public static int NormalizeIndex(int index)
    {
        int count = Definitions.Length;
        return ((index % count) + count) % count;
    }

    /// <summary>Возвращает описание песни по индексу (индекс нормализуется по модулю).</summary>
    /// <param name="index">Индекс песни.</param>
    /// <returns>Описание песни.</returns>
    public static KaraokeSongDefinition Get(int index) => Definitions[NormalizeIndex(index)];

    /// <summary>Сдвигает выбор песни по кругу (стрелки/WASD/D-pad).</summary>
    /// <param name="current">Текущий индекс.</param>
    /// <param name="delta">Сдвиг (+1 — вниз/вправо, −1 — вверх/влево).</param>
    /// <returns>Новый нормализованный индекс.</returns>
    public static int MoveSelection(int current, int delta) => NormalizeIndex(current + delta);

    /// <summary>
    /// Вычисляет детерминированный сид чарта песни из мирового сида, индекса системы,
    /// названия станции и индекса песни. Одинаковые аргументы дают одинаковый сид.
    /// </summary>
    /// <param name="songIndex">Индекс песни.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="systemIndex">Индекс системы станции (отрицательный зажимается в 0).</param>
    /// <param name="stationName">Название станции (регистр и пробелы по краям не важны).</param>
    /// <returns>Сид чарта.</returns>
    public static ulong ComputeChartSeed(int songIndex, ulong worldSeed, int systemIndex = 0, string? stationName = null)
    {
        string normalizedStation = (stationName ?? string.Empty).Trim().ToUpperInvariant();
        ulong stationTag = SeedHelper.FromString(normalizedStation);
        int normalizedSong = NormalizeIndex(songIndex);
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("karaoke.chart"),
            unchecked((ulong)(uint)normalizedSong),
            unchecked((ulong)(uint)Math.Max(0, systemIndex)),
            stationTag);
    }

    /// <summary>
    /// Строит детерминированный чарт песни: ритм-дорожку (ноты по долям и «и» долей) и окна строк.
    /// От <paramref name="worldSeed"/> и станции зависит раскладка нот по дорожкам и добавочные ноты;
    /// от песни — темп, текст и длительность. Никаких исключений при любых аргументах.
    /// </summary>
    /// <param name="songIndex">Индекс песни (нормализуется).</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="systemIndex">Индекс системы станции.</param>
    /// <param name="stationName">Название станции.</param>
    /// <returns>Чарт песни.</returns>
    public static KaraokeChart BuildChart(int songIndex, ulong worldSeed, int systemIndex = 0, string? stationName = null)
    {
        int normalized = NormalizeIndex(songIndex);
        KaraokeSongDefinition song = Definitions[normalized];
        ulong seed = ComputeChartSeed(normalized, worldSeed, systemIndex, stationName);
        var rng = new DeterministicRandom(seed);

        int beatMs = Math.Max(180, (int)Math.Round(60000.0 / song.Bpm, MidpointRounding.AwayFromZero));
        int lineCount = song.LyricLines.Count;
        int totalBeats = LeadInBeats + (lineCount * BeatsPerLine) + OutroBeats;
        int durationMs = (totalBeats * beatMs) + TailMs;

        int chartBeats = lineCount * BeatsPerLine;
        var notes = new List<KaraokeNote>(chartBeats * 2);
        int lastLane = -1;
        for (int b = 0; b < chartBeats; b++)
        {
            int beatIndex = LeadInBeats + b;
            int beatTime = beatIndex * beatMs;
            int lane = rng.NextInt(0, LaneCount);
            if (lane == lastLane)
            {
                lane = (lane + 1 + rng.NextInt(0, LaneCount - 1)) % LaneCount;
            }

            notes.Add(new KaraokeNote(notes.Count, beatTime, lane));
            lastLane = lane;

            double pickupRoll = rng.NextDouble();
            if (pickupRoll < song.PickupChance && b < chartBeats - 1)
            {
                int pickupLane = rng.NextInt(0, LaneCount);
                if (pickupLane == lastLane)
                {
                    pickupLane = (pickupLane + 1) % LaneCount;
                }

                int pickupTime = beatTime + (beatMs / 2);
                notes.Add(new KaraokeNote(notes.Count, pickupTime, pickupLane));
                lastLane = pickupLane;
            }
        }

        var lines = new KaraokeLyricLine[lineCount];
        for (int i = 0; i < lineCount; i++)
        {
            int start = (LeadInBeats + (i * BeatsPerLine)) * beatMs;
            int end = start + (BeatsPerLine * beatMs);
            lines[i] = new KaraokeLyricLine(i, song.LyricLines[i], start, end);
        }

        return new KaraokeChart(normalized, song, seed, beatMs, durationMs, notes, lines);
    }

    /// <summary>
    /// Выбирает шутливую реплику после номера: строка из <see cref="KaraokeSongDefinition.JokeLines"/>
    /// детерминированно по сиду чарта.
    /// </summary>
    /// <param name="chart">Чарт отыгранной песни.</param>
    /// <returns>Реплика (не пустая).</returns>
    public static string PickSongJoke(KaraokeChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        IReadOnlyList<string> jokes = chart.Song.JokeLines;
        if (jokes.Count == 0)
        {
            return "Зал вежливо промолчал.";
        }

        var rng = new DeterministicRandom(SeedHelper.Combine(chart.ChartSeed, "karaoke.joke", 0UL));
        return jokes[rng.NextInt(0, jokes.Count)];
    }
}
