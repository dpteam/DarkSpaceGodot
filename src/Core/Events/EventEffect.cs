using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Events;

/// <summary>Границы числовых последствий, защищающие интегратор от экстремальных значений.</summary>
public static class EventEffectLimits
{
    /// <summary>Максимальный модуль изменения кредитов за одно последствие.</summary>
    public const int MaxCreditsAbs = 1000;

    /// <summary>Максимальный модуль изменения топлива за одно последствие.</summary>
    public const int MaxFuelAbs = 100;

    /// <summary>Максимальный сдвиг/порча груза в единицах за одно последствие.</summary>
    public const int MaxCargoShift = 50;

    /// <summary>Максимальная задержка в секундах за одно последствие.</summary>
    public const int MaxDelaySeconds = 300;

    /// <summary>Максимальная длина текста уведомления.</summary>
    public const int MaxTextLength = 240;
}

/// <summary>
/// Безопасное последствие-данные карты события. Не мутирует мир: его применяет интегратор
/// следующей фазы (или проверяет UI/лог).
/// </summary>
public sealed record EventEffect
{
    /// <summary>Создаёт последствие с клампингом числового значения по виду.</summary>
    /// <param name="kind">Вид последствия.</param>
    /// <param name="value">Числовое значение (для <see cref="EventEffectKind.Notice"/> игнорируется).</param>
    /// <param name="text">Текст уведомления (для не-<see cref="EventEffectKind.Notice"/> может быть пустым).</param>
    public EventEffect(EventEffectKind kind, int value, string? text = null)
    {
        Kind = kind;
        Value = ClampValue(kind, value);
        Text = NormalizeText(text);
        Code = KindCode(kind);
    }

    /// <summary>Вид последствия.</summary>
    public EventEffectKind Kind { get; }

    /// <summary>Клампированное числовое значение.</summary>
    public int Value { get; }

    /// <summary>Текст уведомления (для <see cref="EventEffectKind.Notice"/>).</summary>
    public string Text { get; }

    /// <summary>Стабильный машиночитаемый код вида последствия.</summary>
    public string Code { get; }

    /// <summary>Создаёт изменение кредитов.</summary>
    /// <param name="delta">Дельта кредитов (отрицательная — штраф).</param>
    public static EventEffect Credits(int delta) => new(EventEffectKind.CreditsDelta, delta);

    /// <summary>Создаёт изменение топлива.</summary>
    /// <param name="delta">Дельта топлива (отрицательная — расход).</param>
    public static EventEffect Fuel(int delta) => new(EventEffectKind.FuelDelta, delta);

    /// <summary>Создаёт сдвиг/порчу груза в единицах.</summary>
    /// <param name="units">Количество единиц (неотрицательное).</param>
    public static EventEffect CargoShift(int units) => new(EventEffectKind.CargoShift, units);

    /// <summary>Создаёт задержку в секундах.</summary>
    /// <param name="seconds">Задержка (неотрицательная).</param>
    public static EventEffect Delay(int seconds) => new(EventEffectKind.DelaySeconds, seconds);

    /// <summary>Создаёт уведомление с текстом.</summary>
    /// <param name="text">Текст уведомления.</param>
    public static EventEffect Notice(string text) => new(EventEffectKind.Notice, 0, text);

    /// <summary>Возвращает стабильный код вида последствия.</summary>
    /// <param name="kind">Вид последствия.</param>
    public static string KindCode(EventEffectKind kind) => kind switch
    {
        EventEffectKind.CreditsDelta => "credits-delta",
        EventEffectKind.FuelDelta => "fuel-delta",
        EventEffectKind.CargoShift => "cargo-shift",
        EventEffectKind.DelaySeconds => "delay-seconds",
        EventEffectKind.Notice => "notice",
        _ => "unknown",
    };

