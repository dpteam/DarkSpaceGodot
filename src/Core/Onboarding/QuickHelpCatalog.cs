using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;

namespace DarkSpace.Core.Onboarding;

/// <summary>Раздел короткой справки «Что дальше?».</summary>
public enum QuickHelpCategory
{
    /// <summary>Основы и первые шаги.</summary>
    Basics = 0,

    /// <summary>Передвижение и управление.</summary>
    Movement = 1,

    /// <summary>Станция: контракты, рынок, заправка.</summary>
    Station = 2,

    /// <summary>Полёт и навигация.</summary>
    Flight = 3,

    /// <summary>Стыковка и выход на станцию.</summary>
    Docking = 4,

    /// <summary>Посадка и поверхность.</summary>
    Surface = 5,

    /// <summary>Контракты и сохранение.</summary>
    Contracts = 6,

    /// <summary>Опасности и восстановление.</summary>
    Danger = 7,
}

/// <summary>Короткая человеческая подсказка простым языком без жаргона.</summary>
public sealed record QuickHelpEntry
{
    /// <summary>Стабильный идентификатор.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Раздел справки.</summary>
    public QuickHelpCategory Category { get; init; }

    /// <summary>Короткий заголовок (одна строка).</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Короткая строка «что делать» (помещается в карточку).</summary>
    public string ShortLine { get; init; } = string.Empty;

    /// <summary>Пояснение простым языком (1–2 коротких предложения).</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>Шаблон подсказки действия с токенами <see cref="PromptFormatter"/>.</summary>
    public string KeysTemplate { get; init; } = string.Empty;

    /// <summary>Id статьи путеводителя или пустая строка.</summary>
    public string GuideArticleId { get; init; } = string.Empty;
}

