using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Unique;

/// <summary>Направление торгового прогноза.</summary>
public enum TradeDirection
{
    /// <summary>Ставка на падение цены.</summary>
    Bearish = -1,

    /// <summary>Ставка на рост цены.</summary>
    Bullish = 1,
}

/// <summary>Интуитивный сигнал по одному вопросу (данные для панели; честность — только телеметрия).</summary>
public sealed class TradeSignal
{
    /// <summary>Номер вопроса (0..<see cref="TradeIntuitionRun.MaxQuestions"/>-1).</summary>
    public int QuestionIndex { get; init; }

    /// <summary>Направление, которое подсказывает сигнал.</summary>
    public TradeDirection Direction { get; init; }

    /// <summary>Уверенность сигнала [0.5; 0.95].</summary>
    public double Confidence { get; init; }

    /// <summary>Совпал ли сигнал с фактическим движением (для тестов/телеметрии, не для панели).</summary>
    public bool Honest { get; init; }
}

/// <summary>
/// Phase 1 срез торговой интуиции: детерминированный ряд цены, ограниченные сигналы и ставка на направление.
/// </summary>
/// <remarks>
/// <para>Цена строится детерминированным блужданием (<see cref="UniqueNoise"/>) от 100 кредитов; сигналы
/// отвечают правдиво с вероятностью, зависящей от сложности, но каждый заданный вопрос снижает потенциальный
/// счёт (<see cref="QuestionPenalty"/>). Игрок выбирает направление и величину ставки 1..3.</para>
/// <para>Срез ничего не покупает и не продаёт: результат содержит только счёт, риски и гуки наград,
/// которые мир может применить отдельно. Повторный <see cref="Commit"/> запрещён.</para>
/// </remarks>
public sealed class TradeIntuitionRun
{
    /// <summary>Максимальное число вопросов к интуиции.</summary>
    public const int MaxQuestions = 3;

    /// <summary>Максимальная длина горизонта в тиках.</summary>
    public const int MaxHorizonTicks = 5;

    /// <summary>Базовая цена, кредиты.</summary>
    public const double BasePrice = 100.0;

    /// <summary>Порог «плоского» рынка, проценты.</summary>
    public const double FlatMovePercent = 0.5;

    /// <summary>Порог сильного движения, проценты (даёт бонус за попадание в диапазон).</summary>
    public const double BigMovePercent = 1.5;

    /// <summary>Штраф к счёту за каждый заданный вопрос.</summary>
    public const int QuestionPenalty = 40;

    /// <summary>Порог счёта для успеха.</summary>
    public const int SuccessScore = 550;

    /// <summary>Счёт для достижения «слепой интуиции».</summary>
    public const int AchievementScore = 850;

    private const double MinPrice = 1.0;
    private const double MaxPrice = 100_000.0;

    private readonly ulong _seriesSeed;
    private readonly double[] _prices;
    private readonly TradeSignal?[] _signals = new TradeSignal?[MaxQuestions];

    /// <summary>Создаёт сессию торговой интуиции.</summary>
    /// <param name="seed">Сид сессии.</param>
    /// <param name="difficulty">Сложность (1..3): выше — более шумные сигналы и цена.</param>
    /// <param name="variant">Вариант рынка (0..999).</param>
    /// <param name="horizonTicks">Горизонт прогноза в тиках (1..5).</param>
    public TradeIntuitionRun(ulong seed, int difficulty = 1, int variant = 0, int horizonTicks = 3)
    {
        Seed = seed;
        Difficulty = Math.Clamp(difficulty, 1, 3);
        Variant = Math.Clamp(variant, 0, 999);
        HorizonTicks = Math.Clamp(horizonTicks, 1, MaxHorizonTicks);
        _seriesSeed = SeedHelper.Combine(seed, "unique-trade", unchecked((ulong)(uint)Variant));
        _prices = BuildPrices(_seriesSeed, Difficulty, HorizonTicks);
        double move = ((_prices[HorizonTicks] - _prices[0]) / _prices[0]) * 100.0;
        RealizedMovePercent = Math.Round(move, 3, MidpointRounding.AwayFromZero);
    }

    /// <summary>Сид сессии.</summary>
    public ulong Seed { get; }

