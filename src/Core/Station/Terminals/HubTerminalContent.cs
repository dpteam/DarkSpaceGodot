using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Text;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Station.Terminals;

/// <summary>
/// Контекст для генерации содержимого терминала: только данные игры, без времени ОС и случайности.
/// </summary>
/// <param name="StationName">Название станции.</param>
/// <param name="SystemName">Название системы.</param>
/// <param name="WorldSeed">Сид мира (детерминированные строки и цены).</param>
/// <param name="TimeSeconds">Игровое время станции в секундах.</param>
/// <param name="Credits">Баланс игрока для банка/вендинга.</param>
/// <param name="Fuel">Текущее топливо.</param>
/// <param name="FuelCapacity">Полная заправка.</param>
/// <param name="ShipName">Название корабля для реестра.</param>
/// <param name="Callsign">Позывной пилота для профиля.</param>
/// <param name="RunIndex">Номер смены.</param>
/// <param name="DockCode">Код шлюза (например, «3»).</param>
/// <param name="Variant">Вариант страницы: циклическое действие игрока (позывной, проверка).</param>
public readonly record struct HubTerminalContext(
    string StationName,
    string SystemName,
    ulong WorldSeed,
    double TimeSeconds,
    double Credits,
    double Fuel,
    double FuelCapacity,
    string ShipName,
    string Callsign,
    int RunIndex,
    string DockCode,
    int Variant)
{
    /// <summary>Стандартный контекст для тестов и предпросмотра.</summary>
    public static HubTerminalContext Default => new(
        "Станция «Одиссей»",
        "Одиссей",
        0x4F4459414C555441UL,
        12.0 * 3600.0,
        1000.0,
        40.0,
        40.0,
        "Утренняя Звезда",
        "Пилот",
        0,
        "3",
        0);
}

/// <summary>
/// Одна страница терминала: заголовок, строки и (для вендинга) цена покупки.
/// </summary>
/// <param name="Heading">Заголовок страницы.</param>
/// <param name="Lines">Строки содержимого (гарантированно непустые).</param>
/// <param name="PriceCredits">Цена покупки в кредитах; 0 — страница только для чтения.</param>
public sealed record HubTerminalPage(string Heading, IReadOnlyList<string> Lines, int PriceCredits = 0);

/// <summary>
/// Готовое представление терминала для панели 640×480.
/// </summary>
/// <param name="Action">Действие терминала.</param>
/// <param name="Title">Заголовок панели.</param>
/// <param name="Status">Строка состояния (свежая проверка, покупка, позывной).</param>
/// <param name="Pages">Страницы в стабильном порядке.</param>
public sealed record HubTerminalView(
    HubTerminalAction Action,
    string Title,
    string Status,
    IReadOnlyList<HubTerminalPage> Pages);

/// <summary>
/// Детерминированное содержимое терминалов хаба: справка, рейсы, диагностика, вендинг,
/// реестр кораблей, профиль и питомцы.
/// </summary>
/// <remarks>
/// Все числа и строки выводятся из <see cref="HubTerminalContext.WorldSeed"/> и игрового времени;
/// системные часы, случайность времени выполнения и хеш-коды объектов не используются,
/// поэтому одинаковый контекст всегда даёт одинаковый экран (и golden-снимок симуляции не затрагивается).
/// </remarks>
public static class HubTerminalContent
{
    private const double DaySeconds = 86400.0;
    private const int VendingPriceMin = 8;
    private const int VendingPriceMax = 34;

    private static readonly string[] CrewNames =
    {
        "Ирина Кей",
        "Томас Рейн",
        "Сора Накамура",
        "Дан Альварес",
        "Марта О'Нил",
        "Ким Вэй",
        "Юрий Волк",
        "Ада Стейн",
    };

    private static readonly string[] RegistryClasses =
    {
        "транспорт «Караван»",
        "разведчик «Стриж»",
        "грузовик «Мул»",
        "курьер «Игла»",
        "буксир «Якорь»",
    };

