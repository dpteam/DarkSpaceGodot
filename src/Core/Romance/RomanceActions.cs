using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Romance;

/// <summary>Описание романтического действия: требования, кулдаун, эффекты и риск.</summary>
public sealed class RomanceActionDefinition
{
    /// <summary>Действие.</summary>
    public RomanceActionKind Kind { get; init; }

    /// <summary>Название для UI.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Короткое описание.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Минимальная стадия.</summary>
    public RomanceStage MinStage { get; init; }

    /// <summary>Требуемое доверие.</summary>
    public int RequiredTrust { get; init; }

    /// <summary>Требуемое влечение.</summary>
    public int RequiredAttraction { get; init; }

    /// <summary>Требуемая симпатия.</summary>
    public int RequiredAffection { get; init; }

    /// <summary>Кулдаун в игровых секундах.</summary>
    public int CooldownSeconds { get; init; }

    /// <summary>Базовый шанс успеха 0…1000.</summary>
    public int BaseSuccessPermille { get; init; }

    /// <summary>Ширина «серой зоны» риска 0…1000.</summary>
    public int RiskPermille { get; init; }

    /// <summary>Эффект успеха.</summary>
    public RomanceStatDelta SuccessDeltas { get; init; } = new();

    /// <summary>Эффект неудачи.</summary>
    public RomanceStatDelta FailureDeltas { get; init; } = new();

    /// <summary>Исход неудачи.</summary>
    public RomanceOutcome FailureOutcome { get; init; } = RomanceOutcome.Awkward;

    /// <summary>Действие публичное (свидетели важны).</summary>
    public bool IsPublic { get; init; }

    /// <summary>Требуется интимная близость (поцелуй, предложение).</summary>
    public bool IsIntimate { get; init; }

    /// <summary>Требуется подарок.</summary>
    public bool RequiresGift { get; init; }

    /// <summary>Разрешено после разрыва (извинение/письмо).</summary>
    public bool AllowedAfterBreakup { get; init; }

    /// <summary>Название действия.</summary>
    public static string TitleOf(RomanceActionKind kind) => RomanceActionCatalog.Get(kind).Title;
}

