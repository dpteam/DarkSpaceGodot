using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Naming;

/// <summary>
/// Lore-словари и шаблоны названий построек, мегаструктур, кораблей и ориентиров.
/// </summary>
/// <remarks>
/// <para>
/// Все существительные хранятся в именительном падеже вместе с родом, прилагательные — во всех
/// четырёх формах, поэтому шаблон с прилагательным всегда согласует слово с головным
/// существительным. Обороты в родительном падеже и посвящения заранее поставлены в нужную форму
/// и не требуют согласования с головой.
/// </para>
/// <para>
/// Каталог детерминирован: порядок записей фиксирован и входит в контентную версию. Случайность
/// приходит только из сидов <see cref="StructureNamingSeeds"/>.
/// </para>
/// </remarks>
public static class StructureNameCatalog
{
    /// <summary>Версия словарей и шаблонов (увеличивается при изменении состава или порядка слов).</summary>
    public const int ContentVersion = 1;

    private const int MinNumber = 2;
    private const int MaxNumber = 999;

    private static readonly StructureNamePattern[] AllowedPatterns =
    {
        StructureNamePattern.AdjectiveKind,
        StructureNamePattern.KindOfGenitive,
        StructureNamePattern.KindQuotedAlias,
        StructureNamePattern.KindNumber,
        StructureNamePattern.KindDedication,
        StructureNamePattern.AdjectiveKindQuotedAlias,
    };

    private static readonly StructureNamePatternInfo[] PatternInfos =
    {
        new(
            StructureNamePattern.AdjectiveKind,
            "{adj} {noun}",
            "Прилагательное + существительное",
            "Прилагательное согласуется с родом головного существительного."),
        new(
            StructureNamePattern.KindOfGenitive,
            "{noun} {genitive}",
            "Существительное + родительный падеж",
            "Зависимый оборот стоит в родительном падеже и не согласуется с головой."),
        new(
            StructureNamePattern.KindQuotedAlias,
            "{noun} «{alias}»",
            "Существительное + прозвище",
            "Прозвище в кавычках неизменяемо и подходит к любому роду."),
        new(
            StructureNamePattern.KindNumber,
            "{noun} №{number}",
            "Существительное + номер",
            "Номер оформляется знаком № и пишется инвариантными цифрами."),
        new(
            StructureNamePattern.KindDedication,
            "{noun} имени {dedication}",
            "Существительное + посвящение",
            "После слова «имени» посвящение ставится в родительный падеж."),
        new(
            StructureNamePattern.AdjectiveKindQuotedAlias,
            "{adj} {noun} «{alias}»",
            "Прилагательное + существительное + прозвище",
            "Прилагательное согласуется с существительным, прозвище не изменяется."),
    };

    private static readonly NameAdjective[] AdjectiveBank =
    {
        new("Ржавый", "Ржавая", "Ржавое", "Ржавые"),
        new("Проклятый", "Проклятая", "Проклятое", "Проклятые"),
        new("Забытый", "Забытая", "Забытое", "Забытые"),
        new("Древний", "Древняя", "Древнее", "Древние"),
        new("Последний", "Последняя", "Последнее", "Последние"),
        new("Первый", "Первая", "Первое", "Первые"),
        new("Временный", "Временная", "Временное", "Временные"),
        new("Вечный", "Вечная", "Вечное", "Вечные"),
        new("Аварийный", "Аварийная", "Аварийное", "Аварийные"),
        new("Убыточный", "Убыточная", "Убыточное", "Убыточные"),
        new("Прибыльный", "Прибыльная", "Прибыльное", "Прибыльные"),
        new("Бумажный", "Бумажная", "Бумажное", "Бумажные"),
        new("Налоговый", "Налоговая", "Налоговое", "Налоговые"),
        new("Священный", "Священная", "Священное", "Священные"),
        new("Дешёвый", "Дешёвая", "Дешёвое", "Дешёвые"),
        new("Элитный", "Элитная", "Элитное", "Элитные"),
        new("Народный", "Народная", "Народное", "Народные"),
        new("Галактический", "Галактическая", "Галактическое", "Галактические"),
        new("Имперский", "Имперская", "Имперское", "Имперские"),
        new("Муниципальный", "Муниципальная", "Муниципальное", "Муниципальные"),
        new("Засекреченный", "Засекреченная", "Засекреченное", "Засекреченные"),
        new("Заброшенный", "Заброшенная", "Заброшенное", "Заброшенные"),
        new("Просроченный", "Просроченная", "Просроченное", "Просроченные"),
        new("Оптимистичный", "Оптимистичная", "Оптимистичное", "Оптимистичные"),
        new("Сомнительный", "Сомнительная", "Сомнительное", "Сомнительные"),
        new("Тихий", "Тихая", "Тихое", "Тихие"),
        new("Громкий", "Громкая", "Громкое", "Громкие"),
        new("Голодный", "Голодная", "Голодное", "Голодные"),
        new("Усталый", "Усталая", "Усталое", "Усталые"),
        new("Весёлый", "Весёлая", "Весёлое", "Весёлые"),
        new("Святой", "Святая", "Святое", "Святые"),
        new("Тёмный", "Тёмная", "Тёмное", "Тёмные"),
        new("Золотой", "Золотая", "Золотое", "Золотые"),
        new("Космический", "Космическая", "Космическое", "Космические"),
        new("Пиратский", "Пиратская", "Пиратское", "Пиратские"),
        new("Официальный", "Официальная", "Официальное", "Официальные"),
        new("Нелегальный", "Нелегальная", "Нелегальное", "Нелегальные"),
        new("Типовой", "Типовая", "Типовое", "Типовые"),
        new("Капитальный", "Капитальная", "Капитальное", "Капитальные"),
        new("Новый", "Новая", "Новое", "Новые"),
        new("Старый", "Старая", "Старое", "Старые"),
        new("Запасной", "Запасная", "Запасное", "Запасные"),
        new("Секретный", "Секретная", "Секретное", "Секретные"),
        new("Бесплатный", "Бесплатная", "Бесплатное", "Бесплатные"),
        new("Платный", "Платная", "Платное", "Платные"),
        new("Загадочный", "Загадочная", "Загадочное", "Загадочные"),
    };