    private static readonly string[] PetNames =
    {
        "Шум",
        "Пыль",
        "Клякса",
        "Ржавчик",
        "Мох",
        "Тихон",
        "Искра",
        "Бублик",
    };

    private static readonly string[] PetSpecies =
    {
        "меховой кот",
        "песчаный хомяк",
        "кристальный ящер",
        "грибной ёж",
        "орбитальный попугай",
    };

    private static readonly string[] GalnetHeads =
    {
        "КОМИССИЯ ПРОВЕРИТ ТАРИФЫ НА ВОДУ",
        "АРХИВ НЕДЕЛИ: СНОВА ПРОПАЛ КУРЬЕР",
        "ТИХИЙ РЕЙС ДОБАВИЛ ДВЕ СМЕНЫ",
        "ГИЛЬДИЯ ПЕРЕВОДЧИКОВ ИЩЕТ НОЧНИКОВ",
        "ШЛЮЗ 3 РАБОТАЕТ ШТАТНО, ЧТО ПОДОЗРИТЕЛЬНО",
        "СОВЕТ НАПОМИНАЕТ: ЛОГИ — ЭТО ТОЖЕ БАГАЖ",
    };

    private static readonly string[] InfoFacts =
    {
        "Станция держит орбиту без единого пропущенного обеда.",
        "Все шлюзы герметичны. Почти все. По документам — все.",
        "Вода в кулере проходит тройную фильтрацию и один слух.",
        "Ночная смена не спит. Она просто медленно моргает.",
        "Если нашли чужой ключ — сдайте в реестр, не открывайте шкафчик.",
        "Кредиты не пахнут. Пахнет только переработка.",
        "Аварийный выход находится там, где написано «аварийный выход».",
    };

    private static readonly string[] VendingItems =
    {
        "СНЕК-БЛОК «ОРБИТА»",
        "ГАЗИРОВКА «ВАКУУМ»",
        "ПРОТЕИН «ТИХИЙ ДОК»",
        "ПЕЧЕНЬЕ «ЛОГ СМЕНЫ»",
        "КОФЕ «ГИПЕРСВЕТ»",
        "СУХПАЁК «АВАРИЙНЫЙ»",
    };

    private static readonly string[] VendingNotes =
    {
        "хрустит громче, чем двигатель",
        "пузырьки летят вверх, как кредиты",
        "вкус нейтральный, как отчёт",
        "одно печенье = одна закрытая задача",
        "бодрит до конца смены и ещё немного",
        "не требует разогрева, требует оптимизма",
    };

    /// <summary>Строит представление терминала для действия и контекста.</summary>
    /// <param name="action">Действие терминала.</param>
    /// <param name="context">Данные игры для строк.</param>
    /// <returns>Готовое представление с хотя бы одной страницей.</returns>
    public static HubTerminalView Build(HubTerminalAction action, in HubTerminalContext context)
    {
        HubTerminalDefinition? definition = FindDefinition(action);
        string title = definition?.Title ?? action.ToString().ToUpperInvariant();
        string status = BuildStatus(action, context);
        IReadOnlyList<HubTerminalPage> pages = BuildPages(action, context);
        if (pages.Count == 0)
        {
            pages = new[] { new HubTerminalPage("ПУСТО", new[] { "Данных пока нет." }) };
        }

        return new HubTerminalView(action, title, status, pages);
    }

    /// <summary>Возвращает цену текущей страницы вендинга (0 для остальных действий).</summary>
    /// <param name="action">Действие терминала.</param>
    /// <param name="pageIndex">Индекс страницы.</param>
    /// <param name="context">Контекст (цена зависит от сида).</param>
    public static int PriceOf(HubTerminalAction action, int pageIndex, in HubTerminalContext context)
    {
        if (action != HubTerminalAction.Vending)
        {
            return 0;
        }

        int index = Math.Clamp(pageIndex, 0, VendingItems.Length - 1);
        return VendingPrice(context.WorldSeed, index);
    }

