using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Описание исхода отношений с Империей Сектантов.</summary>
public sealed class SectantOutcomeDefinition
{
    /// <summary>Создаёт описание исхода.</summary>
    /// <param name="kind">Тип исхода.</param>
    /// <param name="galacticRelationDelta">Изменение отношений со всеми фракциями.</param>
    /// <param name="galacticWar">Исход развязывает галактическую войну.</param>
    /// <param name="badgeId">Знак отличия за исход.</param>
    /// <param name="description">Лорное описание.</param>
    public SectantOutcomeDefinition(
        SectantOutcomeKind kind,
        int galacticRelationDelta,
        bool galacticWar,
        string badgeId,
        string description)
    {
        Kind = kind;
        GalacticRelationDelta = galacticRelationDelta;
        GalacticWar = galacticWar;
        BadgeId = badgeId ?? string.Empty;
        Description = description ?? string.Empty;
    }

    /// <summary>Тип исхода.</summary>
    public SectantOutcomeKind Kind { get; }

    /// <summary>Изменение отношений со всеми.</summary>
    public int GalacticRelationDelta { get; }

    /// <summary>Галактическая война.</summary>
    public bool GalacticWar { get; }

    /// <summary>Знак отличия.</summary>
    public string BadgeId { get; }

    /// <summary>Лорное описание.</summary>
    public string Description { get; }
}

/// <summary>
/// Каталог Империи Сектантов: лор, фазы эскалации, уникальные корабли/технологии/лут,
/// диалоги, реакции и исходы.
/// </summary>
public static class SectantEmpireCatalog
{
    /// <summary>Название империи.</summary>
    public const string EmpireName = "Империя Сектантов";

    /// <summary>Родной регион — центр галактики.</summary>
    public const string HomeRegion = "Центр галактики";

    /// <summary>Внешний вид: асимметричные киборги.</summary>
    public const string Appearance = "Асимметричные киборги";

    /// <summary>Тип миров: бесплодные планеты.</summary>
    public const string SettlementKind = "Бесплодные планеты";

    /// <summary>Совет игроку: выключить автобластер в их системах.</summary>
    public const string AutoblasterAdvice =
        "Совет: выключите автобластер в их системах — они считают автоматический огонь объявлением войны.";

    /// <summary>Подсказка о связи с розыском.</summary>
    public const string WantedHint =
        "Сектанты не выдают галактический розыск, но запоминают каждый выстрел и передают данные пиратам.";

    /// <summary>Подсказка о связи с религией.</summary>
    public const string ReligionHint =
        "Приход Великого Архитектора считает их ересью; Сектанты отвечают презрением к любому культу.";

    /// <summary>Подсказка о связи с Архитектором.</summary>
    public const string ArchitectHint =
        "Их технологии помнят Архитектора лучше, чем жрецы: часть кодов всё ещё отзывается на его имя.";

    /// <summary>Знак отличия за уничтожение империи.</summary>
    public const string EradicationBadgeId = BadgeCatalog.EradicationBadgeId;

    /// <summary>Знак отличия за союз с империей.</summary>
    public const string AllianceBadgeId = BadgeCatalog.PlayingWithFireBadgeId;

    private static readonly string[] IgnoreDialogues =
    {
        "Мы не доверяем чужеземцам. Уходи, пока цел.",
        "Твой корабль слишком громкий для тишины центра.",
        "Не трогай автобластер. Здесь он не игрушка.",
    };

    private static readonly string[] CircleDialogues =
    {
        "Ты уже здесь. Мы просто смотрим, как ты дышишь.",
        "Ещё один выстрел — и мы перестанем быть вежливыми.",
        "Твой маршрут нам известен лучше, чем тебе.",
    };

    private static readonly string[] AttackDialogues =
    {
        "Ты выбрал огонь. Мы — ответ.",
        "Киборг не прощает. Киборг запоминает.",
        "Центр галактики не терпит чужих.",
    };

    private static readonly string[] Ships =
    {
        "Асимметричный перехватчик «Клинок Пустоты»",
        "Кибер-фрегат «Сшитый Разум»",
        "Носитель «Хор Молчания»",
        "Корвет «Ржавая Молитва»",
    };

    private static readonly string[] Technologies =
    {
        "Синхронизация нейрошвов",
        "Адаптивная броня из мёртвой плоти",
        "Гравитационный резак центра",
        "Протокол «Архитектор-эхо»",
    };

    private static readonly string[] Loot =
    {
        "Обломок нейрошва",
        "Ядро асимметричной киборгизации",
        "Ключ кода Архитектора",
        "Пряность из центра галактики",
    };

    private static readonly string[] Reactions =
    {
        "Выключите автобластер. Это не просьба.",
        "Оружие в их системе — уже объявление войны.",
        "Они запомнят имя твоего корабля.",
        "Кража артефакта для них — святотатство.",
        "Они кивнут: помощь чужака редка.",
        "Они примут твой обряд, но не твою веру.",
        "Сканирование они считают попыткой вскрыть их разум.",
    };

    /// <summary>Возвращает реплики фазы эскалации.</summary>
    /// <param name="phase">Фаза.</param>
    public static IReadOnlyList<string> DialoguesFor(SectantPhase phase)
    {
        string[] source = phase switch
        {
            SectantPhase.Circle => CircleDialogues,
            SectantPhase.Attack => AttackDialogues,
            _ => IgnoreDialogues,
        };
        return Array.AsReadOnly(source);
    }

    /// <summary>Возвращает типичную реакцию на действие.</summary>
    /// <param name="action">Действие игрока.</param>
    public static string ReactionFor(SectantActionKind action)
    {
        int index = (int)action;
        return index >= 0 && index < Reactions.Length ? Reactions[index] : string.Empty;
    }

    /// <summary>Уникальные корабли Сектантов.</summary>
    public static IReadOnlyList<string> UniqueShips { get; } = Array.AsReadOnly(Ships);

    /// <summary>Уникальные технологии Сектантов.</summary>
    public static IReadOnlyList<string> UniqueTechnologies { get; } = Array.AsReadOnly(Technologies);

    /// <summary>Уникальный лут Сектантов.</summary>
    public static IReadOnlyList<string> UniqueLoot { get; } = Array.AsReadOnly(Loot);

    /// <summary>Описание исхода «уничтожение империи».</summary>
    public static SectantOutcomeDefinition EradicationOutcome { get; } = new(
        SectantOutcomeKind.Eradicated,
        200,
        false,
        EradicationBadgeId,
        "Империя пала. Галактика вздыхает свободнее: знак «Искоренение зла» и +200 со всеми.");

    /// <summary>Описание исхода «союз с империей».</summary>
    public static SectantOutcomeDefinition AllianceOutcome { get; } = new(
        SectantOutcomeKind.Allied,
        -200,
        true,
        AllianceBadgeId,
        "Сектанты признали тебя. Галактика считает это игрой с огнём: −200 со всеми и война.");

    /// <summary>Возвращает описание исхода по типу.</summary>
    /// <param name="kind">Тип исхода.</param>
    public static SectantOutcomeDefinition? FindOutcome(SectantOutcomeKind kind) => kind switch
    {
        SectantOutcomeKind.Eradicated => EradicationOutcome,
        SectantOutcomeKind.Allied => AllianceOutcome,
        _ => null,
    };
}