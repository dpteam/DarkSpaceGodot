using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Тексты секретных систем для журнала, сканера, слухов и HUD.
/// </summary>
/// <remarks>
/// Все строки детерминированы: форматирование идёт в <see cref="CultureInfo.InvariantCulture"/>,
/// без обращения к текущей культуре, часам и локали. Поэтому журнал и подсказки совпадают
/// в одиночной игре, кооперативе и тестах.
/// </remarks>
public static class SecretSystemText
{
    private const string Dash = "—";

    /// <summary>Подпись вида секретной системы.</summary>
    /// <param name="kind">Вид системы.</param>
    public static string KindLabel(SecretSystemKind kind) => kind switch
    {
        SecretSystemKind.SolarSystem => "КОЛЫБЕЛЬ",
        SecretSystemKind.ArchitectParadise => "РАЙ АРХИТЕКТОРА",
        SecretSystemKind.GalacticCoreVoice => "ГОЛОС ЯДРА",
        SecretSystemKind.ArchitectForge => "КУЗНЯ АРХИТЕКТОРА",
        SecretSystemKind.SeedVault => "ХРАНИЛИЩЕ СЕМЯН",
        SecretSystemKind.GhostFleet => "ФЛОТ-ПРИЗРАК",
        _ => "НЕИЗВЕСТНЫЙ СЕКРЕТ",
    };

    /// <summary>Подпись вида тела внутри секретной системы.</summary>
    /// <param name="kind">Вид тела.</param>
    public static string BodyKindLabel(SecretBodyKind kind) => kind switch
    {
        SecretBodyKind.Star => "ЗВЕЗДА",
        SecretBodyKind.Planet => "ПЛАНЕТА",
        SecretBodyKind.Moon => "СПУТНИК",
        SecretBodyKind.DwarfPlanet => "КАРЛИКОВАЯ ПЛАНЕТА",
        SecretBodyKind.AsteroidBelt => "ПОЯС",
        SecretBodyKind.GasGiant => "ГАЗОВЫЙ ГИГАНТ",
        SecretBodyKind.Temple => "ХРАМ",
        SecretBodyKind.Garden => "САД",
        SecretBodyKind.Gate => "ВРАТА",
        SecretBodyKind.Guardian => "СТРАЖ",
        _ => "АРХИВ",
    };

    /// <summary>Подпись доступности системы.</summary>
    /// <param name="availability">Доступность.</param>
    public static string AvailabilityLabel(SecretAvailability availability) => availability switch
    {
        SecretAvailability.Available => "ДОСТУПНА",
        SecretAvailability.Consumed => "ИЗРАСХОДОВАНА",
        SecretAvailability.Altered => "ИЗМЕНЕНА",
        _ => "ИСЧЕЗЛА",
    };

    /// <summary>Подпись скрытости системы по каналам.</summary>
    /// <param name="concealment">Флаги скрытости.</param>
    public static string ConcealmentLabel(SecretConcealment concealment)
    {
        if (concealment == SecretConcealment.None)
        {
            return "НЕ СКРЫТА";
        }

        if (concealment == SecretConcealment.All)
        {
            return "СКРЫТА ВЕЗДЕ";
        }

        var parts = new List<string>(4);
        if ((concealment & SecretConcealment.Map) != 0)
        {
            parts.Add("КАРТА");
        }

        if ((concealment & SecretConcealment.Scanner) != 0)
        {
            parts.Add("СКАНЕР");
        }

        if ((concealment & SecretConcealment.Charts) != 0)
        {
            parts.Add("ТАБЛИЦЫ");
        }

        if ((concealment & SecretConcealment.Registry) != 0)
        {
            parts.Add("РЕЕСТР");
        }

        return "СКРЫТА: " + string.Join(" · ", parts);
    }