/// <summary>Каталог действий ухаживания.</summary>
public static class RomanceActionCatalog
{
    private static readonly RomanceActionDefinition[] Definitions =
    {
        new()
        {
            Kind = RomanceActionKind.Compliment,
            Title = "комплимент",
            Description = "тёплые слова без давления",
            MinStage = RomanceStage.Stranger,
            CooldownSeconds = 120,
            BaseSuccessPermille = 900,
            RiskPermille = 60,
            SuccessDeltas = new RomanceStatDelta { Affection = 18, Trust = 6 },
            FailureDeltas = new RomanceStatDelta { Affection = 2 },
            FailureOutcome = RomanceOutcome.Awkward,
        },
        new()
        {
            Kind = RomanceActionKind.Flirt,
            Title = "флирт",
            Description = "намёк и лёгкая дерзость",
            MinStage = RomanceStage.Acquaintance,
            RequiredTrust = 80,
            CooldownSeconds = 240,
            BaseSuccessPermille = 780,
            RiskPermille = 140,
            SuccessDeltas = new RomanceStatDelta { Affection = 28, Attraction = 34, Passion = 12, Trust = 4 },
            FailureDeltas = new RomanceStatDelta { Trust = -10, Grievance = 40 },
            FailureOutcome = RomanceOutcome.Rejected,
            IsPublic = true,
        },
        new()
        {
            Kind = RomanceActionKind.Gift,
            Title = "подарок",
            Description = "предмет из инвентаря с особым смыслом",
            MinStage = RomanceStage.Stranger,
            CooldownSeconds = 300,
            BaseSuccessPermille = 950,
            RequiresGift = true,
        },
        new()
        {
            Kind = RomanceActionKind.Date,
            Title = "свидание",
            Description = "встреча в выбранном месте",
            MinStage = RomanceStage.Flirting,
            RequiredTrust = 120,
            CooldownSeconds = 1800,
            BaseSuccessPermille = 860,
            RiskPermille = 100,
        },
        new()
        {
            Kind = RomanceActionKind.Help,
            Title = "помощь",
            Description = "дело вместо слов",
            MinStage = RomanceStage.Stranger,
            CooldownSeconds = 600,
            BaseSuccessPermille = 920,
            RiskPermille = 50,
            SuccessDeltas = new RomanceStatDelta { Affection = 20, Trust = 40, Respect = 30 },
            FailureDeltas = new RomanceStatDelta { Trust = -10, Grievance = 20 },
            FailureOutcome = RomanceOutcome.Awkward,
        },
        new()
        {
            Kind = RomanceActionKind.Dance,
            Title = "танец",
            Description = "движение рядом и проверка близости",
            MinStage = RomanceStage.Flirting,
            RequiredTrust = 150,
            CooldownSeconds = 900,
            BaseSuccessPermille = 760,
            RiskPermille = 160,
            SuccessDeltas = new RomanceStatDelta { Affection = 15, Attraction = 25, Passion = 20, Attachment = 8 },
            FailureDeltas = new RomanceStatDelta { Grievance = 30, Trust = -10 },
            FailureOutcome = RomanceOutcome.Awkward,
            IsPublic = true,
        },
        new()
        {
            Kind = RomanceActionKind.Kiss,
            Title = "поцелуй",
            Description = "близость по взаимному желанию",
            MinStage = RomanceStage.Dating,
            RequiredTrust = 350,
            RequiredAttraction = 500,
            CooldownSeconds = 600,
            BaseSuccessPermille = 800,
            RiskPermille = 180,
            SuccessDeltas = new RomanceStatDelta
            {
                Affection = 20,
                Attraction = 30,
                Passion = 45,
                Attachment = 35,
                Trust = 10,
            },
            FailureDeltas = new RomanceStatDelta
            {
                Trust = -40,
                Respect = -20,
                Grievance = 120,
                Affection = -20,
            },
            FailureOutcome = RomanceOutcome.Offended,
            IsIntimate = true,
        },
        new()
        {
            Kind = RomanceActionKind.Propose,
            Title = "предложение",
            Description = "помолвка или партнёрство",
            MinStage = RomanceStage.Couple,
            RequiredTrust = 600,
            RequiredAffection = 700,
            RequiredAttraction = 500,
            BaseSuccessPermille = 820,
            RiskPermille = 140,
            SuccessDeltas = new RomanceStatDelta { Affection = 40, Trust = 30, Attachment = 50, Respect = 20 },
            FailureDeltas = new RomanceStatDelta { Grievance = 80, Trust = -30, Affection = -20 },
            FailureOutcome = RomanceOutcome.Rejected,
            IsIntimate = true,
        },
        new()
        {
            Kind = RomanceActionKind.Breakup,
            Title = "разрыв",
            Description = "честно закончить отношения",
            MinStage = RomanceStage.Dating,
            BaseSuccessPermille = 1000,
            SuccessDeltas = new RomanceStatDelta(),
            FailureOutcome = RomanceOutcome.Success,
        },
        new()
        {
            Kind = RomanceActionKind.Apology,
            Title = "извинение",
            Description = "попытка закрыть обиду",
            MinStage = RomanceStage.Stranger,
            CooldownSeconds = 900,
            BaseSuccessPermille = 850,
            RiskPermille = 100,
            SuccessDeltas = new RomanceStatDelta { Grievance = -250, Trust = 20, Respect = 10 },
            FailureDeltas = new RomanceStatDelta { Grievance = 20, Trust = -5 },
            FailureOutcome = RomanceOutcome.Rejected,
            AllowedAfterBreakup = true,
        },
        new()
        {
            Kind = RomanceActionKind.Letter,
            Title = "письмо",
            Description = "тёплое сообщение или записка",
            MinStage = RomanceStage.Acquaintance,
            CooldownSeconds = 240,
            BaseSuccessPermille = 950,
            RiskPermille = 40,
            SuccessDeltas = new RomanceStatDelta { Affection = 12, Attachment = 18, Trust = 5 },
            FailureDeltas = new RomanceStatDelta { Affection = 2 },
            FailureOutcome = RomanceOutcome.Awkward,
            AllowedAfterBreakup = true,
        },
        new()
        {
            Kind = RomanceActionKind.Cohabit,
            Title = "совместный быт",
            Description = "переезд в каюту или на базу",
            MinStage = RomanceStage.Couple,
            RequiredTrust = 600,
            BaseSuccessPermille = 880,
            RiskPermille = 80,
            SuccessDeltas = new RomanceStatDelta { Affection = 25, Attachment = 40, Trust = 15 },
            FailureDeltas = new RomanceStatDelta { Grievance = 40, Trust = -20 },
            FailureOutcome = RomanceOutcome.Rejected,
        },
    };

    /// <summary>Все действия в порядке перечисления.</summary>
    public static IReadOnlyList<RomanceActionDefinition> All => Definitions;

