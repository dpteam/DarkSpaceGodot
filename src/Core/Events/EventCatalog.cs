using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Events;

/// <summary>
/// Каталог карт волны 1 «Чернильница»: 8 карт с лором Dark Space, категориями,
/// редкостью, окном реакции, кулдауном и безопасными последствиями-данными.
/// </summary>
/// <remarks>
/// Каталог неизменяем и не зависит от состояния мира. Тексты — русские, инвариантные к культуре;
/// идентификаторы стабильны и используются в сейве/логах/тестах.
/// </remarks>
public static class EventCatalog
{
    /// <summary>Идентификатор карты «Визит Инспектора».</summary>
    public const string InspectorId = "S11.inspector";

    /// <summary>Идентификатор карты «Топливная испарина».</summary>
    public const string FuelSweatId = "E04.fuel_sweat";

    /// <summary>Идентификатор карты «Груз поехал».</summary>
    public const string CargoShiftId = "E09.cargo_shift";

    /// <summary>Идентификатор карты «Бескровная пошлина».</summary>
    public const string BloodlessTollId = "S08.bloodless_toll";

    /// <summary>Идентификатор карты «Карантин в буфете».</summary>
    public const string BuffetQuarantineId = "S22.buffet_quarantine";

    /// <summary>Идентификатор карты «Метеоритная очередь».</summary>
    public const string MeteorQueueId = "E13.meteor_queue";

    /// <summary>Идентификатор карты «Забастовка грузчиков».</summary>
    public const string DockerStrikeId = "S03.docker_strike";

    /// <summary>Идентификатор карты «Тихий пассажир».</summary>
    public const string QuietPassengerId = "R15.quiet_passenger";

    /// <summary>Все карты каталога в стабильном порядке (порядок не влияет на перемешивание).</summary>
    public static IReadOnlyList<EventCardDef> All { get; } = BuildCards();

    private static readonly Dictionary<string, EventCardDef> ById = BuildIndex();

    /// <summary>Количество карт в каталоге.</summary>
    public static int Count => All.Count;

    /// <summary>Ищет карту по идентификатору; возвращает <see langword="null"/>, если карты нет.</summary>
    /// <param name="id">Идентификатор карты.</param>
    public static EventCardDef? FindById(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return ById.TryGetValue(id, out EventCardDef? card) ? card : null;
    }

    /// <summary>Возвращает карту по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор карты.</param>
    /// <exception cref="KeyNotFoundException">Если карта с таким идентификатором отсутствует.</exception>
    public static EventCardDef GetById(string id)
    {
        if (!ById.TryGetValue(id, out EventCardDef? card))
        {
            throw new KeyNotFoundException($"Карта события не найдена: {id}.");
        }

        return card;
    }

    /// <summary>Возвращает маску локации (для неопределённого значения — <see cref="EventLocationMask.None"/>).</summary>
    /// <param name="location">Локация контекста.</param>
    public static EventLocationMask ToMask(EventLocation location) => location switch
    {
        EventLocation.Dock => EventLocationMask.Dock,
        EventLocation.Flight => EventLocationMask.Flight,
        EventLocation.Planet => EventLocationMask.Planet,
        EventLocation.Station => EventLocationMask.Station,
        _ => EventLocationMask.None,
    };

    private static EventChoiceDef Choice(string id, string text, string outcomeText, params EventEffect[] effects)
    {
        var all = new EventEffect[effects.Length + 1];
        all[0] = EventEffect.Notice(outcomeText);
        Array.Copy(effects, 0, all, 1, effects.Length);
        return new EventChoiceDef(id, text, Array.AsReadOnly(all));
    }