/// <summary>
/// Каталог коротких человеческих подсказок: что нажать, куда идти и как не потеряться.
/// Строки короткие, без длинных абзацев и без жаргона; глифы клавиш подставляются под устройство.
/// </summary>
public static class QuickHelpCatalog
{
    private static readonly QuickHelpEntry[] Entries =
    {
        new()
        {
            Id = "first-steps",
            Category = QuickHelpCategory.Basics,
            Title = "С чего начать",
            ShortLine = "Возьмите контракт на станции и идите к шлюзу.",
            Detail = "Терминал контрактов в канцелярии → принять заказ → шлюз 3 → сесть на корабль.",
            KeysTemplate = "{interact} — взаимодействовать · {guide} — путеводитель",
            GuideArticleId = "seven-priorities",
        },
        new()
        {
            Id = "move-station",
            Category = QuickHelpCategory.Movement,
            Title = "Как ходить по станции",
            ShortLine = "WASD — идти, Shift — бег, Space — прыжок.",
            Detail = "Мышь или правый стик поворачивают камеру. Z — вид от 1-го/3-го лица. У дверей и терминалов нажмите взаимодействие.",
            KeysTemplate = "{move_forward}{move_left}{move_back}{move_right} — идти · {sprint} — бег · {jump} — прыжок",
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "move-flight",
            Category = QuickHelpCategory.Movement,
            Title = "Как лететь",
            ShortLine = "Shift — лететь вперёд, Ctrl — тормозить.",
            Detail = "W/S — нос вверх и вниз, A/D — крен, Q/E — поворот. Мышь помогает целиться.",
            KeysTemplate = "{pitch_up}/{pitch_down} — нос · {thrust_forward} — тяга · {thrust_back} — тормоз",
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "move-surface",
            Category = QuickHelpCategory.Movement,
            Title = "Как ходить по планете",
            ShortLine = "WASD — идти, Shift — бег, Space — прыжок.",
            Detail = "E — собрать находку или сесть в корабль. Z — вид от первого/третьего лица.",
            KeysTemplate = "{move_forward}{move_left}{move_back}{move_right} — идти · {sprint} — бег · {jump} — прыжок",
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "station-contracts",
            Category = QuickHelpCategory.Station,
            Title = "Контракты",
            ShortLine = "Терминал контрактов в канцелярии: Enter — принять.",
            Detail = "Расторгнуть активный контракт — удерживайте X. Сдать готовый контракт — там же.",
            KeysTemplate = "{confirm} — принять · {abandon} (удерживать) — расторгнуть",
            GuideArticleId = "mission-board-l",
        },
        new()
        {
            Id = "contracts-report",
            Category = QuickHelpCategory.Contracts,
            Title = "Как сдать контракт",
            ShortLine = "Вернитесь на станцию, выйдите и откройте терминал контрактов.",
            Detail = "Стыковка G → E (выйти на станцию) → канцелярия → терминал контрактов → Enter.",
            KeysTemplate = "{dock} — стыковка · {interact} — на станцию · {confirm} — сдать",
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "station-refuel",
            Category = QuickHelpCategory.Station,
            Title = "Заправка",
            ShortLine = "Терминал заправки в кубрике; в доке также R.",
            Detail = "Топливо тратится в полёте, на посадку и взлёт. Заправляйтесь заранее.",
            KeysTemplate = "{refuel} — заправиться в доке · {interact} — терминал заправки",
            GuideArticleId = "market-cargo-refuel",
        },
        new()
        {
            Id = "station-market",
            Category = QuickHelpCategory.Station,
            Title = "Рынок",
            ShortLine = "Купить — B (на паде A), продать — N (на паде X).",
            Detail = "Рынок открывается в доке станции клавишей M или кнопкой в палитре команд.",
            KeysTemplate = "{buy} — купить · {sell} — продать · {market} — рынок в доке",
            GuideArticleId = "market-cargo-refuel",
        },
        new()
        {
            Id = "contracts-save",
            Category = QuickHelpCategory.Contracts,
            Title = "Сохранение",
            ShortLine = "F5 — быстро сохранить, F9 — быстро загрузить.",
            Detail = "Слоты сохранений — в паузе: Esc → «Сохранить» или «Загрузить».",
            KeysTemplate = "{save} — быстро сохранить · {load} — быстро загрузить",
        },
        new()
        {
            Id = "flight-target",
            Category = QuickHelpCategory.Flight,
            Title = "Выбор цели",
            ShortLine = "T — следующая цель, Tab — карта системы.",
            Detail = "На карте можно выбрать станцию или планету и назначить её целью.",
            KeysTemplate = "{target_next} — следующая цель · {map} — карта",
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "flight-autonav",
            Category = QuickHelpCategory.Flight,
            Title = "Автопилот",
            ShortLine = "N — автопилот сам доведёт корабль к выбранной цели.",
            Detail = "Нажмите N ещё раз, чтобы отменить. В ручном режиме корабль слушается тяги и штурвала.",
            KeysTemplate = "{autonav} — автопилот вкл/выкл",
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "flight-supercruise",
            Category = QuickHelpCategory.Flight,
            Title = "Быстрый полёт",
            ShortLine = "X — быстрый полёт между телами системы.",
            Detail = "В зоне тяготения планет быстрый полёт недоступен — отлетите подальше.",
            KeysTemplate = "{supercruise} — быстрый полёт",
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "dock-approach",
            Category = QuickHelpCategory.Docking,
            Title = "Как пристыковаться",
            ShortLine = "Выберите станцию целью и нажмите G рядом с ней.",
            Detail = "G в зоне доводки включает авто-доводку: корабль сам подойдёт к доку.",
            KeysTemplate = "{dock} — стыковка / авто-доводка",
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "dock-exit",
            Category = QuickHelpCategory.Docking,
            Title = "Как выйти на станцию",
            ShortLine = "В доке нажмите E — вы окажетесь на станции.",
            Detail = "Shift или тяга вперёд — отойти от станции и продолжить полёт.",
            KeysTemplate = "{interact} — выйти на станцию · {thrust_forward} — отход",
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "land-planet",
            Category = QuickHelpCategory.Surface,
            Title = "Как сесть на планету",
            ShortLine = "Подлетите к планете и нажмите F, когда она в зоне посадки.",
            Detail = "На посадочный заход нужно топливо; отменить заход можно в первые секунды.",
            KeysTemplate = "{land} — посадка",
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "surface-walk",
            Category = QuickHelpCategory.Surface,
            Title = "Вылазка на планету",
            ShortLine = "У корабля нажмите E, чтобы выйти; у находки E — собрать.",
            Detail = "Следите за временем смены, здоровьем и запасом кислорода.",
            KeysTemplate = "{interact} — выйти / собрать",
        },
        new()
        {
            Id = "surface-return",
            Category = QuickHelpCategory.Surface,
            Title = "Как вернуться на корабль",
            ShortLine = "Идите к голубой метке корабля на локаторе справа.",
            Detail = "У люка нажмите E — сядете в корабль, затем F — взлёт.",
            KeysTemplate = "{interact} — сесть в корабль · {land} — взлёт",
        },
        new()
        {
            Id = "surface-risks",
            Category = QuickHelpCategory.Danger,
            Title = "Опасности планеты",
            ShortLine = "При тревоге среды бегите к кораблю.",
            Detail = "Жара, радиация, токсины и кислота тратят здоровье. Следите за полосой опасности.",
            KeysTemplate = "{sprint} — бег · {interact} — сесть в корабль",
            GuideArticleId = "seven-priorities",
        },
        new()
        {
            Id = "stuck-help",
            Category = QuickHelpCategory.Danger,
            Title = "Если застряли",
            ShortLine = "Откройте F2 и посмотрите, что делать дальше.",
            Detail = "На поверхности идите к метке корабля, в полёте нажмите N — автопилот.",
            KeysTemplate = "{sprint} — бег · {jump} — прыжок · {autonav} — автопилот",
        },
    };