    /// <summary>Возвращает описание действия.</summary>
    /// <param name="kind">Действие.</param>
    public static RomanceActionDefinition Get(RomanceActionKind kind)
    {
        int index = (int)kind;
        return index >= 0 && index < Definitions.Length ? Definitions[index] : Definitions[0];
    }
}

/// <summary>Запрос на романтическое действие.</summary>
public sealed class RomanceActionRequest
{
    /// <summary>Отношения.</summary>
    public RomanceRelationship Relationship { get; init; } = new();

    /// <summary>Профиль цели.</summary>
    public RomanceProfile Target { get; init; } = new();

    /// <summary>Действие.</summary>
    public RomanceActionKind Action { get; init; }

    /// <summary>Игровая секунда.</summary>
    public long Second { get; init; }

    /// <summary>Число свидетелей.</summary>
    public int Witnesses { get; init; }

    /// <summary>Есть ли другой романтический партнёр.</summary>
    public bool HasOtherPartner { get; init; }

    /// <summary>Подарок для действия <see cref="RomanceActionKind.Gift"/>.</summary>
    public RomanceInventoryItem? Gift { get; init; }

    /// <summary>Параметры свидания для действия <see cref="RomanceActionKind.Date"/>.</summary>
    public RomanceDateRequest? Date { get; init; }
}

/// <summary>Результат романтического действия.</summary>
public sealed class RomanceActionResult
{
    /// <summary>Действие.</summary>
    public RomanceActionKind Action { get; set; }

    /// <summary>Исход.</summary>
    public RomanceOutcome Outcome { get; set; }

    /// <summary>Применённые дельты.</summary>
    public RomanceStatDelta Deltas { get; set; } = new();

    /// <summary>Стадия до действия.</summary>
    public RomanceStage StageBefore { get; set; }

    /// <summary>Стадия после действия.</summary>
    public RomanceStage StageAfter { get; set; }

    /// <summary>Шанс успеха 0…1000.</summary>
    public int SuccessPermille { get; set; }

    /// <summary>Бросок 0…999.</summary>
    public int RollPermille { get; set; }

    /// <summary>Риски.</summary>
    public List<RomanceRiskKind> Risks { get; set; } = new();

    /// <summary>Реплики для UI/чата (без откровенного).</summary>
    public List<string> Lines { get; set; } = new();

    /// <summary>Короткая сводка для журнала.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Остаток кулдауна в секундах.</summary>
    public long CooldownRemaining { get; set; }

    /// <summary>Результат подарка, если действие было дарением.</summary>
    public RomanceGiftResult? Gift { get; set; }

    /// <summary>Результат свидания, если действие было свиданием.</summary>
    public RomanceDateResult? Date { get; set; }

    /// <summary>Создаёт неуспешный результат с причиной.</summary>
    /// <param name="action">Действие.</param>
    /// <param name="outcome">Исход.</param>
    /// <param name="summary">Причина.</param>
    public static RomanceActionResult Fail(RomanceActionKind action, RomanceOutcome outcome, string summary)
        => new()
        {
            Action = action,
            Outcome = outcome,
            Summary = RomanceJson.NormalizeText(summary, RomanceJson.MaxLineLength),
        };
}

/// <summary>Вычислитель романтических действий.</summary>
/// <remarks>
/// Все броски детерминированы: сид выводится из сида отношений, участников, секунды
/// и вида действия. Один и тот же запрос повторяет тот же исход.
/// </remarks>
public static class RomanceActionEvaluator
{
    /// <summary>Повторное предложение возможно не раньше чем через сутки.</summary>
    public const int ProposalRetrySeconds = 86400;

    /// <summary>Оценивает действие и применяет его эффект к отношениям.</summary>
    /// <param name="request">Запрос.</param>
    /// <returns>Результат действия.</returns>
    /// <exception cref="ArgumentNullException">Если запрос или его части равны <see langword="null"/>.</exception>
    public static RomanceActionResult Evaluate(RomanceActionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Relationship);
        ArgumentNullException.ThrowIfNull(request.Target);
        RomanceRelationship relationship = request.Relationship;
        RomanceProfile target = request.Target;
        target.Normalize();
        relationship.Normalize();
        long second = Math.Max(0L, request.Second);
        RomanceActionDefinition definition = RomanceActionCatalog.Get(request.Action);

        if (relationship.IsWidowed)
        {
            return RomanceActionResult.Fail(
                request.Action,
                RomanceOutcome.RequirementFailed,
                "после утраты человеку нужно время");
        }

