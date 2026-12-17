using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Diary;

/// <summary>Профиль типа события: нейтральная тема, теги, важность, настроение и вес.</summary>
/// <remarks>
/// Вес 0…1 — «сколько эмоций несёт событие само по себе». Он складывается с новизной и
/// контрастом в оценке интересности, поэтому гибель экипажа проходит отбор почти всегда,
/// а рутинная торговля — только при необычном контексте.
/// </remarks>
public sealed record DiaryEventProfile
{
    /// <summary>Тип события.</summary>
    public required DiaryEventKind Kind { get; init; }

    /// <summary>Нейтральная тема (в нижнем регистре, без точки).</summary>
    public required string Subject { get; init; }

    /// <summary>Теги по умолчанию.</summary>
    public required IReadOnlyList<string> Tags { get; init; }

    /// <summary>Важность по умолчанию.</summary>
    public required DiaryImportance Importance { get; init; }

    /// <summary>Настроение по умолчанию.</summary>
    public required DiaryMood Mood { get; init; }

    /// <summary>Эмоциональный вес 0…1.</summary>
    public required double Weight01 { get; init; }
}

/// <summary>Значения подстановки в шаблоны рассказчика.</summary>
/// <param name="Subject">Тема события (нижний регистр).</param>
/// <param name="PlaceShort">Короткое место.</param>
/// <param name="PlaceFull">Полное место.</param>
/// <param name="System">Система.</param>
/// <param name="Planet">Планета.</param>
/// <param name="Participant">Первый участник или «очевидец».</param>
/// <param name="Item">Предмет или тема события.</param>
/// <param name="Number">Число события или «пара кредитов».</param>
/// <param name="Date">Игровая дата.</param>
public readonly record struct DiaryTemplateValues(
    string Subject,
    string PlaceShort,
    string PlaceFull,
    string System,
    string Planet,
    string Participant,
    string Item,
    string Number,
    string Date);