    private static readonly string[] GenitiveBank =
    {
        "Забвения",
        "Заброшенных Надежд",
        "Последнего Шанса",
        "Тихой Паники",
        "Вечного Ремонта",
        "Налоговой Службы",
        "Налоговой Инспекции",
        "Дешёвой Рабочей Силы",
        "Просроченной Доставки",
        "Утраченной Прибыли",
        "Святого Дефицита",
        "Космического Мусора",
        "Бесконечной Очереди",
        "Мелкого Шрифта",
        "Гарантийного Талона",
        "Второй Смены",
        "Третьей Попытки",
        "Ночного Пропускника",
        "Обеденного Перерыва",
        "Планового Убытка",
        "Великой Скидки",
        "Общего Обеда",
        "Соседнего Участка",
        "Старых Долгов",
        "Первого Аванса",
        "Вечной Смены",
        "Комитета Снабжения",
        "Министерства Складов",
        "Лишнего Этажа",
        "Бумажного Архива",
        "Запасного Выхода",
        "Тихого Утра",
        "Последней Смены",
        "Космической Свалки",
    };

    private static readonly string[] AliasBank =
    {
        "Почти",
        "Наверное",
        "Ещё Стоит",
        "Не Трогать",
        "Почти Даром",
        "Не Сдаётся",
        "Работает",
        "Как-То Так",
        "Временно",
        "Капитально",
        "Осторожно",
        "Скидка",
        "Надежда",
        "Ошибка",
        "Претензия",
        "Рассрочка",
        "Гарантия",
        "Почти Рай",
        "Без Возврата",
        "Тише Едешь",
        "Согласовано",
        "Просрочено",
        "Почти Готово",
        "Мечта",
        "Шедевр",
        "Ошибка Сметы",
        "Не Заметят",
        "Почти Вечно",
    };

    private static readonly string[] DedicationBank =
    {
        "Себя",
        "Соседа",
        "Шефа",
        "Смены",
        "Отдела",
        "Инженера",
        "Уборщика",
        "Дефицита",
        "Стажёра",
        "Никого",
        "Налогов",
        "Кого-То",
        "Первого",
        "Второго",
    };

    private static readonly Dictionary<StructureKind, NameNoun[]> NounsByKind = CreateNouns();

    /// <summary>Описания всех шаблонов в порядке объявления.</summary>
    public static IReadOnlyList<StructureNamePatternInfo> Patterns => PatternInfos;

    /// <summary>Все прилагательные каталога с формами согласования.</summary>
    public static IReadOnlyList<NameAdjective> Adjectives => AdjectiveBank;

    /// <summary>Обороты в родительном падеже для шаблона «существительное + родительный падеж».</summary>
    public static IReadOnlyList<string> GenitivePhrases => GenitiveBank;

    /// <summary>Прозвища в кавычках (без самих кавычек).</summary>
    public static IReadOnlyList<string> Aliases => AliasBank;

    /// <summary>Посвящения в родительном падеже для шаблона «имени …».</summary>
    public static IReadOnlyList<string> Dedications => DedicationBank;

    /// <summary>Возвращает шаблоны, доступные для указанного вида постройки.</summary>
    /// <param name="kind">Вид постройки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    public static IReadOnlyList<StructureNamePattern> GetPatterns(StructureKind kind)
    {
        EnsureKind(kind);
        return AllowedPatterns;
    }

