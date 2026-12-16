using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Encounters;

/// <summary>Границы числовых и текстовых последствий встречи, защищающие интегратор от экстремальных значений.</summary>
public static class EncounterEffectLimits
{
    /// <summary>Максимальный модуль изменения кредитов за одно последствие.</summary>
    public const int MaxCreditsAbs = 1000;

    /// <summary>Максимальный модуль изменения топлива за одно последствие.</summary>
    public const int MaxFuelAbs = 100;

    /// <summary>Максимальный модуль изменения груза в единицах за одно последствие.</summary>
    public const int MaxCargoAbs = 50;

    /// <summary>Максимальный модуль изменения репутации за одно последствие.</summary>
    public const int MaxReputationAbs = 100;

    /// <summary>Максимальный урон корпусу за одно последствие.</summary>
    public const int MaxHullDamage = 100;

    /// <summary>Максимальная длина текста уведомления или шутки.</summary>
    public const int MaxTextLength = 240;

    /// <summary>Максимальная длина кода открытия.</summary>
    public const int MaxDiscoveryCodeLength = 64;
}

/// <summary>
/// Безопасное последствие-данные встречи. Не мутирует мир: его применяет интегратор
/// следующей фазы (или проверяет UI/лог).
/// </summary>
public sealed record EncounterEffect
{
    /// <summary>Создаёт последствие с клампингом значения и нормализацией текста.</summary>
    /// <param name="kind">Вид последствия.</param>
    /// <param name="value">Числовое значение (для текстовых видов игнорируется).</param>
    /// <param name="text">Текст уведомления, шутки или код открытия.</param>
    /// <param name="faction">Фракция для изменения репутации; для остальных видов игнорируется.</param>
    public EncounterEffect(
        EncounterEffectKind kind,
        int value,
        string? text = null,
        EncounterFaction faction = EncounterFaction.None)
    {
        Kind = kind;
        Value = ClampValue(kind, value);
        Faction = Enum.IsDefined(typeof(EncounterFaction), faction) ? faction : EncounterFaction.None;
        Text = NormalizeText(kind, text);
        Code = KindCode(kind);
    }

    /// <summary>Вид последствия.</summary>
    public EncounterEffectKind Kind { get; }

    /// <summary>Клампированное числовое значение.</summary>
    public int Value { get; }

    /// <summary>Текст уведомления, шутки или код открытия.</summary>
    public string Text { get; }

    /// <summary>Фракция для изменения репутации (иначе <see cref="EncounterFaction.None"/>).</summary>
    public EncounterFaction Faction { get; }

    /// <summary>Стабильный машиночитаемый код вида последствия.</summary>
    public string Code { get; }

    /// <summary>Создаёт изменение кредитов.</summary>
    /// <param name="delta">Дельта кредитов (отрицательная — расход).</param>
    public static EncounterEffect Credits(int delta) => new(EncounterEffectKind.CreditsDelta, delta);

    /// <summary>Создаёт изменение топлива.</summary>
    /// <param name="delta">Дельта топлива (отрицательная — расход).</param>
    public static EncounterEffect Fuel(int delta) => new(EncounterEffectKind.FuelDelta, delta);

    /// <summary>Создаёт изменение груза в единицах.</summary>
    /// <param name="delta">Дельта груза (положительная — получено, отрицательная — потеряно).</param>
    public static EncounterEffect Cargo(int delta) => new(EncounterEffectKind.CargoDelta, delta);

    /// <summary>Создаёт изменение репутации фракции.</summary>
    /// <param name="faction">Фракция, чья репутация меняется.</param>
    /// <param name="delta">Дельта репутации (отрицательная — ухудшение).</param>
    public static EncounterEffect Reputation(EncounterFaction faction, int delta)
        => new(EncounterEffectKind.ReputationDelta, delta, null, faction);

    /// <summary>Создаёт урон корпусу.</summary>
    /// <param name="damage">Урон корпусу (неотрицательный, клампится в 0..100).</param>
    public static EncounterEffect HullDamage(int damage) => new(EncounterEffectKind.HullDamage, damage);

    /// <summary>Создаёт открытие/запись в кодекс.</summary>
    /// <param name="code">Стабильный код открытия (ASCII-слаг).</param>
    public static EncounterEffect Discovery(string code) => new(EncounterEffectKind.Discovery, 0, code);

    /// <summary>Создаёт текстовое уведомление для ленты.</summary>
    /// <param name="text">Текст уведомления.</param>
    public static EncounterEffect Notice(string text) => new(EncounterEffectKind.Notice, 0, text);

    /// <summary>Создаёт шутку/курьёз для ленты или журнала.</summary>
    /// <param name="text">Текст шутки.</param>
    public static EncounterEffect Joke(string text) => new(EncounterEffectKind.Joke, 0, text);

    /// <summary>Возвращает стабильный код вида последствия.</summary>
    /// <param name="kind">Вид последствия.</param>
    public static string KindCode(EncounterEffectKind kind) => kind switch
    {
        EncounterEffectKind.CreditsDelta => "credits-delta",
        EncounterEffectKind.FuelDelta => "fuel-delta",
        EncounterEffectKind.CargoDelta => "cargo-delta",
        EncounterEffectKind.ReputationDelta => "reputation-delta",
        EncounterEffectKind.HullDamage => "hull-damage",
        EncounterEffectKind.Discovery => "discovery",
        EncounterEffectKind.Notice => "notice",
        EncounterEffectKind.Joke => "joke",
        _ => "unknown",
    };

