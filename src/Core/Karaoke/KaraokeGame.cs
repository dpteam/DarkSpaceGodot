using System;

namespace DarkSpace.Core.Karaoke;

/// <summary>Оценка нажатия в ритм-игре (включая авто-промах, не в такт и проигнорированное нажатие).</summary>
public enum KaraokeHitGrade
{
    /// <summary>Идеальное попадание (|Δt| ≤ <see cref="KaraokeRules.PerfectWindowMs"/>).</summary>
    Perfect,

    /// <summary>Отличное попадание (|Δt| ≤ <see cref="KaraokeRules.GreatWindowMs"/>).</summary>
    Great,

    /// <summary>Нормальное попадание (|Δt| ≤ <see cref="KaraokeRules.GoodWindowMs"/>).</summary>
    Good,

    /// <summary>Нота пропущена (авто-промах при прохождении окна).</summary>
    Miss,

    /// <summary>Нажатие вне окна ближайшей ноты (сбивает комбо).</summary>
    OffBeat,

    /// <summary>Нажатие поглощено антиспам-кулдауном «не в такт» или песня уже окончена.</summary>
    Ignored,
}

/// <summary>Финальная оценка номера.</summary>
public enum KaraokeRank
{
    /// <summary>Высшая оценка (точность ≥ 92%).</summary>
    S,

    /// <summary>Отлично (точность ≥ 80%).</summary>
    A,

    /// <summary>Хорошо (точность ≥ 65%).</summary>
    B,

    /// <summary>Средне (точность ≥ 45%).</summary>
    C,

    /// <summary>Слабо (точность &lt; 45%).</summary>
    D,
}

/// <summary>Реакция зала (аплодисменты) по итогам номера.</summary>
public enum KaraokeApplause
{
    /// <summary>Тишина (точность &lt; 50%).</summary>
    Silence,

    /// <summary>Жидкие хлопки (точность ≥ 50%).</summary>
    Sparse,

    /// <summary>Аплодисменты (точность ≥ 75%).</summary>
    Applause,

    /// <summary>Овация (точность ≥ 90% и длинная серия).</summary>
    Ovation,
}

/// <summary>Состояние ритм-игры.</summary>
public enum KaraokePlayState
{
    /// <summary>Номер идёт.</summary>
    Playing,

    /// <summary>Номер окончен (время вышло или все ноты пройдены).</summary>
    Finished,
}

/// <summary>Результат нажатия в ритм-игре.</summary>
/// <param name="Grade">Оценка нажатия.</param>
/// <param name="NoteIndex">Индекс ноты (или −1, если нота не засчитана).</param>
/// <param name="DeltaMs">Отклонение нажатия от ноты, мс (+ — позже, − — раньше).</param>
/// <param name="PointsAwarded">Начисленные очки (0 при промахе/не в такт).</param>
/// <param name="Combo">Текущее комбо после нажатия.</param>
/// <param name="ComboMilestone">Достигнут ли рубеж комбо (каждые 10 попаданий подряд).</param>
public readonly record struct KaraokeHitResult(
    KaraokeHitGrade Grade,
    int NoteIndex,
    int DeltaMs,
    int PointsAwarded,
    int Combo,
    bool ComboMilestone)
{
    /// <summary>Засчитано ли попадание (Perfect/Great/Good).</summary>
    public bool IsHit => Grade is KaraokeHitGrade.Perfect or KaraokeHitGrade.Great or KaraokeHitGrade.Good;
}

/// <summary>Результат продвижения таймера ритм-игры.</summary>
/// <param name="NewMisses">Сколько нот auto-промахнулось за этот тик.</param>
/// <param name="FinishedNow">Номер завершился именно на этом тике.</param>
public readonly record struct KaraokeTickResult(int NewMisses, bool FinishedNow);