    private static HubTerminalDefinition? FindDefinition(HubTerminalAction action)
    {
        IReadOnlyList<HubTerminalDefinition> all = HubTerminalCatalog.All;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Action == action)
            {
                return all[i];
            }
        }

        return null;
    }

    private static string BuildStatus(HubTerminalAction action, in HubTerminalContext context) => action switch
    {
        HubTerminalAction.Bank => "Баланс: " + Credits(context.Credits),
        HubTerminalAction.Vending => "Баланс: " + Credits(context.Credits),
        HubTerminalAction.FlightSchedule => "Местное время: " + Clock(context.TimeSeconds),
        HubTerminalAction.Diagnostics => context.Variant > 0 ? "Проверка завершена · замечаний 0" : "Проверка не запускалась",
        HubTerminalAction.Profile => "Позывной: " + Callsign(context),
        HubTerminalAction.Pets => "Питомник: открыт",
        HubTerminalAction.ShipRegistry => "Судно: " + ShipName(context),
        HubTerminalAction.NavigationMap => "Точка старта: сектор A · шлюз " + context.DockCode,
        HubTerminalAction.Media => "Лента обновлена: " + Clock(context.TimeSeconds),
        HubTerminalAction.MissionBoard => "Смена " + (context.RunIndex + 1).ToString(CultureInfo.InvariantCulture),
        _ => context.StationName,
    };

    private static IReadOnlyList<HubTerminalPage> BuildPages(HubTerminalAction action, in HubTerminalContext context) => action switch
    {
        HubTerminalAction.Info => BuildInfo(context),
        HubTerminalAction.Bank => BuildBank(context),
        HubTerminalAction.MissionBoard => BuildMissionBoard(context),
        HubTerminalAction.FlightSchedule => BuildFlightSchedule(context),
        HubTerminalAction.Diagnostics => BuildDiagnostics(context),
        HubTerminalAction.Media => BuildMedia(context),
        HubTerminalAction.Vending => BuildVending(context),
        HubTerminalAction.ShipRegistry => BuildRegistry(context),
        HubTerminalAction.NavigationMap => BuildNavigation(context),
        HubTerminalAction.Profile => BuildProfile(context),
        HubTerminalAction.Pets => BuildPets(context),
        _ => new[] { new HubTerminalPage("ТЕРМИНАЛ", new[] { "Неизвестный протокол." }) },
    };

    private static IReadOnlyList<HubTerminalPage> BuildInfo(in HubTerminalContext context)
    {
        var rng = Random(context.WorldSeed, "info");
        string factA = InfoFacts[rng.NextInt(InfoFacts.Length)];
        string factB = InfoFacts[rng.NextInt(InfoFacts.Length)];
        HubTerminalDefinition? def = HubTerminalCatalog.Get("info_kiosk");
        string zone = def is null ? "A" : def.Zone == HubTerminalZone.Concourse ? "A" : "C";
        return new[]
        {
            new HubTerminalPage(
                "О СТАНЦИИ",
                new[]
                {
                    context.StationName,
                    "Система: " + context.SystemName,
                    "Сектор: " + zone + " · шлюз " + context.DockCode,
                    "Смен: " + (context.RunIndex + 1).ToString(CultureInfo.InvariantCulture),
                }),
            new HubTerminalPage(
                "ПРАВИЛА",
                new[]
                {
                    "Держите шлюз закрытым.",
                    "Не кормите дронов без допуска.",
                    "Контракты — у клерка или на доске.",
                    "Справка всегда доступна на этом киоске.",
                }),
            new HubTerminalPage(
                "СОВЕТЫ",
                new[]
                {
                    factA,
                    factB,
                    "Нажмите E у терминала, чтобы открыть панель.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildBank(in HubTerminalContext context)
    {
        var rng = Random(context.WorldSeed, "bank");
        float spread = 0.5f + (rng.NextFloat() * 1.6f);
        return new[]
        {
            new HubTerminalPage(
                "БАЛАНС",
                new[]
                {
                    "Кредиты: " + Credits(context.Credits),
                    "Смена: " + (context.RunIndex + 1).ToString(CultureInfo.InvariantCulture),
                    "Статус счёта: активен",
                }),
            new HubTerminalPage(
                "КУРСЫ",
                new[]
                {
                    "CRD → ARCH: 1 : 0.84",
                    "ARCH → CRD: 1 : 1.12",
                    "Спред станции: " + spread.ToString("0.0", CultureInfo.InvariantCulture) + "%",
                    "Курс фиксируется на время визита.",
                }),
            new HubTerminalPage(
                "ОПЕРАЦИИ",
                new[]
                {
                    "Обмен валют — в панели обмена.",
                    "Перевод на верфь — через кошелёк сессии.",
                    "Комиссия за снятие: 0 кр.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildMissionBoard(in HubTerminalContext context)
    {
        return new[]
        {
            new HubTerminalPage(
                "ВАКАНСИИ",
                new[]
                {
                    "Курьер · 1 смена",
                    "Разведчик · 2 смены",
                    "Снабженец · ночная",
                    "Смотритель питомника · 6 ч",
                }),
            new HubTerminalPage(
                "КОНТРАКТЫ",
                new[]
                {
                    "Доставка, разведка и снабжение.",
                    "Сроки и награды — на доске.",
                    "Просрочка закрывает смену.",
                    "Нажмите E, чтобы открыть доску.",
                }),
            new HubTerminalPage(
                "ПАМЯТКА",
                new[]
                {
                    "Смена: " + (context.RunIndex + 1).ToString(CultureInfo.InvariantCulture),
                    "Станция: " + context.StationName,
                    "Держите топливо выше 10%.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildFlightSchedule(in HubTerminalContext context)
    {
        int offset = Math.Abs((int)context.WorldSeed % 7);
        return new[]
        {
            new HubTerminalPage(
                "ПРИЛЁТ",
                new[]
                {
                    "12:05 · «Караван» · шлюз " + context.DockCode,
                    "12:40 · «Стриж» · шлюз 1",
                    "13:15 · «Мул» · шлюз 2",
                    "Время местное: " + Clock(context.TimeSeconds),
                }),
            new HubTerminalPage(
                "ОТПРАВЛЕНИЕ",
                new[]
                {
                    Clock(context.TimeSeconds + ((5 + offset) * 60.0)) + " · «Утренняя Звезда»",
                    Clock(context.TimeSeconds + ((22 + offset) * 60.0)) + " · «Игла»",
                    Clock(context.TimeSeconds + ((41 + offset) * 60.0)) + " · «Якорь»",
                    "Посадка за 10 минут до старта.",
                }),
            new HubTerminalPage(
                "СТАТУС",
                new[]
                {
                    "Шлюз " + context.DockCode + ": готов",
                    "Шлюз 1: техосмотр",
                    "Шлюз 2: свободен",
                    "Задержек по погоде нет: погоды нет.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildDiagnostics(in HubTerminalContext context)
    {
        var rng = Random(context.WorldSeed, "diag");
        int hull = 92 + rng.NextInt(8);
        int power = 88 + rng.NextInt(11);
        int life = 94 + rng.NextInt(6);
        int net = 90 + rng.NextInt(10);
        bool checkedNow = context.Variant > 0;
        return new[]
        {
            new HubTerminalPage(
                "ПОДСИСТЕМЫ",
                new[]
                {
                    "Корпус: " + hull.ToString(CultureInfo.InvariantCulture) + "%",
                    "Энергия: " + power.ToString(CultureInfo.InvariantCulture) + "%",
                    "Жизнеобеспечение: " + life.ToString(CultureInfo.InvariantCulture) + "%",
                    checkedNow ? "Проверка: выполнена" : "Проверка: ожидает E",
                }),
            new HubTerminalPage(
                "ТОПЛИВО",
                new[]
                {
                    "Бак: " + context.Fuel.ToString("0.0", CultureInfo.InvariantCulture)
                        + " / " + context.FuelCapacity.ToString("0.0", CultureInfo.InvariantCulture),
                    "Утечек не обнаружено.",
                    "Заправка — в кубрике экипажа.",
                }),
            new HubTerminalPage(
                "СЕТЬ",
                new[]
                {
                    "Галнет: " + net.ToString(CultureInfo.InvariantCulture) + "%",
                    "Реестр: синхронизирован",
                    "Очередь событий: 0",
                    "Журнал: без критических записей.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildMedia(in HubTerminalContext context)
    {
        var rng = Random(context.WorldSeed, "media");
        string a = GalnetHeads[rng.NextInt(GalnetHeads.Length)];
        string b = GalnetHeads[rng.NextInt(GalnetHeads.Length)];
        string c = GalnetHeads[rng.NextInt(GalnetHeads.Length)];
        return new[]
        {
            new HubTerminalPage(
                "ГАЛНЕТ",
                new[]
                {
                    "Станция: " + context.StationName,
                    "Система: " + context.SystemName,
                    "Обновлено: " + Clock(context.TimeSeconds),
                }),
            new HubTerminalPage(
                "ЛЕНТА",
                new[]
                {
                    a,
                    b,
                    c,
                }),
            new HubTerminalPage(
                "ЧИТАЛКА",
                new[]
                {
                    "Нажмите E у терминала Галнета.",
                    "Полная лента — в читалке СМИ.",
                    "Архив хранится на станции.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildVending(in HubTerminalContext context)
    {
        var pages = new List<HubTerminalPage>(VendingItems.Length);
        for (int i = 0; i < VendingItems.Length; i++)
        {
            int price = VendingPrice(context.WorldSeed, i);
            pages.Add(new HubTerminalPage(
                VendingItems[i],
                new[]
                {
                    VendingNotes[i],
                    "Цена: " + price.ToString(CultureInfo.InvariantCulture) + " кр",
                    "Баланс: " + Credits(context.Credits),
                    "E — купить · ↑/↓ — выбор",
                },
                price));
        }

        return pages;
    }

    private static IReadOnlyList<HubTerminalPage> BuildRegistry(in HubTerminalContext context)
    {
        var rng = Random(context.WorldSeed, "registry");
        string crewA = CrewNames[rng.NextInt(CrewNames.Length)];
        string crewB = CrewNames[rng.NextInt(CrewNames.Length)];
        string shipClass = RegistryClasses[rng.NextInt(RegistryClasses.Length)];
        return new[]
        {
            new HubTerminalPage(
                "КОРАБЛЬ",
                new[]
                {
                    "Название: " + ShipName(context),
                    "Класс: " + shipClass,
                    "Борт: DS-" + (100 + rng.NextInt(900)).ToString(CultureInfo.InvariantCulture),
                }),
            new HubTerminalPage(
                "ПРИПИСКА",
                new[]
                {
                    "Станция: " + context.StationName,
                    "Система: " + context.SystemName,
                    "Шлюз: " + context.DockCode,
                    "Статус: в доке",
                }),
            new HubTerminalPage(
                "ЭКИПАЖ",
                new[]
                {
                    "Пилот: " + Callsign(context),
                    "Штурман: " + crewA,
                    "Механик: " + crewB,
                    "Вакансий: 0",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildNavigation(in HubTerminalContext context)
    {
        return new[]
        {
            new HubTerminalPage(
                "ЗОНЫ",
                new[]
                {
                    "A · Зал ожидания",
                    "B · Контракты и храм",
                    "C · Шлюз " + context.DockCode,
                    "D · Буфет и кубрик",
                }),
            new HubTerminalPage(
                "МАРШРУТ",
                new[]
                {
                    "Вы здесь: зал ожидания",
                    "Шлюз: восточный коридор",
                    "До шлюза: ~38 шагов",
                    "Карта станции — клавиша M.",
                }),
            new HubTerminalPage(
                "ОРИЕНТИРЫ",
                new[]
                {
                    "Окно с планетой — север.",
                    "Стойка клерка — запад.",
                    "Буфет — юго-восток.",
                    "Кубрик — дальше на восток.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildProfile(in HubTerminalContext context)
    {
        var rng = Random(context.WorldSeed, "profile");
        string[] variants =
        {
            Callsign(context),
            "Пилот-" + (rng.NextInt(90) + 10).ToString(CultureInfo.InvariantCulture),
            "Сменщик-" + (context.RunIndex + 1).ToString(CultureInfo.InvariantCulture),
        };
        string callsign = variants[Math.Abs(context.Variant) % variants.Length];
        return new[]
        {
            new HubTerminalPage(
                "ПИЛОТ",
                new[]
                {
                    "Позывной: " + callsign,
                    "Смен: " + (context.RunIndex + 1).ToString(CultureInfo.InvariantCulture),
                    "Корабль: " + ShipName(context),
                    context.Variant > 0 ? "Позывной изменён." : "E — сменить позывной.",
                }),
            new HubTerminalPage(
                "КОДЫ",
                new[]
                {
                    "Код шкафчика: " + ((context.Variant + 3) % 10).ToString(CultureInfo.InvariantCulture)
                        + ((context.Variant + 7) % 10).ToString(CultureInfo.InvariantCulture) + "**",
                    "Код шлюза: " + context.DockCode + " · общий",
                    "Секретные коды — вводите вручную в чате.",
                }),
            new HubTerminalPage(
                "НАСТРОЙКИ",
                new[]
                {
                    "Подсказки [E]: включены",
                    "Крупный шрифт: по настройкам игры",
                    "Тема терминала: LowSpec",
                    "E — следующая настройка.",
                }),
        };
    }

    private static IReadOnlyList<HubTerminalPage> BuildPets(in HubTerminalContext context)
    {
        var rng = Random(context.WorldSeed, "pets");
        string name = PetNames[rng.NextInt(PetNames.Length)];
        string species = PetSpecies[rng.NextInt(PetSpecies.Length)];
        string second = PetNames[rng.NextInt(PetNames.Length)];
        return new[]
        {
            new HubTerminalPage(
                "ПИТОМНИК",
                new[]
                {
                    "Свободно мест: 2",
                    "Постояльцы: " + name + " (" + species + ")",
                    "На передержке: " + second,
                    "Запись: у смотрителя",
                }),
            new HubTerminalPage(
                "УХОД",
                new[]
                {
                    "Корм: 2 раза в смену",
                    "Прогулка: по коридору C",
                    "Чип регистрации: обязателен",
                    "Жалобы соседей: принимаются шёпотом",
                }),
            new HubTerminalPage(
                "ВАКАНСИИ",
                new[]
                {
                    "Смотритель питомника · 6 ч",
                    "Выгул по расписанию · 2 ч",
                    "Замена наполнителя · 1 ч",
                    "Оплата: кредиты + уважение",
                }),
        };
    }

    private static string Callsign(in HubTerminalContext context)
        => string.IsNullOrWhiteSpace(context.Callsign) ? "Пилот" : context.Callsign;

    private static string ShipName(in HubTerminalContext context)
        => string.IsNullOrWhiteSpace(context.ShipName) ? "Утренняя Звезда" : context.ShipName;

    private static string Credits(double credits)
    {
        double value = double.IsFinite(credits) ? Math.Max(0.0, credits) : 0.0;
        return value.ToString("0", CultureInfo.InvariantCulture) + " кр";
    }

    /// <summary>Игровое время в ЧЧ:ММ (без <see cref="DateTime"/>: только секунды от начала суток).</summary>
    /// <param name="seconds">Секунды игрового времени.</param>
    public static string Clock(double seconds)
    {
        double safe = double.IsFinite(seconds) ? Math.Max(0.0, seconds) : 0.0;
        long day = (long)Math.Floor(safe % DaySeconds);
        long hours = day / 3600;
        long minutes = (day % 3600) / 60;
        return hours.ToString("00", CultureInfo.InvariantCulture) + ":"
            + minutes.ToString("00", CultureInfo.InvariantCulture);
    }

    private static int VendingPrice(ulong seed, int index)
    {
        var rng = Random(seed, "vending:" + index.ToString(CultureInfo.InvariantCulture));
        return VendingPriceMin + rng.NextInt(VendingPriceMax - VendingPriceMin + 1);
    }

    private static DeterministicRandom Random(ulong seed, string tag)
        => new(SeedHelper.Combine(seed, StableStringHash.Compute64(tag)));
}