    private static int ClampValue(EventEffectKind kind, int value) => kind switch
    {
        EventEffectKind.CreditsDelta => Math.Clamp(value, -EventEffectLimits.MaxCreditsAbs, EventEffectLimits.MaxCreditsAbs),
        EventEffectKind.FuelDelta => Math.Clamp(value, -EventEffectLimits.MaxFuelAbs, EventEffectLimits.MaxFuelAbs),
        EventEffectKind.CargoShift => Math.Clamp(value, 0, EventEffectLimits.MaxCargoShift),
        EventEffectKind.DelaySeconds => Math.Clamp(value, 0, EventEffectLimits.MaxDelaySeconds),
        EventEffectKind.Notice => 0,
        _ => 0,
    };

    private static string NormalizeText(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string trimmed = text.Trim();
        return trimmed.Length <= EventEffectLimits.MaxTextLength
            ? trimmed
            : trimmed[..EventEffectLimits.MaxTextLength];
    }
}

/// <summary>
/// Итог разрешения карты события: только данные для интегратора (кредиты, топливо, груз,
/// задержка, текст уведомления). Не изменяет состояние мира.
/// </summary>
/// <param name="InstanceId">Идентификатор экземпляра события в рамках смены.</param>
/// <param name="CardId">Идентификатор карты из каталога.</param>
/// <param name="ChoiceIndex">Индекс выбранного варианта (при таймауте — пассивный вариант).</param>
/// <param name="ChoiceId">Стабильный идентификатор выбранного варианта.</param>
/// <param name="ChoiceText">Текст выбранного варианта.</param>
/// <param name="TimedOut">Был ли применён пассивный вариант по истечении окна.</param>
/// <param name="DrawnAtSecond">Игровая секунда розыгрыша карты.</param>
/// <param name="ResolvedAtSecond">Игровая секунда разрешения.</param>
/// <param name="Effects">Список последствий-данных (включая уведомление).</param>
/// <param name="SummaryText">Краткая строка последствия для ленты/журнала.</param>
/// <param name="Code">Стабильный код исхода <c>cardId.choiceId</c>.</param>
public sealed record EventOutcome(
    long InstanceId,
    string CardId,
    int ChoiceIndex,
    string ChoiceId,
    string ChoiceText,
    bool TimedOut,
    long DrawnAtSecond,
    long ResolvedAtSecond,
    IReadOnlyList<EventEffect> Effects,
    string SummaryText,
    string Code)
{
    /// <summary>Суммарная дельта кредитов по всем последствиям.</summary>
    public int CreditsDelta => Sum(EventEffectKind.CreditsDelta);

    /// <summary>Суммарная дельта топлива по всем последствиям.</summary>
    public int FuelDelta => Sum(EventEffectKind.FuelDelta);

    /// <summary>Суммарный сдвиг/порча груза в единицах.</summary>
    public int CargoShiftUnits => Sum(EventEffectKind.CargoShift);

    /// <summary>Суммарная задержка в секундах.</summary>
    public int DelaySeconds => Sum(EventEffectKind.DelaySeconds);

    private int Sum(EventEffectKind kind)
    {
        int total = 0;
        for (int i = 0; i < Effects.Count; i++)
        {
            EventEffect effect = Effects[i];
            if (effect.Kind == kind)
            {
                total += effect.Value;
            }
        }

        return total;
    }

    /// <summary>Форматирует исход в стабильную строку инвариантной культуры (для логов/тестов).</summary>
    public string ToInvariantString()
    {
        var builder = new StringBuilder();
        builder.Append(InstanceId.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(CardId)
            .Append('|').Append(ChoiceIndex.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(ChoiceId)
            .Append('|').Append(TimedOut ? "timeout" : "choice")
            .Append('|').Append(DrawnAtSecond.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(ResolvedAtSecond.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(CreditsDelta.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(FuelDelta.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(CargoShiftUnits.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(DelaySeconds.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(Code)
            .Append('|').Append(SummaryText);
        return builder.ToString();
    }
}