/// <summary>Финальный итог номера (неизменяемая запись).</summary>
/// <param name="SongIndex">Индекс песни.</param>
/// <param name="SongTitle">Название песни.</param>
/// <param name="Score">Итоговый счёт.</param>
/// <param name="MaxCombo">Максимальная серия попаданий.</param>
/// <param name="PerfectCount">Число идеальных попаданий.</param>
/// <param name="GreatCount">Число отличных попаданий.</param>
/// <param name="GoodCount">Число нормальных попаданий.</param>
/// <param name="MissCount">Число пропущенных нот.</param>
/// <param name="OffBeatCount">Число нажатий не в такт.</param>
/// <param name="TotalNotes">Всего нот в чарте.</param>
/// <param name="AccuracyPercent">Точность 0..100 (взвешенная по нотам чарта).</param>
/// <param name="Rank">Финальная оценка.</param>
/// <param name="Applause">Реакция зала.</param>
/// <param name="ApplauseText">Текст реакции зала.</param>
/// <param name="Comment">Шутливая реплика (детерминированная сидом чарта).</param>
/// <param name="ChartSeed">Сид чарта.</param>
public sealed record KaraokeResult(
    int SongIndex,
    string SongTitle,
    int Score,
    int MaxCombo,
    int PerfectCount,
    int GreatCount,
    int GoodCount,
    int MissCount,
    int OffBeatCount,
    int TotalNotes,
    double AccuracyPercent,
    KaraokeRank Rank,
    KaraokeApplause Applause,
    string ApplauseText,
    string Comment,
    ulong ChartSeed);

/// <summary>
/// Правила и формулы ритм-игры «Хиты смены»: хит-окна, очки, комбо, точность, ранги, аплодисменты.
/// Все методы чистые и культуронезависимые.
/// </summary>
public static class KaraokeRules
{
    /// <summary>Окно идеального попадания, мс (включительно).</summary>
    public const int PerfectWindowMs = 55;

    /// <summary>Окно отличного попадания, мс (включительно).</summary>
    public const int GreatWindowMs = 110;

    /// <summary>Окно нормального попадания, мс (включительно).</summary>
    public const int GoodWindowMs = 170;

    /// <summary>Очки за идеальное попадание.</summary>
    public const int PerfectPoints = 1000;

    /// <summary>Очки за отличное попадание.</summary>
    public const int GreatPoints = 700;

    /// <summary>Очки за нормальное попадание.</summary>
    public const int GoodPoints = 400;

    /// <summary>Бонус за каждое попадание в серии (очки за шаг комбо).</summary>
    public const int ComboBonusStep = 5;

    /// <summary>Максимальное учитываемое комбо для бонуса (бонус = min(комбо; 30) × 5).</summary>
    public const int ComboBonusCap = 30;

    /// <summary>Рубеж комбо, на котором зал аплодирует (каждые 10 попаданий подряд).</summary>
    public const int ComboMilestoneEvery = 10;

    /// <summary>Кулдаун между засчитанными «не в такт», мс (антиспам).</summary>
    public const int OffBeatCooldownMs = 110;

    /// <summary>Вес идеального попадания в точности.</summary>
    public const double PerfectWeight = 1.0;

    /// <summary>Вес отличного попадания в точности.</summary>
    public const double GreatWeight = 0.7;

    /// <summary>Вес нормального попадания в точности.</summary>
    public const double GoodWeight = 0.4;

    /// <summary>Оценка попадания по отклонению от ноты (абсолютное значение, мс).</summary>
    /// <param name="deltaMs">Отклонение нажатия от ноты, мс (знак не важен).</param>
    /// <returns>Perfect/Great/Good, либо OffBeat, если отклонение вне окна.</returns>
    public static KaraokeHitGrade GradeForDelta(int deltaMs)
    {
        long abs = Math.Abs((long)deltaMs);
        if (abs <= PerfectWindowMs)
        {
            return KaraokeHitGrade.Perfect;
        }

        if (abs <= GreatWindowMs)
        {
            return KaraokeHitGrade.Great;
        }

        if (abs <= GoodWindowMs)
        {
            return KaraokeHitGrade.Good;
        }

        return KaraokeHitGrade.OffBeat;
    }

    /// <summary>Базовые очки за попадание (без бонуса комбо).</summary>
    /// <param name="grade">Оценка попадания.</param>
    /// <returns>Очки или 0 для промаха/не в такт.</returns>
    public static int PointsFor(KaraokeHitGrade grade) => grade switch
    {
        KaraokeHitGrade.Perfect => PerfectPoints,
        KaraokeHitGrade.Great => GreatPoints,
        KaraokeHitGrade.Good => GoodPoints,
        _ => 0,
    };

