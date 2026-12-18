using System;
using System.Globalization;

namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>Культуронезависимые тексты подсказок, отказов и наград.</summary>
public static class MicroInteractionText
{
    /// <summary>Глиф клавиши взаимодействия по умолчанию.</summary>
    public const string DefaultKeyHint = "E";

    /// <summary>Название контекста для заголовка оверлея.</summary>
    /// <param name="context">Контекст.</param>
    public static string ContextTitle(MicroInteractionContext context) => context switch
    {
        MicroInteractionContext.Station => "СТАНЦИЯ",
        MicroInteractionContext.Ship => "КОРАБЛЬ",
        MicroInteractionContext.Surface => "ПОВЕРХНОСТЬ",
        _ => "МИР",
    };

    /// <summary>Одна строка подсказки: «[E] Пнуть камень · Камень».</summary>
    /// <param name="hint">Подсказка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="hint"/> равен <see langword="null"/>.</exception>
    public static string PromptLine(MicroInteractionHint hint)
    {
        ArgumentNullException.ThrowIfNull(hint);
        string key = string.IsNullOrEmpty(hint.KeyHint) ? DefaultKeyHint : hint.KeyHint;
        return "[" + key + "] " + hint.ActionLine + " · " + hint.Title;
    }

    /// <summary>Строка доступности: пустая для готового действия, иначе причина и остаток кулдауна.</summary>
    /// <param name="hint">Подсказка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="hint"/> равен <see langword="null"/>.</exception>
    public static string AvailabilityLine(MicroInteractionHint hint)
    {
        ArgumentNullException.ThrowIfNull(hint);
        return hint.Availability switch
        {
            MicroInteractionHintAvailability.CoolingDown => "Остывает: " + CooldownLine(hint.CooldownRemainingSeconds),
            MicroInteractionHintAvailability.UsedThisVisit => "Уже сделано в этот визит — вернитесь позже",
            MicroInteractionHintAvailability.AlreadyUsed => "Сделано раз и навсегда",
            _ => string.Empty,
        };
    }

    /// <summary>Строка остатка кулдауна: «ещё 12 с».</summary>
    /// <param name="seconds">Секунды (отрицательные трактуются как 0).</param>
    public static string CooldownLine(long seconds)
    {
        long value = seconds > 0L ? seconds : 0L;
        return "ещё " + value.ToString(CultureInfo.InvariantCulture) + " с";
    }

    /// <summary>Готовая строка награды для тоста; пустая, если награды нет.</summary>
    /// <param name="reward">Данные награды (может быть <see langword="null"/>).</param>
    public static string RewardLine(MicroInteractionReward? reward)
    {
        if (reward is null || reward.Kind == MicroRewardKind.None)
        {
            return string.Empty;
        }

        string text = string.IsNullOrWhiteSpace(reward.Text) ? reward.Id : reward.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        return reward.Kind switch
        {
            MicroRewardKind.Flavor => text,
            MicroRewardKind.Insight => "Подсказка: " + text,
            MicroRewardKind.Mood => "+" + reward.Amount.ToString(CultureInfo.InvariantCulture) + " к настроению: " + text,
            MicroRewardKind.Social => "Отклик: " + text,
            MicroRewardKind.Cosmetic => "Косметика: " + text,
            MicroRewardKind.Consumable => "В рюкзак: " + text,
            MicroRewardKind.Curio => "Коллекция: " + text,
            _ => text,
        };
    }

    /// <summary>Объяснение отказа одной строкой — без молчаливых отказов.</summary>
    /// <param name="reason">Причина отказа.</param>
    /// <param name="cooldownRemainingSeconds">Остаток кулдауна, если причина — кулдаун.</param>
    public static string DenialLine(MicroInteractionDenialReason reason, long cooldownRemainingSeconds = 0L) => reason switch
    {
        MicroInteractionDenialReason.UnknownInteraction => "Здесь такого нет — осмотритесь, действие могло остаться в другом отсеке.",
        MicroInteractionDenialReason.WrongContext => "Не в этом месте: действие доступно в другом контексте.",
        MicroInteractionDenialReason.InvalidInput => "Действие отклонено: некорректные данные.",
        MicroInteractionDenialReason.TooFar => "Слишком далеко — подойдите ближе.",
        MicroInteractionDenialReason.Cooldown => "Ещё не готово: " + CooldownLine(cooldownRemainingSeconds) + ".",
        MicroInteractionDenialReason.UsedThisVisit => "Уже сделано в этот визит. Вернитесь позже.",
        MicroInteractionDenialReason.AlreadyUsed => "Это уже сделано — один раз и навсегда.",
        _ => string.Empty,
    };

    /// <summary>Заголовок тоста: «СДЕЛАНО · Кофейный автомат» или «НЕ ПОЛУЧИЛОСЬ · …».</summary>
    /// <param name="outcome">Результат попытки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="outcome"/> равен <see langword="null"/>.</exception>
    public static string ToastTitle(MicroInteractionOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        string prefix = outcome.Accepted ? "СДЕЛАНО · " : "НЕ ПОЛУЧИЛОСЬ · ";
        string title = string.IsNullOrWhiteSpace(outcome.Title) ? outcome.InteractionId : outcome.Title;
        return prefix + title;
    }
}