        if (relationship.IsBrokenUp && !definition.AllowedAfterBreakup && request.Action != RomanceActionKind.Breakup)
        {
            return RomanceActionResult.Fail(
                request.Action,
                RomanceOutcome.RequirementFailed,
                "сначала нужно закрыть обиду");
        }

        if (relationship.IsOnCooldown(request.Action, second, definition.CooldownSeconds))
        {
            RomanceCooldownEntry? entry = relationship.FindCooldown(request.Action);
            long remaining = definition.CooldownSeconds - (second - (entry?.LastSecond ?? second));
            return new RomanceActionResult
            {
                Action = request.Action,
                Outcome = RomanceOutcome.OnCooldown,
                CooldownRemaining = Math.Max(1L, remaining),
                Summary = "слишком рано повторять",
            };
        }

        if (request.Action == RomanceActionKind.Propose
            && relationship.ProposalCount > 0
            && second - relationship.LastProposalSecond < ProposalRetrySeconds)
        {
            return new RomanceActionResult
            {
                Action = request.Action,
                Outcome = RomanceOutcome.OnCooldown,
                CooldownRemaining = Math.Max(1L, ProposalRetrySeconds - (second - relationship.LastProposalSecond)),
                Summary = "к такому разговору нужно вернуться позже",
            };
        }

        if (request.Action == RomanceActionKind.Cohabit && relationship.IsCohabiting)
        {
            return RomanceActionResult.Fail(
                request.Action,
                RomanceOutcome.RequirementFailed,
                "вы уже живёте вместе");
        }

        if (!RomanceStageRules.AtLeast(relationship.Stage, definition.MinStage)
            && request.Action != RomanceActionKind.Apology
            && !definition.AllowedAfterBreakup)
        {
            return RomanceActionResult.Fail(
                request.Action,
                RomanceOutcome.RequirementFailed,
                $"нужна стадия «{RomanceStageRules.Name(definition.MinStage)}»");
        }

        if (request.Action == RomanceActionKind.Apology
            && !relationship.IsBrokenUp
            && relationship.Stats.Grievance < 100)
        {
            return RomanceActionResult.Fail(
                request.Action,
                RomanceOutcome.RequirementFailed,
                "извиняться пока не за что");
        }

        if (relationship.Stats.Trust < definition.RequiredTrust
            || relationship.Stats.Attraction < definition.RequiredAttraction
            || relationship.Stats.Affection < definition.RequiredAffection)
        {
            return RomanceActionResult.Fail(
                request.Action,
                RomanceOutcome.RequirementFailed,
                "недостаточно близости для такого шага");
        }

        if (request.Action == RomanceActionKind.Gift)
        {
            if (request.Gift is null)
            {
                return RomanceActionResult.Fail(
                    request.Action,
                    RomanceOutcome.RequirementFailed,
                    "нет предмета для подарка");
            }

            RomanceGiftResult gift = RomanceGifts.Evaluate(new RomanceGiftRequest
            {
                Relationship = relationship,
                Target = target,
                Item = request.Gift,
                Second = second,
                Witnesses = Math.Max(0, request.Witnesses),
                IsPublic = definition.IsPublic,
            });
            RomanceOutcome giftOutcome = gift.Taste switch
            {
                RomanceGiftTaste.Hates => RomanceOutcome.Offended,
                RomanceGiftTaste.Dislikes => RomanceOutcome.Rejected,
                _ => RomanceOutcome.Success,
            };
            var giftResult = new RomanceActionResult
            {
                Action = request.Action,
                Outcome = giftOutcome,
                Deltas = gift.Deltas,
                StageBefore = relationship.Stage,
                StageAfter = relationship.Stage,
                Gift = gift,
                Summary = gift.Reaction,
            };
            giftResult.Lines.Add(gift.Reaction);
            if (gift.ScandalRisk)
            {
                giftResult.Risks.Add(RomanceRiskKind.Scandal);
            }

            if (gift.JealousyRisk || request.HasOtherPartner)
            {
                giftResult.Risks.Add(RomanceRiskKind.Jealousy);
            }

            return giftResult;
        }

