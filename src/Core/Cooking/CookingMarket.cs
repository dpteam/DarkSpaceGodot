using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Cooking;

/// <summary>Котировка продажи готового блюда.</summary>
/// <param name="UnitPrice">Цена за порцию, кредиты.</param>
/// <param name="TotalPrice">Цена за всё количество, кредиты.</param>
/// <param name="QualityMultiplier">Множитель качества.</param>
/// <param name="FreshnessMultiplier">Множитель свежести.</param>
/// <param name="TradeMultiplier">Множитель навыка торговли.</param>
public sealed record CookingSaleQuote(
    double UnitPrice,
    double TotalPrice,
    double QualityMultiplier,
    double FreshnessMultiplier,
    double TradeMultiplier);

/// <summary>Контракт на поставку готовой еды.</summary>
/// <param name="Id">Идентификатор контракта.</param>
/// <param name="RecipeId">Требуемый рецепт.</param>
/// <param name="MinQuality">Минимальное качество.</param>
/// <param name="MinQuantity">Минимальное количество порций.</param>
/// <param name="RewardCredits">Награда, кредиты.</param>
/// <param name="DeadlineHour">Дедлайн в игровых часах.</param>
/// <param name="PenaltyCredits">Штраф за провал, кредиты.</param>
public sealed record CookingContract(
    string Id,
    string RecipeId,
    CookingQuality MinQuality,
    int MinQuantity,
    double RewardCredits,
    int DeadlineHour,
    double PenaltyCredits);

/// <summary>Результат проверки контракта.</summary>
/// <param name="Status">Статус.</param>
/// <param name="RewardCredits">Награда.</param>
/// <param name="PenaltyCredits">Штраф.</param>
/// <param name="Message">Сообщение с юмором.</param>
public sealed record CookingContractEvaluation(
    CookingContractStatus Status,
    double RewardCredits,
    double PenaltyCredits,
    string Message);

/// <summary>Участник кулинарного конкурса.</summary>
/// <param name="ParticipantId">Идентификатор участника.</param>
/// <param name="RecipeId">Блюдо.</param>
/// <param name="Quality">Качество.</param>
/// <param name="Presentation01">Оформление/подача 0..1.</param>
public sealed record CookingContestEntry(
    string ParticipantId,
    string RecipeId,
    CookingQuality Quality,
    double Presentation01);

/// <summary>Оценка участника конкурса.</summary>
/// <param name="ParticipantId">Идентификатор участника.</param>
/// <param name="RecipeId">Блюдо.</param>
/// <param name="Score01">Итоговый балл 0..1.</param>
public sealed record CookingContestScore(string ParticipantId, string RecipeId, double Score01);

/// <summary>Итоги конкурса.</summary>
/// <param name="WinnerParticipantId">Победитель (пусто, если участников нет).</param>
/// <param name="Scores">Оценки в порядке убывания.</param>
public sealed record CookingContestResult(string WinnerParticipantId, IReadOnlyList<CookingContestScore> Scores);

/// <summary>Рынок готовой еды: котировки, контракты и конкурсы.</summary>
public static class CookingMarket
{
    /// <summary>Множитель цены для «полной срани».</summary>
    public const double DisasterPriceMultiplier = 0.25;

    /// <summary>Множитель цены для нормального блюда.</summary>
    public const double NormalPriceMultiplier = 1.0;

    /// <summary>Множитель цены для шедевра.</summary>
    public const double MasterpiecePriceMultiplier = 2.5;