    /// <summary>Возвращает головные существительные вида с их грамматическим родом.</summary>
    /// <param name="kind">Вид постройки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если вид неизвестен.</exception>
    public static IReadOnlyList<NameNoun> GetNouns(StructureKind kind)
    {
        EnsureKind(kind);
        return NounsByKind[kind];
    }

    /// <summary>Возвращает описание шаблона по его идентификатору.</summary>
    /// <param name="pattern">Шаблон названия.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если шаблон неизвестен.</exception>
    public static StructureNamePatternInfo PatternInfo(StructureNamePattern pattern)
    {
        for (int i = 0; i < PatternInfos.Length; i++)
        {
            if (PatternInfos[i].Pattern == pattern)
            {
                return PatternInfos[i];
            }
        }

        throw new ArgumentOutOfRangeException(nameof(pattern), pattern, "Неизвестный шаблон названия.");
    }

    internal static NameNoun[] Nouns(StructureKind kind) => NounsByKind[kind];

    internal static int MinObjectNumber => MinNumber;

    internal static int MaxObjectNumber => MaxNumber;

    private static void EnsureKind(StructureKind kind)
    {
        if (!NounsByKind.ContainsKey(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный вид постройки.");
        }
    }

    private static Dictionary<StructureKind, NameNoun[]> CreateNouns()
    {
        var map = new Dictionary<StructureKind, NameNoun[]>
        {
            [StructureKind.Building] = new[]
            {
                new NameNoun("Дом", GrammaticalGender.Masculine),
                new NameNoun("Коробка", GrammaticalGender.Feminine),
                new NameNoun("Барак", GrammaticalGender.Masculine),
                new NameNoun("Терем", GrammaticalGender.Masculine),
                new NameNoun("Сарай", GrammaticalGender.Masculine),
                new NameNoun("Пристройка", GrammaticalGender.Feminine),
                new NameNoun("Высотка", GrammaticalGender.Feminine),
                new NameNoun("Новостройка", GrammaticalGender.Feminine),
            },
            [StructureKind.Megastructure] = new[]
            {
                new NameNoun("Мегаструктура", GrammaticalGender.Feminine),
                new NameNoun("Пирамида", GrammaticalGender.Feminine),
                new NameNoun("Кольцо", GrammaticalGender.Neuter),
                new NameNoun("Сфера", GrammaticalGender.Feminine),
                new NameNoun("Диск", GrammaticalGender.Masculine),
                new NameNoun("Купол", GrammaticalGender.Masculine),
                new NameNoun("Обелиск", GrammaticalGender.Masculine),
                new NameNoun("Цитадель", GrammaticalGender.Feminine),
            },
            [StructureKind.Farm] = new[]
            {
                new NameNoun("Ферма", GrammaticalGender.Feminine),
                new NameNoun("Грядка", GrammaticalGender.Feminine),
                new NameNoun("Теплица", GrammaticalGender.Feminine),
                new NameNoun("Пашня", GrammaticalGender.Feminine),
                new NameNoun("Амбар", GrammaticalGender.Masculine),
                new NameNoun("Плантация", GrammaticalGender.Feminine),
                new NameNoun("Инкубатор", GrammaticalGender.Masculine),
                new NameNoun("Оранжерея", GrammaticalGender.Feminine),
            },
            [StructureKind.Mine] = new[]
            {
                new NameNoun("Шахта", GrammaticalGender.Feminine),
                new NameNoun("Копи", GrammaticalGender.Plural),
                new NameNoun("Выработка", GrammaticalGender.Feminine),
                new NameNoun("Рудник", GrammaticalGender.Masculine),
                new NameNoun("Карьер", GrammaticalGender.Masculine),
                new NameNoun("Штольня", GrammaticalGender.Feminine),
                new NameNoun("Скважина", GrammaticalGender.Feminine),
                new NameNoun("Прииск", GrammaticalGender.Masculine),
            },
            [StructureKind.Habitat] = new[]
            {
                new NameNoun("Купол", GrammaticalGender.Masculine),
                new NameNoun("Поселение", GrammaticalGender.Neuter),
                new NameNoun("Улей", GrammaticalGender.Masculine),
                new NameNoun("Квартал", GrammaticalGender.Masculine),
                new NameNoun("Общежитие", GrammaticalGender.Neuter),
                new NameNoun("Колония", GrammaticalGender.Feminine),
                new NameNoun("Слобода", GrammaticalGender.Feminine),
                new NameNoun("Капсула", GrammaticalGender.Feminine),
            },
            [StructureKind.Factory] = new[]
            {
                new NameNoun("Завод", GrammaticalGender.Masculine),
                new NameNoun("Цех", GrammaticalGender.Masculine),
                new NameNoun("Комбинат", GrammaticalGender.Masculine),
                new NameNoun("Мануфактура", GrammaticalGender.Feminine),
                new NameNoun("Фабрика", GrammaticalGender.Feminine),
                new NameNoun("Верфь", GrammaticalGender.Feminine),
                new NameNoun("Конвейер", GrammaticalGender.Masculine),
                new NameNoun("Мастерская", GrammaticalGender.Feminine),
            },
            [StructureKind.Temple] = new[]
            {
                new NameNoun("Храм", GrammaticalGender.Masculine),
                new NameNoun("Собор", GrammaticalGender.Masculine),
                new NameNoun("Святилище", GrammaticalGender.Neuter),
                new NameNoun("Часовня", GrammaticalGender.Feminine),
                new NameNoun("Монастырь", GrammaticalGender.Masculine),
                new NameNoun("Алтарь", GrammaticalGender.Masculine),
                new NameNoun("Обитель", GrammaticalGender.Feminine),
                new NameNoun("Капище", GrammaticalGender.Neuter),
            },
            [StructureKind.Station] = new[]
            {
                new NameNoun("Станция", GrammaticalGender.Feminine),
                new NameNoun("Причал", GrammaticalGender.Masculine),
                new NameNoun("Орбита", GrammaticalGender.Feminine),
                new NameNoun("Док", GrammaticalGender.Masculine),
                new NameNoun("Терминал", GrammaticalGender.Masculine),
                new NameNoun("База", GrammaticalGender.Feminine),
                new NameNoun("Аванпост", GrammaticalGender.Masculine),
                new NameNoun("Шлюз", GrammaticalGender.Masculine),
            },
            [StructureKind.Bridge] = new[]
            {
                new NameNoun("Мост", GrammaticalGender.Masculine),
                new NameNoun("Переход", GrammaticalGender.Masculine),
                new NameNoun("Эстакада", GrammaticalGender.Feminine),
                new NameNoun("Виадук", GrammaticalGender.Masculine),
                new NameNoun("Трап", GrammaticalGender.Masculine),
                new NameNoun("Понтон", GrammaticalGender.Masculine),
                new NameNoun("Переправа", GrammaticalGender.Feminine),
                new NameNoun("Тоннель", GrammaticalGender.Masculine),
            },
            [StructureKind.Ruin] = new[]
            {
                new NameNoun("Руины", GrammaticalGender.Plural),
                new NameNoun("Развалины", GrammaticalGender.Plural),
                new NameNoun("Обломки", GrammaticalGender.Plural),
                new NameNoun("Остов", GrammaticalGender.Masculine),
                new NameNoun("Остатки", GrammaticalGender.Plural),
                new NameNoun("Пепелище", GrammaticalGender.Neuter),
                new NameNoun("Пустошь", GrammaticalGender.Feminine),
            },
            [StructureKind.Tower] = new[]
            {
                new NameNoun("Башня", GrammaticalGender.Feminine),
                new NameNoun("Шпиль", GrammaticalGender.Masculine),
                new NameNoun("Маяк", GrammaticalGender.Masculine),
                new NameNoun("Столп", GrammaticalGender.Masculine),
                new NameNoun("Вышка", GrammaticalGender.Feminine),
                new NameNoun("Колокольня", GrammaticalGender.Feminine),
                new NameNoun("Пилон", GrammaticalGender.Masculine),
                new NameNoun("Остриё", GrammaticalGender.Neuter),
            },
            [StructureKind.Ship] = new[]
            {
                new NameNoun("Корабль", GrammaticalGender.Masculine),
                new NameNoun("Борт", GrammaticalGender.Masculine),
                new NameNoun("Шаттл", GrammaticalGender.Masculine),
                new NameNoun("Ковчег", GrammaticalGender.Masculine),
                new NameNoun("Баркас", GrammaticalGender.Masculine),
                new NameNoun("Линкор", GrammaticalGender.Masculine),
                new NameNoun("Танкер", GrammaticalGender.Masculine),
                new NameNoun("Буксир", GrammaticalGender.Masculine),
                new NameNoun("Фрегат", GrammaticalGender.Masculine),
                new NameNoun("Транспорт", GrammaticalGender.Masculine),
            },
            [StructureKind.Landmark] = new[]
            {
                new NameNoun("Ориентир", GrammaticalGender.Masculine),
                new NameNoun("Памятник", GrammaticalGender.Masculine),
                new NameNoun("Обелиск", GrammaticalGender.Masculine),
                new NameNoun("Столп", GrammaticalGender.Masculine),
                new NameNoun("Монумент", GrammaticalGender.Masculine),
                new NameNoun("Статуя", GrammaticalGender.Feminine),
                new NameNoun("Стела", GrammaticalGender.Feminine),
                new NameNoun("Указатель", GrammaticalGender.Masculine),
            },
        };

        return map;
    }
}