        if (request.Action == RomanceActionKind.Date)
        {
            if (request.Date is null)
            {
                return RomanceActionResult.Fail(
                    request.Action,
                    RomanceOutcome.RequirementFailed,
                    "не выбрано место и занятие");
            }

            RomanceDateRequest dateParams = request.Date;
            RomanceDateResult date = RomanceDates.Evaluate(new RomanceDateRequest
            {
                Relationship = relationship,
                Target = target,
                Venue = dateParams.Venue,
                Activity = dateParams.Activity,
                Second = dateParams.Second > 0L ? dateParams.Second : second,
                Budget = dateParams.Budget,
                IsPublic = dateParams.IsPublic,
                Weather = dateParams.Weather,
                Witnesses = dateParams.Witnesses,
                HasOtherPartner = dateParams.HasOtherPartner,
            });
            var dateResult = new RomanceActionResult
            {
                Action = request.Action,
                Outcome = date.Outcome,
                Deltas = date.Deltas,
                StageBefore = relationship.Stage,
                StageAfter = relationship.Stage,
                Date = date,
                Summary = date.Summary,
            };
            dateResult.Lines.AddRange(date.Lines);
            if (date.Risks.Count > 0)
            {
                dateResult.Risks.AddRange(date.Risks);
            }

            return dateResult;
        }

        int success = ComputeSuccess(definition, relationship, target, request);
        ulong hash = RomanceSeeds.For(
            relationship.Seed == 0UL ? 1UL : relationship.Seed,
            RomanceSeedPurpose.Action,
            RomanceSeeds.Pair(relationship.OwnerId, relationship.TargetId),
            second,
            (int)request.Action);
        int roll = RomanceSeeds.Permille(hash);
        var result = new RomanceActionResult
        {
            Action = request.Action,
            StageBefore = relationship.Stage,
            SuccessPermille = success,
            RollPermille = roll,
        };

        AddRisks(result, definition, relationship, target, request);
        if (request.Action == RomanceActionKind.Breakup)
        {
            RomanceDynamics.Breakup(relationship, RomanceBreakupReason.Incompatible, second);
            result.Outcome = RomanceOutcome.Success;
            result.StageAfter = relationship.Stage;
            result.Summary = "отношения завершены";
            result.Lines.Add($"{target.Name} выслушивает и молча кивает. Разговор окончен.");
            return result;
        }

        bool successRoll = roll < success;
        bool nearMiss = !successRoll && roll < success + definition.RiskPermille;
        RomanceStatDelta delta = (successRoll ? definition.SuccessDeltas : definition.FailureDeltas).Clone();
        if (nearMiss)
        {
            result.Outcome = RomanceOutcome.Partial;
            delta.Scale(500);
        }
        else if (successRoll)
        {
            result.Outcome = RomanceOutcome.Success;
        }
        else
        {
            result.Outcome = definition.FailureOutcome;
        }

        if (request.Action == RomanceActionKind.Propose && successRoll)
        {
            RomanceDynamics.Betroth(relationship, second);
            relationship.ProposalCount = Math.Min(1000000, relationship.ProposalCount + 1);
        }
        else if (request.Action == RomanceActionKind.Propose)
        {
            relationship.ProposalCount = Math.Min(1000000, relationship.ProposalCount + 1);
        }

        result.Deltas = relationship.Stats.Apply(delta);

        if (request.Action == RomanceActionKind.Apology)
        {
            relationship.LastApologySecond = second;
            relationship.ApologyCount = Math.Min(1000000, relationship.ApologyCount + 1);
            if (successRoll && relationship.Stats.Grievance < 200)
            {
                relationship.IsBrokenUp = false;
            }
        }

        if (request.Action == RomanceActionKind.Kiss && successRoll)
        {
            relationship.KissCount = Math.Min(1000000, relationship.KissCount + 1);
        }

        if (request.Action == RomanceActionKind.Cohabit && successRoll)
        {
            relationship.IsCohabiting = true;
        }