    /// <summary>Сложность (1..3).</summary>
    public int Difficulty { get; }

    /// <summary>Вариант рынка (0..999).</summary>
    public int Variant { get; }

    /// <summary>Горизонт прогноза в тиках (1..5).</summary>
    public int HorizonTicks { get; }

    /// <summary>Ряд цены от старта до горизонта (длина <see cref="HorizonTicks"/> + 1).</summary>
    public IReadOnlyList<double> Prices => _prices;

    /// <summary>Фактическое движение цены за горизонт, проценты.</summary>
    public double RealizedMovePercent { get; }

    /// <summary>Сколько уникальных вопросов задано.</summary>
    public int QuestionsAsked { get; private set; }

    /// <summary>Сделан ли прогноз.</summary>
    public bool Committed { get; private set; }

    /// <summary>Выбранное направление после <see cref="Commit"/>.</summary>
    public TradeDirection CommittedDirection { get; private set; }

    /// <summary>Выбранная ставка после <see cref="Commit"/> (1..3).</summary>
    public int CommittedMagnitude { get; private set; }

    /// <summary>Итог прогноза после <see cref="Commit"/>.</summary>
    public UniqueMechanicOutcome Outcome { get; private set; } = UniqueMechanicOutcome.InProgress;

    /// <summary>Счёт прогноза (0..1000).</summary>
    public int Score { get; private set; }

    /// <summary>Идентификаторы рисков прогноза.</summary>
    public IReadOnlyList<string> Risks { get; private set; } = Array.Empty<string>();

    /// <summary>Короткие машинные теги прогноза.</summary>
    public IReadOnlyList<string> Tags { get; private set; } = Array.Empty<string>();

    /// <summary>Краткое описание результата.</summary>
    public string Summary { get; private set; } = string.Empty;

    /// <summary>
    /// Возвращает сигнал по вопросу. Индекс зажимается в [0; <see cref="MaxQuestions"/>-1];
    /// повторный вопрос по тому же индексу не увеличивает <see cref="QuestionsAsked"/>.
    /// </summary>
    /// <param name="questionIndex">Номер вопроса.</param>
    public TradeSignal Ask(int questionIndex)
    {
        int index = Math.Clamp(questionIndex, 0, MaxQuestions - 1);
        TradeSignal? existing = _signals[index];
        if (existing is not null)
        {
            return existing;
        }

        double accuracy = 0.75 - (0.15 * (Difficulty - 1));
        bool honest = UniqueNoise.Unit(_seriesSeed, "unique-trade-honesty", index) < accuracy;
        bool flat = Math.Abs(RealizedMovePercent) < FlatMovePercent;
        TradeDirection truth = RealizedMovePercent >= 0.0 ? TradeDirection.Bullish : TradeDirection.Bearish;
        if (flat)
        {
            truth = UniqueNoise.Unit(_seriesSeed, "unique-trade-flat", index) < 0.5
                ? TradeDirection.Bullish
                : TradeDirection.Bearish;
        }

        TradeDirection direction = honest ? truth : Opposite(truth);
        double confidence = 0.5 + (0.45 * UniqueNoise.Unit(_seriesSeed, "unique-trade-confidence", index));
        var signal = new TradeSignal
        {
            QuestionIndex = index,
            Direction = direction,
            Confidence = Math.Round(confidence, 3, MidpointRounding.AwayFromZero),
            Honest = honest,
        };
        _signals[index] = signal;
        QuestionsAsked++;
        return signal;
    }