    /// <summary>Вес попадания в точности (0..1).</summary>
    /// <param name="grade">Оценка попадания.</param>
    /// <returns>Вес (0 для промаха/не в такт).</returns>
    public static double WeightFor(KaraokeHitGrade grade) => grade switch
    {
        KaraokeHitGrade.Perfect => PerfectWeight,
        KaraokeHitGrade.Great => GreatWeight,
        KaraokeHitGrade.Good => GoodWeight,
        _ => 0.0,
    };

    /// <summary>Бонус за комбо: <c>min(combo; 30) × 5</c>.</summary>
    /// <param name="combo">Текущее комбо (≥ 0).</param>
    /// <returns>Бонусные очки.</returns>
    public static int ComboBonus(int combo)
    {
        int clamped = Math.Clamp(combo, 0, ComboBonusCap);
        return clamped * ComboBonusStep;
    }

    /// <summary>Финальный ранг по точности: S ≥ 92, A ≥ 80, B ≥ 65, C ≥ 45, иначе D.</summary>
    /// <param name="accuracyPercent">Точность 0..100 (NaN/∞ трактуются как 0).</param>
    /// <returns>Ранг.</returns>
    public static KaraokeRank RankFor(double accuracyPercent)
    {
        double value = double.IsFinite(accuracyPercent) ? accuracyPercent : 0.0;
        if (value >= 92.0)
        {
            return KaraokeRank.S;
        }

        if (value >= 80.0)
        {
            return KaraokeRank.A;
        }

        if (value >= 65.0)
        {
            return KaraokeRank.B;
        }

        if (value >= 45.0)
        {
            return KaraokeRank.C;
        }

        return KaraokeRank.D;
    }

    /// <summary>Русское прозвище ранга для экрана итогов.</summary>
    /// <param name="rank">Ранг.</param>
    /// <returns>Прозвище (например, «ГОЛОС СМЕНЫ»).</returns>
    public static string RankTitle(KaraokeRank rank) => rank switch
    {
        KaraokeRank.S => "ГОЛОС СМЕНЫ",
        KaraokeRank.A => "ДУША КОМПАНИИ",
        KaraokeRank.B => "ШТУРМАН ПОЁТ",
        KaraokeRank.C => "ПОДПЕВАЛ СМЕНЕ",
        _ => "ГИМН ПРОЧИТАН",
    };

    /// <summary>Реакция зала по точности и максимальному комбо.</summary>
    /// <param name="accuracyPercent">Точность 0..100.</param>
    /// <param name="maxCombo">Максимальная серия.</param>
    /// <param name="totalNotes">Всего нот в чарте.</param>
    /// <returns>Уровень аплодисментов.</returns>
    public static KaraokeApplause ApplauseFor(double accuracyPercent, int maxCombo, int totalNotes)
    {
        double value = double.IsFinite(accuracyPercent) ? accuracyPercent : 0.0;
        int needCombo = Math.Max(1, (int)Math.Ceiling(Math.Max(1, totalNotes) * 0.5));
        if (value >= 90.0 && maxCombo >= needCombo)
        {
            return KaraokeApplause.Ovation;
        }

        if (value >= 75.0)
        {
            return KaraokeApplause.Applause;
        }

        if (value >= 50.0)
        {
            return KaraokeApplause.Sparse;
        }

        return KaraokeApplause.Silence;
    }

    /// <summary>Текст реакции зала.</summary>
    /// <param name="applause">Уровень аплодисментов.</param>
    /// <returns>Короткая русская подпись.</returns>
    public static string ApplauseText(KaraokeApplause applause) => applause switch
    {
        KaraokeApplause.Ovation => "ОВАЦИЯ ЗАЛА!",
        KaraokeApplause.Applause => "АПЛОДИСМЕНТЫ!",
        KaraokeApplause.Sparse => "ЖИДКИЕ ХЛОПКИ",
        _ => "ТИШИНА. СЛЫШНО, КАК МИГАЕТ ЛАМПА",
    };
}

/// <summary>
/// Чистая детерминированная ритм-игра одной песни: таймер в целых миллисекундах,
/// нажатия, хит-окна, комбо, счёт, точность и финальный итог.
/// </summary>
/// <remarks>
/// Время двигается только явными вызовами <see cref="Tick"/>; никаких <see cref="DateTime"/>,
/// <see cref="System.Random"/> или таймеров внутри нет. Одинаковая последовательность тиков и
/// нажатий всегда даёт одинаковый результат.
/// </remarks>
public sealed class KaraokeGame
{
    private readonly KaraokeChart _chart;
    private int _lastOffBeatMs = -1000000;