    private static IReadOnlyList<EventCardDef> BuildCards()
    {
        EventCardDef[] cards =
        {
            new(
                InspectorId,
                "Визит Инспектора",
                EventCategory.Check,
                EventRarity.Uncommon,
                EventSeverity.Medium,
                EventLocationMask.Dock | EventLocationMask.Station,
                weight: 8,
                durationSeconds: 20,
                cooldownSeconds: 300,
                requiresCargo: false,
                telegraphText: "Таможенный катер просит причалить. Форма №3 уже составлена: вы в ней уже виноваты.",
                choices: new[]
                {
                    Choice(
                        "form",
                        "Заполнить форму №3",
                        "Бумаги приняты. Инспектор разочарован.",
                        EventEffect.Delay(15)),
                    Choice(
                        "bribe",
                        "Дать взятку",
                        "Взятка оформлена как добровольное пожертвование.",
                        EventEffect.Credits(-60)),
                    Choice(
                        "confess",
                        "Признаться во всём",
                        "Чистосердечное признание смягчает штраф. Ненамного.",
                        EventEffect.Credits(-35),
                        EventEffect.Delay(10)),
                },
                timeoutChoiceIndex: 0),
            new(
                FuelSweatId,
                "Топливная испарина",
                EventCategory.Breakdown,
                EventRarity.Common,
                EventSeverity.Light,
                EventLocationMask.Flight | EventLocationMask.Planet,
                weight: 10,
                durationSeconds: 15,
                cooldownSeconds: 120,
                requiresCargo: false,
                telegraphText: "Бак не пуст. Он просто активно голосует за возвращение. Расход +0.2 ед./с.",
                choices: new[]
                {
                    Choice(
                        "plug",
                        "Заткнуть течь герметиком",
                        "Течь заткнута. Герметик пахнет исповедью.",
                        EventEffect.Credits(-30),
                        EventEffect.Delay(10)),
                    Choice(
                        "throttle",
                        "Экономить тягу",
                        "Тяга снижена. Бак благодарит молчанием.",
                        EventEffect.Fuel(-5),
                        EventEffect.Delay(5)),
                    Choice(
                        "ignore",
                        "Лететь как есть",
                        "Малая исповедь логистики пройдена.",
                        EventEffect.Fuel(-9)),
                },
                timeoutChoiceIndex: 2),
            new(
                CargoShiftId,
                "Груз поехал",
                EventCategory.Breakdown,
                EventRarity.Common,
                EventSeverity.Light,
                EventLocationMask.Flight | EventLocationMask.Planet,
                weight: 10,
                durationSeconds: 15,
                cooldownSeconds: 120,
                requiresCargo: true,
                telegraphText: "ГРУЗ НЕ ЗАКРЕПЛЁН. Груз не летает — он падает с ускорением по вашему адресу.",
                choices: new[]
                {
                    Choice(
                        "secure",
                        "Закрепить стропами",
                        "Крепление по инструкции: вера и стропы. Стропы надёжнее.",
                        EventEffect.Delay(12)),
                    Choice(
                        "drop",
                        "Сбросить крайний контейнер",
                        "Крайний контейнер улетел. Не кантовать.",
                        EventEffect.CargoShift(2)),
                    Choice(
                        "brace",
                        "Подставить плечо",
                        "Плечо выдержало. Груз — тоже.",
                        EventEffect.Delay(6),
                        EventEffect.Fuel(-2)),
                },
                timeoutChoiceIndex: 1),
            new(
                BloodlessTollId,
                "Бескровная пошлина",
                EventCategory.Market,
                EventRarity.Uncommon,
                EventSeverity.Medium,
                EventLocationMask.Flight,
                weight: 8,
                durationSeconds: 15,
                cooldownSeconds: 240,
                requiresCargo: false,
                telegraphText: "Пиратский сборщик: мы не грабим, мы собираем пожертвования на инфраструктуру.",
                choices: new[]
                {
                    Choice(
                        "pay",
                        "Заплатить пошлину",
                        "Пошлина принята. Чек выписан на развитие пиратской инфраструктуры.",
                        EventEffect.Credits(-80)),
                    Choice(
                        "give_cargo",
                        "Отдать часть груза",
                        "Десятина грузом. Пираты довольны, Квартирмейстер — нет.",
                        EventEffect.CargoShift(2)),
                    Choice(
                        "call_patrol",
                        "Вызвать патруль",
                        "Патруль обещал прилететь. Когда-нибудь.",
                        EventEffect.Delay(20),
                        EventEffect.Fuel(-3)),
                },
                timeoutChoiceIndex: 2),
            new(
                BuffetQuarantineId,
                "Карантин в буфете",
                EventCategory.Station,
                EventRarity.Uncommon,
                EventSeverity.Light,
                EventLocationMask.Dock | EventLocationMask.Station,
                weight: 7,
                durationSeconds: 20,
                cooldownSeconds: 240,
                requiresCargo: false,
                telegraphText: "Диагноз: греховная эпидемия. Лечение: не читать Мануалы. Профилактика: тоже.",
                choices: new[]
                {
                    Choice(
                        "express_test",
                        "Пройти экспресс-тест",
                        "Штемпель «Чистый борт» получен. Буфет открыт.",
                        EventEffect.Credits(-45)),
                    Choice(
                        "queue",
                        "Встать в очередь",
                        "Очередь двигалась медленно, но с достоинством.",
                        EventEffect.Delay(30)),
                    Choice(
                        "break_quarantine",
                        "Нарушить карантин",
                        "Штраф выписан. Совесть приложена бесплатно.",
                        EventEffect.Credits(-110)),
                },
                timeoutChoiceIndex: 1),
            new(
                MeteorQueueId,
                "Метеоритная очередь",
                EventCategory.Weather,
                EventRarity.Rare,
                EventSeverity.Heavy,
                EventLocationMask.Flight | EventLocationMask.Planet,
                weight: 6,
                durationSeconds: 18,
                cooldownSeconds: 300,
                requiresCargo: false,
                telegraphText: "РОЙ МИКРОМЕТЕОРИТОВ: 12 с. Это не дождь — это точечная проверка обшивки.",
                choices: new[]
                {
                    Choice(
                        "evade",
                        "Уйти маневром",
                        "Курс изменён. Обшивка цела, топливо — не совсем.",
                        EventEffect.Fuel(-4)),
                    Choice(
                        "wait",
                        "Переждать за планетой",
                        "Тень планеты приняла вас. На этот раз.",
                        EventEffect.Delay(15)),
                    Choice(
                        "hold",
                        "Держать курс",
                        "Пара вмятин и один сдвинутый ящик. Металл — свидетель.",
                        EventEffect.CargoShift(1),
                        EventEffect.Fuel(-2),
                        EventEffect.Delay(5)),
                },
                timeoutChoiceIndex: 1),
            new(
                DockerStrikeId,
                "Забастовка грузчиков",
                EventCategory.Station,
                EventRarity.Common,
                EventSeverity.Light,
                EventLocationMask.Dock | EventLocationMask.Station,
                weight: 9,
                durationSeconds: 20,
                cooldownSeconds: 180,
                requiresCargo: false,
                telegraphText: "Доки стоят. Грузы, впрочем, тоже. Плакат: «РУКИ ПРОЧЬ ОТ НАШИХ ГРЕХОВ».",
                choices: new[]
                {
                    Choice(
                        "support",
                        "Поддержать пикет",
                        "Пикет запомнил вашу солидарность. Груз подождёт.",
                        EventEffect.Delay(20)),
                    Choice(
                        "cross",
                        "Перейти линию",
                        "Штраф профсоюза выписан на месте.",
                        EventEffect.Credits(-40)),
                    Choice(
                        "hire_scab",
                        "Нанять штрейкбрехера",
                        "Груз погружен. Совесть — за отдельную плату.",
                        EventEffect.Credits(-30),
                        EventEffect.Delay(5)),
                },
                timeoutChoiceIndex: 0),
            new(
                QuietPassengerId,
                "Тихий пассажир",
                EventCategory.Station,
                EventRarity.Rare,
                EventSeverity.Light,
                EventLocationMask.Dock | EventLocationMask.Flight,
                weight: 5,
                durationSeconds: 25,
                cooldownSeconds: 360,
                requiresCargo: false,
                telegraphText: "В грузовом отсеке кто-то дышит. Дыхание вежливое, но с прейскурантом.",
                choices: new[]
                {
                    Choice(
                        "deliver",
                        "Подвезти тихо",
                        "Пассажир оплатил молчанием и чаевыми.",
                        EventEffect.Credits(60),
                        EventEffect.Delay(10)),
                    Choice(
                        "handover",
                        "Сдать охране",
                        "Охрана признательна. Пассажир — нет.",
                        EventEffect.Credits(20)),
                    Choice(
                        "drop",
                        "Высадить в шлюз",
                        "Пассажир ушёл в темноту. Дыхание осталось.",
                        EventEffect.Delay(5)),
                },
                timeoutChoiceIndex: 2),
        };

        return Array.AsReadOnly(cards);
    }

    private static Dictionary<string, EventCardDef> BuildIndex()
    {
        var index = new Dictionary<string, EventCardDef>(StringComparer.Ordinal);
        for (int i = 0; i < All.Count; i++)
        {
            EventCardDef card = All[i];
            index.Add(card.Id, card);
        }

        return index;
    }
}