    /// <summary>Подпись правил защиты тела.</summary>
    /// <param name="protection">Флаги защиты.</param>
    public static string ProtectionLabel(SecretBodyProtection protection)
    {
        if (protection == SecretBodyProtection.None)
        {
            return "БЕЗ ЗАЩИТЫ";
        }

        var parts = new List<string>(4);
        if ((protection & SecretBodyProtection.CannotDestroy) != 0)
        {
            parts.Add("НЕЛЬЗЯ РАЗРУШАТЬ");
        }

        if ((protection & SecretBodyProtection.CannotTerraform) != 0)
        {
            parts.Add("НЕЛЬЗЯ ТЕРРАФОРМИРОВАТЬ");
        }

        if ((protection & SecretBodyProtection.DestructionConsequence) != 0)
        {
            parts.Add("РАЗРУШЕНИЕ С ПОСЛЕДСТВИЯМИ");
        }

        if ((protection & SecretBodyProtection.TerraformConsequence) != 0)
        {
            parts.Add("ТЕРРАФОРМИНГ С ПОСЛЕДСТВИЯМИ");
        }

        if ((protection & SecretBodyProtection.Sacred) != 0)
        {
            parts.Add("СВЯЩЕННО");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Подпись видов последствий.</summary>
    /// <param name="kinds">Флаги последствий.</param>
    public static string ConsequenceLabel(SecretConsequenceKind kinds)
    {
        if (kinds == SecretConsequenceKind.None)
        {
            return "БЕЗ ПОСЛЕДСТВИЙ";
        }

        var parts = new List<string>(8);
        if ((kinds & SecretConsequenceKind.ReputationLoss) != 0)
        {
            parts.Add("РЕПУТАЦИЯ");
        }

        if ((kinds & SecretConsequenceKind.ReligionOutrage) != 0)
        {
            parts.Add("ГНЕВ ХРАМА");
        }

        if ((kinds & SecretConsequenceKind.Wanted) != 0)
        {
            parts.Add("РОЗЫСК");
        }

        if ((kinds & SecretConsequenceKind.RaceHostility) != 0)
        {
            parts.Add("ВРАЖДЕБНОСТЬ РАС");
        }

        if ((kinds & SecretConsequenceKind.Achievement) != 0)
        {
            parts.Add("ДОСТИЖЕНИЕ");
        }

        if ((kinds & SecretConsequenceKind.LossOfLoot) != 0)
        {
            parts.Add("ПОТЕРЯ ЛУТА");
        }

        if ((kinds & SecretConsequenceKind.SystemDestroyed) != 0)
        {
            parts.Add("СИСТЕМА РАЗРУШЕНА");
        }

        if ((kinds & SecretConsequenceKind.SystemTerraformed) != 0)
        {
            parts.Add("СИСТЕМА ИЗМЕНЕНА");
        }

        if ((kinds & SecretConsequenceKind.Lore) != 0)
        {
            parts.Add("ЛОР");
        }

        if ((kinds & SecretConsequenceKind.FactionWar) != 0)
        {
            parts.Add("ВОЙНА");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>Текст причины отказа для журнала и UI.</summary>
    /// <param name="refusal">Причина отказа.</param>
    public static string RefusalText(SecretAccessRefusal refusal) => refusal switch
    {
        SecretAccessRefusal.None => "Вход разрешён.",
        SecretAccessRefusal.InvalidRequest => "Запрос на вход некорректен: секрет не найден.",
        SecretAccessRefusal.UnknownSecret => "Такой системы нет ни на одной карте.",
        SecretAccessRefusal.SystemVanished => "Система исчезла. Здесь больше нечего искать.",
        SecretAccessRefusal.AlreadyConsumed => "Одноразовый вход уже израсходован.",
        SecretAccessRefusal.CooldownActive => "Слишком рано возвращаться: проход ещё не остыл.",
        SecretAccessRefusal.CoordinatesUnknown => "Нет координат: сначала нужен точный адрес.",
        SecretAccessRefusal.RumorsInsufficient => "Слухов слишком мало, чтобы поверить в этот маршрут.",
        SecretAccessRefusal.QuestIncomplete => "Вход требует завершённого дела, а оно ещё не закрыто.",
        SecretAccessRefusal.ItemMissing => "Нужного предмета нет в трюме.",
        SecretAccessRefusal.RankTooLow => "Ранг слишком низок: стражи не откроют врата.",
        _ => "Читерский флаг здесь не действует: проход закрыт правилами мира.",
    };

    /// <summary>Текст разрешающего решения для обычного входа.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string GrantText(SecretSystemDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return "Вход открыт: " + definition.Title + " принимает гостя.";
    }

    /// <summary>Текст разрешающего решения для песочницы.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string SandboxGrantText(SecretSystemDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return "Песочница: " + definition.Title + " открыт без условий. Достижения не выдаются.";
    }

    /// <summary>Форматирует дистанцию в световых годах без зависимости от культуры.</summary>
    /// <param name="distanceLy">Дистанция в световых годах.</param>
    public static string FormatDistanceLy(double distanceLy)
    {
        double value = double.IsFinite(distanceLy) ? Math.Max(0.0, distanceLy) : 0.0;
        if (value >= 1000.0)
        {
            return value.ToString("0", CultureInfo.InvariantCulture) + " св. лет";
        }

        return value.ToString("0.#", CultureInfo.InvariantCulture) + " св. лет";
    }

    /// <summary>Форматирует кредиты без зависимости от культуры.</summary>
    /// <param name="credits">Сумма кредитов.</param>
    public static string FormatCredits(int credits)
        => Math.Max(0, credits).ToString("0", CultureInfo.InvariantCulture) + " кр.";

    /// <summary>Строка журнала о посещении секретной системы.</summary>
    /// <param name="definition">Определение секрета.</param>
    /// <param name="state">Состояние прогресса.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static string VisitSummary(SecretSystemDefinition definition, SecretAccessState state)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(state);
        return definition.Title + " " + Dash + " " + AvailabilityLabel(state.Availability)
            + ", визитов: " + state.VisitCount.ToString(CultureInfo.InvariantCulture)
            + ", тел: " + definition.Bodies.Count.ToString(CultureInfo.InvariantCulture);
    }
}