    /// <summary>Создаёт игру по готовому чарту (позиция 0, состояние <see cref="KaraokePlayState.Playing"/>).</summary>
    /// <param name="chart">Чарт песни.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="chart"/> равен <see langword="null"/>.</exception>
    public KaraokeGame(KaraokeChart chart)
    {
        _chart = chart ?? throw new ArgumentNullException(nameof(chart));
    }

    /// <summary>Чарт песни.</summary>
    public KaraokeChart Chart => _chart;

    /// <summary>Текущая позиция в песне, мс.</summary>
    public int PositionMs { get; private set; }

    /// <summary>Состояние игры.</summary>
    public KaraokePlayState State { get; private set; } = KaraokePlayState.Playing;

    /// <summary>Текущий счёт.</summary>
    public int Score { get; private set; }

    /// <summary>Текущая серия попаданий подряд.</summary>
    public int Combo { get; private set; }

    /// <summary>Максимальная серия за номер.</summary>
    public int MaxCombo { get; private set; }

    /// <summary>Идеальных попаданий.</summary>
    public int PerfectCount { get; private set; }

    /// <summary>Отличных попаданий.</summary>
    public int GreatCount { get; private set; }

    /// <summary>Нормальных попаданий.</summary>
    public int GoodCount { get; private set; }

    /// <summary>Пропущенных нот.</summary>
    public int MissCount { get; private set; }

    /// <summary>Нажатий не в такт.</summary>
    public int OffBeatCount { get; private set; }

    /// <summary>Всего нот в чарте.</summary>
    public int TotalNotes => _chart.Notes.Count;

    /// <summary>Сколько нот уже оценено (включая промахи).</summary>
    public int JudgedCount { get; private set; }

    /// <summary>Индекс следующей неоценённой ноты.</summary>
    public int NextNoteIndex { get; private set; }

    /// <summary>Накопленный вес попаданий (для точности).</summary>
    public double EarnedWeight { get; private set; }

    /// <summary>Текущая точность 0..1 (взвешенная, от всех нот чарта).</summary>
    public double Accuracy01 => TotalNotes <= 0 ? 0.0 : EarnedWeight / TotalNotes;

    /// <summary>Текущая точность 0..100.</summary>
    public double AccuracyPercent => Accuracy01 * 100.0;

    /// <summary>
    /// Продвигает таймер на <paramref name="deltaMs"/> миллисекунд (отрицательные игнорируются)
    /// и автоматически засчитывает промахи по нотам, чьё окно уже прошло.
    /// </summary>
    /// <param name="deltaMs">Шаг времени, мс.</param>
    /// <returns>Сколько новых промахов и завершился ли номер на этом тике.</returns>
    public KaraokeTickResult Tick(int deltaMs)
    {
        if (State != KaraokePlayState.Playing)
        {
            return default;
        }

        if (deltaMs > 0)
        {
            long next = (long)PositionMs + deltaMs;
            PositionMs = next >= _chart.DurationMs ? _chart.DurationMs : (int)next;
        }

        int missed = ResolveMisses(forceAll: false);
        bool finishedNow = false;
        if (PositionMs >= _chart.DurationMs)
        {
            missed += ResolveMisses(forceAll: true);
            State = KaraokePlayState.Finished;
            finishedNow = true;
        }

        return new KaraokeTickResult(missed, finishedNow);
    }

    /// <summary>
    /// Нажатие «в такт» в текущий момент: оценивает ближайшую ноту, если она в окне
    /// <see cref="KaraokeRules.GoodWindowMs"/>; иначе засчитывает «не в такт» (с кулдауном)
    /// или игнорирует нажатие.
    /// </summary>
    /// <returns>Результат нажатия.</returns>
    public KaraokeHitResult Press()
    {
        if (State != KaraokePlayState.Playing)
        {
            return new KaraokeHitResult(KaraokeHitGrade.Ignored, -1, 0, 0, Combo, false);
        }

        // Страховка, если позицию двигали без Tick (не должно случаться через публичный API).
        ResolveMisses(forceAll: false);

        if (NextNoteIndex < _chart.Notes.Count)
        {
            KaraokeNote note = _chart.Notes[NextNoteIndex];
            int delta = PositionMs - note.TimeMs;
            if (Math.Abs((long)delta) <= KaraokeRules.GoodWindowMs)
            {
                return ApplyHit(note, delta);
            }
        }

        return ApplyOffBeat();
    }