    /// <summary>Котирует продажу блюда.</summary>
    /// <param name="recipe">Рецепт.</param>
    /// <param name="quality">Качество.</param>
    /// <param name="freshness01">Свежесть 0..1.</param>
    /// <param name="tradeSkillLevel">Навык торговли 0..10.</param>
    /// <param name="demandMultiplier">Множитель спроса 0.25..4.</param>
    /// <exception cref="ArgumentNullException">Рецепт равен <see langword="null"/>.</exception>
    public static CookingSaleQuote Quote(
        CookingRecipe recipe,
        CookingQuality quality,
        double freshness01,
        int tradeSkillLevel,
        double demandMultiplier = 1.0)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        double qualityMultiplier = quality switch
        {
            CookingQuality.Masterpiece => MasterpiecePriceMultiplier,
            CookingQuality.Disaster => DisasterPriceMultiplier,
            _ => NormalPriceMultiplier,
        };
        double freshness = double.IsFinite(freshness01) ? Math.Clamp(freshness01, 0.0, 1.0) : 0.0;
        double freshnessMultiplier = 0.5 + (0.5 * freshness);
        double trade = 1.0 + (Math.Clamp(tradeSkillLevel, 0, 10) * 0.03);
        double demand = double.IsFinite(demandMultiplier) ? Math.Clamp(demandMultiplier, 0.25, 4.0) : 1.0;
        double unit = Math.Round(recipe.BaseValueCredits * qualityMultiplier * freshnessMultiplier * trade * demand, 2);
        double total = Math.Round(unit * Math.Max(1, recipe.OutputQuantity), 2);
        return new CookingSaleQuote(unit, total, qualityMultiplier, freshnessMultiplier, trade);
    }

    /// <summary>Проверяет контракт на поставку.</summary>
    /// <param name="contract">Контракт.</param>
    /// <param name="recipeId">Фактический рецепт.</param>
    /// <param name="quality">Фактическое качество.</param>
    /// <param name="quantity">Фактическое количество порций.</param>
    /// <param name="gameHour">Текущий игровой час.</param>
    /// <exception cref="ArgumentNullException">Контракт равен <see langword="null"/>.</exception>
    public static CookingContractEvaluation Evaluate(
        CookingContract contract,
        string? recipeId,
        CookingQuality quality,
        int quantity,
        int gameHour)
    {
        ArgumentNullException.ThrowIfNull(contract);
        if (gameHour > contract.DeadlineHour)
        {
            return new CookingContractEvaluation(
                CookingContractStatus.Expired,
                0.0,
                Math.Max(0.0, contract.PenaltyCredits),
                "Дедлайн прошёл. Заказчик уже рассказывает эту историю в баре.");
        }

        if (string.IsNullOrWhiteSpace(recipeId)
            || !string.Equals(recipeId, contract.RecipeId, StringComparison.OrdinalIgnoreCase))
        {
            return new CookingContractEvaluation(
                CookingContractStatus.Failed,
                0.0,
                Math.Max(0.0, contract.PenaltyCredits),
                "Это не то блюдо. Заказчик заказывал другое. И он это подчеркнул.");
        }

        if (quality < contract.MinQuality || quantity < Math.Max(1, contract.MinQuantity))
        {
            return new CookingContractEvaluation(
                CookingContractStatus.Failed,
                0.0,
                Math.Max(0.0, contract.PenaltyCredits),
                "Качество или количество не дотянули. Точнее, не дотянули оба.");
        }

        return new CookingContractEvaluation(
            CookingContractStatus.Delivered,
            Math.Max(0.0, contract.RewardCredits),
            0.0,
            "Контракт закрыт. Заказчик даже не спросил, что это было.");
    }

    /// <summary>Судит кулинарный конкурс детерминированно.</summary>
    /// <param name="entries">Участники.</param>
    /// <param name="seed">Сид конкурса.</param>
    /// <returns>Победитель и оценки по убыванию.</returns>
    public static CookingContestResult Judge(IReadOnlyList<CookingContestEntry>? entries, ulong seed)
    {
        if (entries is null || entries.Count == 0)
        {
            return new CookingContestResult(string.Empty, Array.Empty<CookingContestScore>());
        }

        var scores = new List<CookingContestScore>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            CookingContestEntry entry = entries[i];
            double quality = entry.Quality switch
            {
                CookingQuality.Masterpiece => 1.0,
                CookingQuality.Normal => 0.65,
                _ => 0.25,
            };
            double presentation = double.IsFinite(entry.Presentation01)
                ? Math.Clamp(entry.Presentation01, 0.0, 1.0)
                : 0.0;
            ulong entrySeed = SeedHelper.Combine(
                seed,
                entry.ParticipantId + ":" + entry.RecipeId,
                7UL);
            double jitter = new DeterministicRandom(entrySeed).NextDouble(-0.05, 0.05);
            double score = Math.Clamp((quality * 0.70) + (presentation * 0.30) + jitter, 0.0, 1.0);
            scores.Add(new CookingContestScore(entry.ParticipantId, entry.RecipeId, Math.Round(score, 4)));
        }

        scores.Sort(static (left, right) =>
        {
            int byScore = right.Score01.CompareTo(left.Score01);
            if (byScore != 0)
            {
                return byScore;
            }

            int byParticipant = string.CompareOrdinal(left.ParticipantId, right.ParticipantId);
            return byParticipant != 0
                ? byParticipant
                : string.CompareOrdinal(left.RecipeId, right.RecipeId);
        });

        return new CookingContestResult(scores[0].ParticipantId, scores);
    }
}