    /// <summary>
    /// Фиксирует прогноз и рассчитывает итог. Ставка зажимается в [1; 3]; повторный вызов запрещён.
    /// </summary>
    /// <param name="direction">Направление прогноза (обязательно определённое значение перечисления).</param>
    /// <param name="magnitude">Величина ставки (зажимается в 1..3).</param>
    /// <returns>Нормализованный результат среза.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="direction"/> не определено.</exception>
    /// <exception cref="InvalidOperationException">Если прогноз уже зафиксирован.</exception>
    public UniqueMechanicResult Commit(TradeDirection direction, int magnitude)
    {
        if (!Enum.IsDefined(direction))
        {
            throw new ArgumentOutOfRangeException(nameof(direction), "Неизвестное направление прогноза.");
        }

        if (Committed)
        {
            throw new InvalidOperationException("Прогноз уже зафиксирован.");
        }

        int stake = Math.Clamp(magnitude, 1, 3);
        CommittedDirection = direction;
        CommittedMagnitude = stake;
        Committed = true;

        bool flat = Math.Abs(RealizedMovePercent) < FlatMovePercent;
        bool rising = RealizedMovePercent > 0.0;
        bool correct = !flat && ((direction == TradeDirection.Bullish) == rising);
        bool bigMove = Math.Abs(RealizedMovePercent) >= BigMovePercent;
        int penalty = QuestionPenalty * QuestionsAsked;
        var risks = new List<string>();
        var tags = new List<string>();

        if (!correct)
        {
            Outcome = UniqueMechanicOutcome.Fail;
            Score = Math.Clamp(200 - (80 * stake) - penalty, 0, UniqueMechanicResult.MaxScore);
            risks.Add(UniqueRiskCatalog.BadForecast);
            if (stake >= 3)
            {
                risks.Add(UniqueRiskCatalog.MarginCall);
            }

            tags.Add(flat ? "flat-market" : "wrong-call");
            Summary = flat
                ? "Рынок не сдвинулся: ставка " + UniqueFormat.Int(stake) + "x сгорела на комиссии."
                : "Прогноз не сошёлся: цена ушла на " + UniqueFormat.Percent1(RealizedMovePercent) + ".";
        }
        else
        {
            int score = 450 + (120 * stake) + (bigMove ? 150 : 0) - penalty;
            Score = Math.Clamp(score, 0, UniqueMechanicResult.MaxScore);
            Outcome = Score >= SuccessScore ? UniqueMechanicOutcome.Success : UniqueMechanicOutcome.Partial;
            tags.Add("correct-call");
            if (bigMove)
            {
                tags.Add("big-move");
            }

            Summary = "Прогноз сошёлся: цена ушла на " + UniqueFormat.Percent1(RealizedMovePercent)
                + ", ставка " + UniqueFormat.Int(stake) + "x, счёт " + UniqueFormat.Int(Score) + ".";
        }

        if (QuestionsAsked >= 2)
        {
            risks.Add(UniqueRiskCatalog.OverAnalysis);
        }

        if (QuestionsAsked == 0)
        {
            tags.Add("blind-call");
        }

        Risks = risks;
        Tags = tags;
        return BuildResult();
    }