/// <summary>
/// Каталог русских шаблонов дневника: профили событий и наборы заголовков/текстов/добавок по тонам.
/// </summary>
/// <remarks>
/// <para>
/// Шаблоны шутят о ситуациях, космосе, фракциях, Архитекторе, пиратах и самом рассказчике —
/// не о реальных людях и группах. Подстановки ограничены темой, местом, участником, предметом,
/// числом и датой; после подстановки текст проходит <see cref="DiarySafety"/>.
/// </para>
/// <para>
/// Выбор варианта выполняет <see cref="DiaryNarrator"/> детерминированно от сида события,
/// поэтому одна и та же запись всегда воспроизводится одинаково.
/// </para>
/// </remarks>
public static class DiaryTemplateLibrary
{
    private static readonly DiaryEventProfile[] Profiles =
    {
        new()
        {
            Kind = DiaryEventKind.Meeting,
            Subject = "новое знакомство",
            Tags = new[] { "знакомство", "npc" },
            Importance = DiaryImportance.Minor,
            Mood = DiaryMood.Neutral,
            Weight01 = 0.40,
        },
        new()
        {
            Kind = DiaryEventKind.AllyDeath,
            Subject = "гибель союзника",
            Tags = new[] { "гибель", "союзники" },
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Grim,
            Weight01 = 0.95,
        },
        new()
        {
            Kind = DiaryEventKind.PetDeath,
            Subject = "гибель питомца",
            Tags = new[] { "гибель", "питомцы" },
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Grim,
            Weight01 = 0.95,
        },
        new()
        {
            Kind = DiaryEventKind.CrewDeath,
            Subject = "гибель члена экипажа",
            Tags = new[] { "гибель", "экипаж" },
            Importance = DiaryImportance.Historic,
            Mood = DiaryMood.Grim,
            Weight01 = 1.00,
        },
        new()
        {
            Kind = DiaryEventKind.RareFind,
            Subject = "редкая находка",
            Tags = new[] { "находка", "исследование" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Awe,
            Weight01 = 0.65,
        },
        new()
        {
            Kind = DiaryEventKind.Artifact,
            Subject = "найденный артефакт",
            Tags = new[] { "артефакт", "находка" },
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Awe,
            Weight01 = 0.80,
        },
        new()
        {
            Kind = DiaryEventKind.Danger,
            Subject = "опасная ситуация",
            Tags = new[] { "опасность" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Tense,
            Weight01 = 0.70,
        },
        new()
        {
            Kind = DiaryEventKind.Rescue,
            Subject = "чудесное спасение",
            Tags = new[] { "спасение", "опасность" },
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Grateful,
            Weight01 = 0.85,
        },
        new()
        {
            Kind = DiaryEventKind.ContractSigned,
            Subject = "заключённый контракт",
            Tags = new[] { "контракт" },
            Importance = DiaryImportance.Minor,
            Mood = DiaryMood.Neutral,
            Weight01 = 0.30,
        },
        new()
        {
            Kind = DiaryEventKind.ContractFailed,
            Subject = "проваленный контракт",
            Tags = new[] { "контракт", "провал" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Tense,
            Weight01 = 0.55,
        },
        new()
        {
            Kind = DiaryEventKind.WarDeclared,
            Subject = "объявленная война",
            Tags = new[] { "война", "фракции" },
            Importance = DiaryImportance.Historic,
            Mood = DiaryMood.Tense,
            Weight01 = 0.90,
        },
        new()
        {
            Kind = DiaryEventKind.PeaceSigned,
            Subject = "заключённый мир",
            Tags = new[] { "мир", "фракции" },
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Grateful,
            Weight01 = 0.70,
        },
        new()
        {
            Kind = DiaryEventKind.Alliance,
            Subject = "новый союз",
            Tags = new[] { "союз", "фракции" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Proud,
            Weight01 = 0.60,
        },
        new()
        {
            Kind = DiaryEventKind.Betrayal,
            Subject = "предательство",
            Tags = new[] { "предательство", "фракции" },
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Grim,
            Weight01 = 0.90,
        },
        new()
        {
            Kind = DiaryEventKind.Achievement,
            Subject = "новое достижение",
            Tags = new[] { "достижение" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Proud,
            Weight01 = 0.60,
        },
        new()
        {
            Kind = DiaryEventKind.SecretSystem,
            Subject = "секретная система",
            Tags = new[] { "секрет", "система" },
            Importance = DiaryImportance.Historic,
            Mood = DiaryMood.Awe,
            Weight01 = 0.85,
        },
        new()
        {
            Kind = DiaryEventKind.FunnyIncident,
            Subject = "забавный случай",
            Tags = new[] { "юмор" },
            Importance = DiaryImportance.Minor,
            Mood = DiaryMood.Amused,
            Weight01 = 0.45,
        },
        new()
        {
            Kind = DiaryEventKind.ShipPurchase,
            Subject = "новый корабль",
            Tags = new[] { "корабль", "покупка" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Proud,
            Weight01 = 0.55,
        },
        new()
        {
            Kind = DiaryEventKind.ShipLoss,
            Subject = "потеря корабля",
            Tags = new[] { "корабль", "потеря" },
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Grim,
            Weight01 = 0.80,
        },
        new()
        {
            Kind = DiaryEventKind.PersonalRecord,
            Subject = "личный рекорд",
            Tags = new[] { "рекорд" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Proud,
            Weight01 = 0.50,
        },
        new()
        {
            Kind = DiaryEventKind.CoopEvent,
            Subject = "совместное дело",
            Tags = new[] { "кооператив" },
            Importance = DiaryImportance.Minor,
            Mood = DiaryMood.Amused,
            Weight01 = 0.35,
        },
        new()
        {
            Kind = DiaryEventKind.Trade,
            Subject = "выгодная сделка",
            Tags = new[] { "торговля" },
            Importance = DiaryImportance.Trivial,
            Mood = DiaryMood.Neutral,
            Weight01 = 0.15,
        },
        new()
        {
            Kind = DiaryEventKind.Discovery,
            Subject = "открытие",
            Tags = new[] { "открытие", "исследование" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Awe,
            Weight01 = 0.50,
        },
        new()
        {
            Kind = DiaryEventKind.Anomaly,
            Subject = "аномалия",
            Tags = new[] { "аномалия", "космос" },
            Importance = DiaryImportance.Notable,
            Mood = DiaryMood.Tense,
            Weight01 = 0.55,
        },
    };

    private static readonly string[] DryLogTitles =
    {
        "{Subject}. Запись сделана без эмоций, как и положено",
        "Бортжурнал: {subject}",
        "{Subject}. Коротко: так было",
        "Отметка: {subject}, {place}",
    };

    private static readonly string[] DryLogTexts =
    {
        "{date}: {subject}. Место: {place}. Оценок не будет — журнал не спорит.",
        "Зафиксировано {subject} в {place}. Объект: {item}. Система {system} не комментирует.",
        "{subject}. {participant} в курсе. Дальше по расписанию.",
        "Короткая строка на память: {subject}, {place}, {date}.",
    };

    private static readonly string[] DryLogFlavors =
    {
        "Журнал сохраняет молчание.",
        "Спорить с записью бессмысленно.",
        "Так и запишем.",
        "Без комментариев.",
    };

    private static readonly string[] TiredPilotTitles =
    {
        "{Subject}, и ещё один день в вакууме",
        "Опять {subject}. Спасибо, вселенная, я не голоден",
        "{Subject}: смена продолжается, кофе кончился",
        "Ещё одна запись про {subject}, потому что кто-то должен",
    };

    private static readonly string[] TiredPilotTexts =
    {
        "День начался с {subject}. Потом стало поздно, и вот я пишу это в {place}.",
        "{subject} в {system}. Кажется, вакуум уже смеётся первым.",
        "Записываю {subject}, пока {participant} не убедил меня, что это сон.",
        "{subject}. Где-то там {date}, а я всё ещё на смене.",
    };

    private static readonly string[] TiredPilotFlavors =
    {
        "Где-то там мой отдых, точно помню.",
        "Ещё одна страница, ещё одна кружка.",
        "Когда-нибудь я это перечитаю.",
        "План: дожить до следующей записи.",
    };

    private static readonly string[] TabloidTitles =
    {
        "ШОК! {Subject}!",
        "Вы не поверите: {subject} в {place}",
        "Экстренно: {subject}. Подробности — внутри",
        "{Subject}: сенсация, которую скрывали три секунды",
    };

    private static readonly string[] TabloidTexts =
    {
        "Только что в {place}: {subject}. Очевидцы молчат, но мы уже всё придумали.",
        "СЕНСАЦИЯ. {subject}. {participant} якобы в шоке. Источник — мы сами.",
        "{subject} в {system}! Космос в панике, мы в восторге.",
        "Срочно: {subject}. Говорят, речь о сумме {number}. Проверять мы не будем.",
    };

    private static readonly string[] TabloidFlavors =
    {
        "Подробности у нас будут, но позже.",
        "Очевидцев не нашли, но мы искали громко.",
        "Редакция требует ещё одних подробностей.",
        "Следите за развитием, мы тоже.",
    };

    private static readonly string[] PropagandaTitles =
    {
        "Во имя Архитектора: {subject}",
        "{Subject} — триумф дисциплины",
        "Официально: {subject} в {place}",
        "Трудовой подвиг: {subject}",
    };

    private static readonly string[] PropagandaTexts =
    {
        "С гордостью сообщаем: {subject}. Личный состав проявил дисциплину в {place}.",
        "{subject}. Архитектор видит усердие. {participant} награждён записью в журнал.",
        "В {system} достигнут рубеж: {subject}. Не время расслабляться.",
        "Официальная хроника: {subject}. Критики нет — критиков нет.",
    };

    private static readonly string[] PropagandaFlavors =
    {
        "Работаем дальше.",
        "Дисциплина — наше всё.",
        "План исполнен в срок.",
        "Гордимся в установленном порядке.",
    };

    private static readonly string[] ArchitectTitles =
    {
        "Наблюдение: {subject}",
        "Запись Архитектора: {subject}",
        "{Subject} — мелкий штрих, который мы сохранили",
        "Мы помним: {subject}",
    };

    private static readonly string[] ArchitectTexts =
    {
        "Смертный {participant} столкнулся с {subject} в {place}. Мы не мешали.",
        "Наблюдаем: {subject}. В {system} это повторяется с завидным постоянством.",
        "{subject}. {participant} считает это важным. Пусть считает.",
        "Мы записали {subject} в {place}. Историю творят мелкие существа, пока мы смотрим.",
    };

    private static readonly string[] ArchitectFlavors =
    {
        "Мы подождём.",
        "Это ничего не меняет.",
        "Так было и так будет.",
        "Интересно, но не слишком.",
    };

    private static readonly string[] PirateTitles =
    {
        "{Subject}. Держите карманы шире",
        "Йо-хо: {subject}",
        "{Subject}, или как нас обчистили красиво",
        "Бортжурнал без свидетелей: {subject}",
    };

    private static readonly string[] PirateTexts =
    {
        "Было дело в {place}: {subject}. Никто не пострадал, кроме планов.",
        "{subject}. {participant} клянётся, что так и было.",
        "В {system} снова {subject}. Держим порох сухим, а улыбки — наглыми.",
        "{subject}. Ставка — {number}, и это не обсуждается. Объект: {item}.",
    };

    private static readonly string[] PirateFlavors =
    {
        "И это ещё не худшая сделка.",
        "Продолжаем улыбаться и не оборачиваться.",
        "Запишемся — потом посмеёмся.",
        "Все живы, значит, день удался.",
    };

    /// <summary>Возвращает профиль типа события.</summary>
    /// <param name="kind">Тип события.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип неизвестен.</exception>
    public static DiaryEventProfile Profile(DiaryEventKind kind)
    {
        for (int i = 0; i < Profiles.Length; i++)
        {
            if (Profiles[i].Kind == kind)
            {
                return Profiles[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип события дневника.");
    }

    /// <summary>Возвращает шаблоны заголовков для тона.</summary>
    /// <param name="tone">Тон.</param>
    public static IReadOnlyList<string> TitlePatterns(DiaryTone tone) => tone switch
    {
        DiaryTone.DryLog => DryLogTitles,
        DiaryTone.TiredPilot => TiredPilotTitles,
        DiaryTone.Tabloid => TabloidTitles,
        DiaryTone.Propaganda => PropagandaTitles,
        DiaryTone.Architect => ArchitectTitles,
        DiaryTone.Pirate => PirateTitles,
        _ => DryLogTitles,
    };

    /// <summary>Возвращает шаблоны текста для тона.</summary>
    /// <param name="tone">Тон.</param>
    public static IReadOnlyList<string> TextPatterns(DiaryTone tone) => tone switch
    {
        DiaryTone.DryLog => DryLogTexts,
        DiaryTone.TiredPilot => TiredPilotTexts,
        DiaryTone.Tabloid => TabloidTexts,
        DiaryTone.Propaganda => PropagandaTexts,
        DiaryTone.Architect => ArchitectTexts,
        DiaryTone.Pirate => PirateTexts,
        _ => DryLogTexts,
    };

    /// <summary>Возвращает короткие добавки (шутки) для тона.</summary>
    /// <param name="tone">Тон.</param>
    public static IReadOnlyList<string> FlavorPatterns(DiaryTone tone) => tone switch
    {
        DiaryTone.DryLog => DryLogFlavors,
        DiaryTone.TiredPilot => TiredPilotFlavors,
        DiaryTone.Tabloid => TabloidFlavors,
        DiaryTone.Propaganda => PropagandaFlavors,
        DiaryTone.Architect => ArchitectFlavors,
        DiaryTone.Pirate => PirateFlavors,
        _ => DryLogFlavors,
    };

    /// <summary>Подставляет значения в шаблон; неизвестные фигурные скобки не остаются.</summary>
    /// <param name="pattern">Шаблон с токенами вида <c>{subject}</c>.</param>
    /// <param name="values">Значения подстановки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="pattern"/> равен <see langword="null"/>.</exception>
    public static string Apply(string pattern, in DiaryTemplateValues values)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        string result = pattern
            .Replace("{Subject}", CapitalizeFirst(values.Subject), StringComparison.Ordinal)
            .Replace("{subject}", values.Subject, StringComparison.Ordinal)
            .Replace("{Place}", CapitalizeFirst(values.PlaceShort), StringComparison.Ordinal)
            .Replace("{place}", values.PlaceShort, StringComparison.Ordinal)
            .Replace("{System}", CapitalizeFirst(values.System), StringComparison.Ordinal)
            .Replace("{system}", values.System, StringComparison.Ordinal)
            .Replace("{Planet}", CapitalizeFirst(values.Planet), StringComparison.Ordinal)
            .Replace("{planet}", values.Planet, StringComparison.Ordinal)
            .Replace("{Participant}", CapitalizeFirst(values.Participant), StringComparison.Ordinal)
            .Replace("{participant}", values.Participant, StringComparison.Ordinal)
            .Replace("{Item}", CapitalizeFirst(values.Item), StringComparison.Ordinal)
            .Replace("{item}", values.Item, StringComparison.Ordinal)
            .Replace("{number}", values.Number, StringComparison.Ordinal)
            .Replace("{date}", values.Date, StringComparison.Ordinal);
        return CleanupRemainder(result);
    }

    /// <summary>Делает первую букву заглавной (без изменения остальных).</summary>
    /// <param name="value">Строка (может быть <see langword="null"/>).</param>
    public static string CapitalizeFirst(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (char.IsUpper(value[0]))
        {
            return value;
        }

        return char.ToUpperInvariant(value[0]) + value.Substring(1);
    }

    /// <summary>Форматирует число события для подстановки.</summary>
    /// <param name="value">Число (0 — «пара кредитов»).</param>
    public static string FormatNumber(long value)
        => value == 0L
            ? "пара кредитов"
            : value.ToString(CultureInfo.InvariantCulture);

    // Нераспознанные токены не должны утекать в сохранённый текст.
    private static string CleanupRemainder(string text)
    {
        if (text.IndexOf('{') < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        bool inside = false;
        foreach (char c in text)
        {
            if (c == '{')
            {
                inside = true;
                continue;
            }

            if (c == '}')
            {
                inside = false;
                continue;
            }

            if (!inside)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}