        relationship.MarkAction(request.Action, second);
        relationship.RefreshStage();
        result.StageAfter = relationship.Stage;
        result.Summary = SummaryOf(request.Action, result.Outcome);
        result.Lines.AddRange(LinesFor(request.Action, result.Outcome, target, hash));
        relationship.AddHistory(
            RomanceSource.Action,
            request.Action,
            second,
            $"{definition.Title}: {OutcomeName(result.Outcome)}");
        return result;
    }

    /// <summary>Возвращает русское название исхода.</summary>
    /// <param name="outcome">Исход.</param>
    public static string OutcomeName(RomanceOutcome outcome) => outcome switch
    {
        RomanceOutcome.Success => "успех",
        RomanceOutcome.Partial => "частично",
        RomanceOutcome.Rejected => "отказ",
        RomanceOutcome.Awkward => "неловко",
        RomanceOutcome.Offended => "обида",
        RomanceOutcome.Unavailable => "недоступно",
        RomanceOutcome.OnCooldown => "рано",
        RomanceOutcome.RequirementFailed => "не выполнены условия",
        RomanceOutcome.Blocked => "заблокировано",
        _ => "неизвестно",
    };

    private static int ComputeSuccess(
        RomanceActionDefinition definition,
        RomanceRelationship relationship,
        RomanceProfile target,
        RomanceActionRequest request)
    {
        int success = definition.BaseSuccessPermille;
        success += relationship.CompatibilityScore / 10;
        success += RomanceJson.Clamp((relationship.Stats.Affection - 300) / 20, -50, 50);
        success += relationship.Stats.Trust / 40;
        if (definition.IsPublic)
        {
            int witnesses = Math.Max(0, request.Witnesses);
            success -= target.Reservedness / 4;
            success -= Math.Min(200, witnesses * 5);
        }

        if (definition.IsIntimate && relationship.Stage >= RomanceStage.Couple)
        {
            success += 50;
        }

        if (request.HasOtherPartner && relationship.IsExclusive)
        {
            success -= 180;
        }

        return RomanceJson.Clamp(success, 50, 980);
    }

    private static void AddRisks(
        RomanceActionResult result,
        RomanceActionDefinition definition,
        RomanceRelationship relationship,
        RomanceProfile target,
        RomanceActionRequest request)
    {
        if (result.SuccessPermille < 900 && definition.RiskPermille > 0)
        {
            result.Risks.Add(RomanceRiskKind.Rejection);
        }

        if (relationship.IsExclusive
            && (request.HasOtherPartner || (definition.IsPublic && request.Witnesses > 0))
            && target.JealousyTendency >= 50)
        {
            result.Risks.Add(RomanceRiskKind.Jealousy);
        }

        if (definition.IsPublic && request.Witnesses >= 3 && target.Reservedness >= 60)
        {
            result.Risks.Add(RomanceRiskKind.Scandal);
        }

        if (definition.IsIntimate && relationship.Stats.Grievance >= 300)
        {
            result.Risks.Add(RomanceRiskKind.Breakup);
        }
    }

    private static string SummaryOf(RomanceActionKind action, RomanceOutcome outcome)
        => $"{RomanceActionCatalog.Get(action).Title}: {OutcomeName(outcome)}";

    private static List<string> LinesFor(
        RomanceActionKind action,
        RomanceOutcome outcome,
        RomanceProfile target,
        ulong hash)
    {
        string name = target.Name;
        var lines = new List<string>(2);
        if (outcome == RomanceOutcome.Success)
        {
            lines.Add(action switch
            {
                RomanceActionKind.Compliment => $"{name} улыбается: «Спасибо, это приятно слышать».",
                RomanceActionKind.Flirt => $"{name} отводит взгляд, но не уходит: «Осторожнее со словами».",
                RomanceActionKind.Date => $"{name} соглашается провести время вместе.",
                RomanceActionKind.Help => $"{name} кивает: «Я этого не забуду».",
                RomanceActionKind.Dance => $"{name} кладёт руку на плечо и подстраивается под ритм.",
                RomanceActionKind.Kiss => $"{name} на миг замирает, а потом улыбается.",
                RomanceActionKind.Propose => $"{name} тихо отвечает: «Да. Попробуем».",
                RomanceActionKind.Apology => $"{name} выдыхает: «Ладно. Давай попробуем снова».",
                RomanceActionKind.Letter => $"{name} перечитывает записку и прячет её у сердца.",
                RomanceActionKind.Cohabit => $"{name} соглашается разделить каюту.",
                _ => $"{name} принимает жест.",
            });
        }
        else if (outcome == RomanceOutcome.Partial)
        {
            lines.Add($"{name} колеблется: «Может, не сейчас, но… спасибо».");
        }
        else if (outcome == RomanceOutcome.Rejected)
        {
            lines.Add($"{name} мягко отстраняется: «Не так быстро, ладно?»");
        }
        else if (outcome == RomanceOutcome.Offended)
        {
            lines.Add($"{name} хмурится: «Это было лишним».");
        }
        else
        {
            lines.Add($"{name} неловко отводит взгляд.");
        }

        if (RomanceSeeds.Range(hash, 0, 100) < 40)
        {
            lines.Add(target.Tagline.Length > 0
                ? $"Он словно напоминает: {target.Tagline}."
                : "Момент повисает в воздухе, но никто не уходит.");
        }

        return lines;
    }
}