    /// <summary>Собирает результат среза схемы 1; до <see cref="Commit"/> вызывать нельзя.</summary>
    /// <exception cref="InvalidOperationException">Если прогноз ещё не зафиксирован.</exception>
    public UniqueMechanicResult BuildResult()
    {
        if (!Committed)
        {
            throw new InvalidOperationException("Результат недоступен до фиксации прогноза.");
        }

        var rewards = new List<UniqueRewardHook>
        {
            UniqueRewardRules.ResearchPoints(Outcome, Difficulty, Score),
        };
        if (Outcome != UniqueMechanicOutcome.Fail)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Credits,
                Id = "trade-profit",
                Amount = Math.Clamp(Score / 4, 0, UniqueRewardRules.MaxRewardAmount),
                Description = "Прибыль от прогноза, кредиты",
            });
        }

        if (Outcome == UniqueMechanicOutcome.Success)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Blueprint,
                Id = "trade-almanac",
                Amount = 1,
                Description = "Альманах рыночных слухов",
            });
        }

        if (Outcome == UniqueMechanicOutcome.Success && QuestionsAsked == 0 && Score >= AchievementScore)
        {
            rewards.Add(new UniqueRewardHook
            {
                Kind = UniqueRewardKinds.Achievement,
                Id = "blind-intuition",
                Amount = 1,
                Description = "Чистая интуиция",
            });
        }

        return new UniqueMechanicResult
        {
            SchemaVersion = UniqueMechanicResult.CurrentSchemaVersion,
            Kind = UniqueMechanicKind.TradeIntuition,
            Seed = Seed,
            Difficulty = Difficulty,
            Variant = Variant,
            Outcome = Outcome,
            Score = Score,
            Steps = Math.Max(1, QuestionsAsked),
            Summary = Summary,
            Tags = new List<string>(Tags),
            Risks = new List<string>(Risks),
            Rewards = rewards,
        };
    }

    /// <summary>Строит модель панели с графиком цены для PS1-оверлея 640×480.</summary>
    /// <exception cref="InvalidOperationException">Если прогноз ещё не зафиксирован.</exception>
    public UniquePanelModel ToPanelModel()
    {
        if (!Committed)
        {
            throw new InvalidOperationException("Панель результата недоступна до фиксации прогноза.");
        }

        UniqueMechanicInfo info = UniqueMechanicsCatalog.Get(UniqueMechanicKind.TradeIntuition);
        var model = new UniquePanelModel
        {
            Kind = UniqueMechanicKind.TradeIntuition,
            Visual = UniquePanelVisual.TradeChart,
            Tone = Outcome switch
            {
                UniqueMechanicOutcome.Success => UniquePanelTone.Good,
                UniqueMechanicOutcome.Partial => UniquePanelTone.Warn,
                _ => UniquePanelTone.Bad,
            },
            Title = info.Title,
            Subtitle = info.Subtitle,
            GaugeFraction = UniqueFormat.Fraction(Score / (double)UniqueMechanicResult.MaxScore),
            GaugeLabel = "СЧЁТ ПРОГНОЗА",
            Footer = "[A]/[D] направление · [1..3] ставка · [Q] сигнал · [Enter] прогноз · [Esc] выход",
            Series = UniquePanelModel.NormalizeSeries(_prices),
            SeriesMid = UniquePanelModel.NormalizeValue(_prices, 0),
        };

        model.Stats.Add(Stat("СТАВКА", UniqueFormat.Int(CommittedMagnitude) + "x"));
        model.Stats.Add(Stat("СИГНАЛЫ", UniqueFormat.Int(QuestionsAsked) + " / " + UniqueFormat.Int(MaxQuestions)));
        model.Stats.Add(Stat("ДВИЖЕНИЕ", Signed(RealizedMovePercent) + "%", highlight: true));
        model.Stats.Add(Stat("ЦЕНА", UniqueFormat.Number1(_prices[0]) + " → "
            + UniqueFormat.Number1(_prices[HorizonTicks])));
        model.Stats.Add(Stat("СЧЁТ", UniqueFormat.Int(Score), highlight: true));
        model.Stats.Add(Stat("ИТОГ", OutcomeText(), highlight: true));

        foreach (string risk in Risks)
        {
            model.Notes.Add(RiskText(risk));
        }

        model.Notes.Add(info.Hook);
        return model.Clamped();
    }

    private static double[] BuildPrices(ulong seed, int difficulty, int horizonTicks)
    {
        var prices = new double[horizonTicks + 1];
        prices[0] = BasePrice;
        double volatility = 0.55 + (0.35 * difficulty);
        for (int tick = 0; tick < horizonTicks; tick++)
        {
            double stepPercent = UniqueNoise.Signed(seed, "unique-trade-step", tick) * volatility;
            double next = prices[tick] * (1.0 + (stepPercent / 100.0));
            prices[tick + 1] = Math.Clamp(next, MinPrice, MaxPrice);
        }

        return prices;
    }

    private static TradeDirection Opposite(TradeDirection direction)
        => direction == TradeDirection.Bullish ? TradeDirection.Bearish : TradeDirection.Bullish;

    private string OutcomeText() => Outcome switch
    {
        UniqueMechanicOutcome.Success => "УСПЕХ",
        UniqueMechanicOutcome.Partial => "ЧАСТИЧНО",
        _ => "ПРОВАЛ",
    };

    private static string RiskText(string risk) => risk switch
    {
        UniqueRiskCatalog.BadForecast => "РИСК: прогноз не сошёлся с рынком",
        UniqueRiskCatalog.MarginCall => "РИСК: крупная ставка при неверном прогнозе",
        UniqueRiskCatalog.OverAnalysis => "РИСК: сигналы съели часть прибыли",
        _ => "РИСК: " + risk,
    };

    private static UniquePanelStat Stat(string label, string value, bool highlight = false) => new()
    {
        Label = label,
        Value = value,
        Highlight = highlight,
    };

    private static string Signed(double value)
        => value >= 0.0 ? "+" + UniqueFormat.Number2(value) : UniqueFormat.Number2(value);
}