    private static int ClampValue(EncounterEffectKind kind, int value) => kind switch
    {
        EncounterEffectKind.CreditsDelta => Math.Clamp(
            value,
            -EncounterEffectLimits.MaxCreditsAbs,
            EncounterEffectLimits.MaxCreditsAbs),
        EncounterEffectKind.FuelDelta => Math.Clamp(
            value,
            -EncounterEffectLimits.MaxFuelAbs,
            EncounterEffectLimits.MaxFuelAbs),
        EncounterEffectKind.CargoDelta => Math.Clamp(
            value,
            -EncounterEffectLimits.MaxCargoAbs,
            EncounterEffectLimits.MaxCargoAbs),
        EncounterEffectKind.ReputationDelta => Math.Clamp(
            value,
            -EncounterEffectLimits.MaxReputationAbs,
            EncounterEffectLimits.MaxReputationAbs),
        EncounterEffectKind.HullDamage => Math.Clamp(value, 0, EncounterEffectLimits.MaxHullDamage),
        EncounterEffectKind.Discovery => 0,
        EncounterEffectKind.Notice => 0,
        EncounterEffectKind.Joke => 0,
        _ => 0,
    };

    private static string NormalizeText(EncounterEffectKind kind, string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string trimmed = text.Trim();
        int maxLength = kind == EncounterEffectKind.Discovery
            ? EncounterEffectLimits.MaxDiscoveryCodeLength
            : EncounterEffectLimits.MaxTextLength;
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

/// <summary>
/// Итог разрешения встречи: только данные для интегратора (кредиты, топливо, груз, репутация,
/// урон, открытие, уведомление, шутка). Не изменяет состояние мира.
/// </summary>
/// <param name="InstanceId">Идентификатор экземпляра встречи.</param>
/// <param name="TypeId">Идентификатор типа из каталога.</param>
/// <param name="ChoiceIndex">Индекс выбранного варианта (при таймауте — пассивный вариант).</param>
/// <param name="ChoiceId">Стабильный идентификатор выбранного варианта.</param>
/// <param name="ChoiceKind">Тип выбранного действия.</param>
/// <param name="ChoiceText">Текст выбранного варианта.</param>
/// <param name="TimedOut">Был ли применён пассивный вариант по истечении окна.</param>
/// <param name="OutcomeId">Идентификатор выпавшего исхода внутри варианта.</param>
/// <param name="SpawnedAtSecond">Игровая секунда появления встречи.</param>
/// <param name="ResolvedAtSecond">Игровая секунда разрешения.</param>
/// <param name="Effects">Список последствий-данных.</param>
/// <param name="SummaryText">Краткая строка последствия для ленты/журнала.</param>
/// <param name="JokeText">Текст шутки или пустая строка.</param>
/// <param name="DiscoveryCode">Код открытия или пустая строка.</param>
/// <param name="Code">Стабильный код исхода <c>typeId.choiceId.outcomeId</c>.</param>
public sealed record EncounterOutcome(
    ulong InstanceId,
    string TypeId,
    int ChoiceIndex,
    string ChoiceId,
    EncounterChoiceKind ChoiceKind,
    string ChoiceText,
    bool TimedOut,
    string OutcomeId,
    long SpawnedAtSecond,
    long ResolvedAtSecond,
    IReadOnlyList<EncounterEffect> Effects,
    string SummaryText,
    string JokeText,
    string DiscoveryCode,
    string Code)
{
    /// <summary>Суммарная дельта кредитов по всем последствиям.</summary>
    public int CreditsDelta => Sum(EncounterEffectKind.CreditsDelta);

    /// <summary>Суммарная дельта топлива по всем последствиям.</summary>
    public int FuelDelta => Sum(EncounterEffectKind.FuelDelta);

    /// <summary>Суммарное изменение груза в единицах.</summary>
    public int CargoDeltaUnits => Sum(EncounterEffectKind.CargoDelta);

    /// <summary>Суммарное изменение репутации по всем фракциям.</summary>
    public int ReputationDelta => Sum(EncounterEffectKind.ReputationDelta);

    /// <summary>Суммарный урон корпусу.</summary>
    public int HullDamage => Sum(EncounterEffectKind.HullDamage);

    /// <summary>Есть ли среди последствий открытие/запись в кодекс.</summary>
    public bool HasDiscovery => DiscoveryCode.Length > 0;

    /// <summary>Есть ли среди последствий шутка.</summary>
    public bool HasJoke => JokeText.Length > 0;

    /// <summary>Форматирует исход в стабильную строку инвариантной культуры (для логов и тестов).</summary>
    public string ToInvariantString()
    {
        var builder = new StringBuilder();
        builder.Append(InstanceId.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(TypeId)
            .Append('|').Append(ChoiceIndex.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(ChoiceId)
            .Append('|').Append(ChoiceKind.ToString())
            .Append('|').Append(TimedOut ? "timeout" : "choice")
            .Append('|').Append(OutcomeId)
            .Append('|').Append(SpawnedAtSecond.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(ResolvedAtSecond.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(CreditsDelta.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(FuelDelta.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(CargoDeltaUnits.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(ReputationDelta.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(HullDamage.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(DiscoveryCode)
            .Append('|').Append(Code);
        return builder.ToString();
    }

    private int Sum(EncounterEffectKind kind)
    {
        int total = 0;
        for (int i = 0; i < Effects.Count; i++)
        {
            EncounterEffect effect = Effects[i];
            if (effect.Kind == kind)
            {
                total += effect.Value;
            }
        }

        return total;
    }
}