    /// <summary>Все статьи короткой справки.</summary>
    public static IReadOnlyList<QuickHelpEntry> All => Entries;

    /// <summary>Находит статью по идентификатору.</summary>
    /// <param name="id">Идентификатор.</param>
    /// <returns>Статья или <see langword="null"/>.</returns>
    public static QuickHelpEntry? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < Entries.Length; i++)
        {
            if (string.Equals(Entries[i].Id, id, StringComparison.Ordinal))
            {
                return Entries[i];
            }
        }

        return null;
    }

    /// <summary>Статьи указанного раздела.</summary>
    /// <param name="category">Раздел справки.</param>
    /// <returns>Список статей в порядке каталога.</returns>
    public static IReadOnlyList<QuickHelpEntry> ForCategory(QuickHelpCategory category)
    {
        var result = new List<QuickHelpEntry>();
        for (int i = 0; i < Entries.Length; i++)
        {
            if (Entries[i].Category == category)
            {
                result.Add(Entries[i]);
            }
        }

        return result;
    }

    /// <summary>Статьи, уместные для текущего этапа игры.</summary>
    /// <param name="stage">Этап онбординга.</param>
    /// <returns>Список статей (сначала самые нужные).</returns>
    public static IReadOnlyList<QuickHelpEntry> ForStage(OnboardingStage stage)
    {
        string[] ids = stage switch
        {
            OnboardingStage.MainMenu => new[] { "first-steps", "contracts-save", "move-station" },
            OnboardingStage.StationHub => new[]
            {
                "first-steps", "station-contracts", "move-station", "dock-approach", "station-refuel",
                "station-market", "contracts-save",
            },
            OnboardingStage.Flight => new[]
            {
                "move-flight", "flight-target", "flight-autonav", "dock-approach", "dock-exit",
                "land-planet", "flight-supercruise", "contracts-save",
            },
            OnboardingStage.Surface => new[]
            {
                "move-surface", "surface-walk", "surface-return", "surface-risks", "stuck-help",
            },
            _ => Array.Empty<string>(),
        };

        var result = new List<QuickHelpEntry>();
        for (int i = 0; i < ids.Length; i++)
        {
            QuickHelpEntry? entry = Find(ids[i]);
            if (entry is not null)
            {
                result.Add(entry);
            }
        }

        return result;
    }

    /// <summary>Строка клавиш/действий под устройство ввода.</summary>
    /// <param name="entry">Статья справки.</param>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">ASCII-глифы для PlayStation.</param>
    /// <returns>Готовая строка или пустая, если шаблон пуст.</returns>
    public static string KeysLine(QuickHelpEntry entry, InputDeviceKind device, bool asciiOnly = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return string.IsNullOrEmpty(entry.KeysTemplate)
            ? string.Empty
            : PromptFormatter.Format(entry.KeysTemplate, device, asciiOnly);
    }
}