    /// <summary>Собирает финальный итог текущего состояния (ранг, аплодисменты, реплика).</summary>
    /// <returns>Итог номера.</returns>
    public KaraokeResult BuildResult()
    {
        double accuracy = AccuracyPercent;
        KaraokeRank rank = KaraokeRules.RankFor(accuracy);
        KaraokeApplause applause = KaraokeRules.ApplauseFor(accuracy, MaxCombo, TotalNotes);
        return new KaraokeResult(
            _chart.SongIndex,
            _chart.Song.Title,
            Score,
            MaxCombo,
            PerfectCount,
            GreatCount,
            GoodCount,
            MissCount,
            OffBeatCount,
            TotalNotes,
            accuracy,
            rank,
            applause,
            KaraokeRules.ApplauseText(applause),
            KaraokeCatalog.PickSongJoke(_chart),
            _chart.ChartSeed);
    }

    private KaraokeHitResult ApplyHit(KaraokeNote note, int delta)
    {
        KaraokeHitGrade grade = KaraokeRules.GradeForDelta(delta);
        Combo++;
        if (Combo > MaxCombo)
        {
            MaxCombo = Combo;
        }

        int points = KaraokeRules.PointsFor(grade) + KaraokeRules.ComboBonus(Combo);
        Score += points;
        EarnedWeight += KaraokeRules.WeightFor(grade);
        switch (grade)
        {
            case KaraokeHitGrade.Perfect:
                PerfectCount++;
                break;
            case KaraokeHitGrade.Great:
                GreatCount++;
                break;
            default:
                GoodCount++;
                break;
        }

        NextNoteIndex++;
        JudgedCount++;
        bool milestone = Combo > 0 && (Combo % KaraokeRules.ComboMilestoneEvery) == 0;
        return new KaraokeHitResult(grade, note.Index, delta, points, Combo, milestone);
    }

    private KaraokeHitResult ApplyOffBeat()
    {
        if (PositionMs - _lastOffBeatMs < KaraokeRules.OffBeatCooldownMs)
        {
            return new KaraokeHitResult(KaraokeHitGrade.Ignored, -1, 0, 0, Combo, false);
        }

        _lastOffBeatMs = PositionMs;
        OffBeatCount++;
        Combo = 0;
        return new KaraokeHitResult(KaraokeHitGrade.OffBeat, -1, 0, 0, 0, false);
    }

    private int ResolveMisses(bool forceAll)
    {
        int missed = 0;
        while (NextNoteIndex < _chart.Notes.Count)
        {
            KaraokeNote note = _chart.Notes[NextNoteIndex];
            if (!forceAll && PositionMs <= note.TimeMs + KaraokeRules.GoodWindowMs)
            {
                break;
            }

            NextNoteIndex++;
            JudgedCount++;
            MissCount++;
            Combo = 0;
            missed++;
        }

        return missed;
    }
}

/// <summary>
/// Сессионные рекорды автомата «Хиты смены»: лучший счёт по каждой песне.
/// Живут только в памяти панели; на диск и в снимок мира не пишутся.
/// </summary>
public sealed class KaraokeRecords
{
    private readonly int[] _best = new int[KaraokeCatalog.SongCount];

    /// <summary>Лучший счёт по песне (0 — ещё не пели).</summary>
    /// <param name="songIndex">Индекс песни (нормализуется).</param>
    /// <returns>Лучший счёт сессии.</returns>
    public int BestScore(int songIndex) => _best[KaraokeCatalog.NormalizeIndex(songIndex)];

    /// <summary>
    /// Записывает итог номера, если счёт превышает прежний рекорд песни.
    /// </summary>
    /// <param name="result">Итог номера.</param>
    /// <returns><see langword="true"/>, если это новый рекорд сессии.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="result"/> равен <see langword="null"/>.</exception>
    public bool Record(KaraokeResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        int index = KaraokeCatalog.NormalizeIndex(result.SongIndex);
        if (result.Score > _best[index])
        {
            _best[index] = result.Score;
            return true;
        }

        return false;
    }

    /// <summary>Сбрасывает все рекорды сессии.</summary>
    public void Reset()
    {
        Array.Clear(_best, 0, _best.Length);
    }
}
