using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Alchemy;

/// <summary>
/// Каталог двенадцати первоэлементов и детерминированная таблица их сочетаний.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — статические readonly-данные: он не зависит от сида и одинаков для клиента и сервера.
/// Все записи упорядочены по значению <see cref="AlchemyElement"/>, поиск по строковому id —
/// точное сравнение <see cref="StringComparison.Ordinal"/>.
/// </para>
/// <para>
/// Таблица сочетаний покрывает все неупорядоченные пары, включая пары одинаковых стихий
/// (12·13/2 = 78 записей). Часть пар задана вручную (курируемая «классика»), остальные выводятся
/// детерминированно из SplitMix64-перемешивания индексов пары, поэтому таблица полная, стабильная
/// и не требует ручного заполнения при добавлении новых связей.
/// </para>
/// </remarks>
public static class ElementCatalog
{
    /// <summary>Количество первоэлементов в каталоге.</summary>
    public const int ElementCount = 12;

    private static readonly ElementDef[] Definitions =
    [
        new ElementDef
        {
            Element = AlchemyElement.Air,
            Id = "air",
            DisplayName = "Воздух",
            Symbol = "В",
            TemperatureK = 293.15,
            DensityKgPerM3 = 1.225,
            Energy01 = 0.30,
            Purity01 = 0.80,
            Tags = ElementTag.Volatile | ElementTag.Celestial,
            HexColor = "#BFE8FF",
            Description = "Лёгкая стихия ветра и разрежения: уносит пыль, мысли и плохие решения.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Earth,
            Id = "earth",
            DisplayName = "Земля",
            Symbol = "З",
            TemperatureK = 288.0,
            DensityKgPerM3 = 2_500.0,
            Energy01 = 0.20,
            Purity01 = 0.70,
            Tags = ElementTag.Stable | ElementTag.Chthonic,
            HexColor = "#8B6A45",
            Description = "Порода и руда: медленная, тяжёлая и предельно честная стихия.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Fire,
            Id = "fire",
            DisplayName = "Огонь",
            Symbol = "О",
            TemperatureK = 1_200.0,
            DensityKgPerM3 = 0.3,
            Energy01 = 0.95,
            Purity01 = 0.60,
            Tags = ElementTag.Volatile | ElementTag.Radiant,
            HexColor = "#FF5A1F",
            Description = "Жар и превращение: единственная стихия, которая не спрашивает разрешения.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Water,
            Id = "water",
            DisplayName = "Вода",
            Symbol = "Вд",
            TemperatureK = 283.0,
            DensityKgPerM3 = 1_000.0,
            Energy01 = 0.35,
            Purity01 = 0.85,
            Tags = ElementTag.Stable,
            HexColor = "#3FA9F5",
            Description = "Растворитель и переносчик: вода помнит всё, что в ней побывало.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Aether,
            Id = "aether",
            DisplayName = "Эфир",
            Symbol = "Э",
            TemperatureK = 150.0,
            DensityKgPerM3 = 0.01,
            Energy01 = 0.85,
            Purity01 = 0.90,
            Tags = ElementTag.Volatile | ElementTag.Celestial | ElementTag.Sacred,
            HexColor = "#C9A0FF",
            Description = "Тонкая материя между стихиями: связующее, которого никто не видел, но все используют.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Metal,
            Id = "metal",
            DisplayName = "Металл",
            Symbol = "М",
            TemperatureK = 1_400.0,
            DensityKgPerM3 = 7_800.0,
            Energy01 = 0.50,
            Purity01 = 0.75,
            Tags = ElementTag.Stable | ElementTag.Conductive,
            HexColor = "#B8C2CC",
            Description = "Ковкая проводимость: принимает форму, но не принимает вину.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Wood,
            Id = "wood",
            DisplayName = "Дерево",
            Symbol = "Д",
            TemperatureK = 300.0,
            DensityKgPerM3 = 700.0,
            Energy01 = 0.40,
            Purity01 = 0.65,
            Tags = ElementTag.Animate | ElementTag.Stable,
            HexColor = "#5FA34A",
            Description = "Рост и волокно: живая стихия, которая продолжает расти даже в трюме.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Ice,
            Id = "ice",
            DisplayName = "Лёд",
            Symbol = "Л",
            TemperatureK = 240.0,
            DensityKgPerM3 = 917.0,
            Energy01 = 0.25,
            Purity01 = 0.80,
            Tags = ElementTag.Stable | ElementTag.Celestial,
            HexColor = "#9FE8FF",
            Description = "Кристаллический холод: сохраняет образцы, обещания и улики.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Light,
            Id = "light",
            DisplayName = "Свет",
            Symbol = "С",
            TemperatureK = 5_800.0,
            DensityKgPerM3 = 0.001,
            Energy01 = 1.0,
            Purity01 = 0.95,
            Tags = ElementTag.Radiant | ElementTag.Celestial | ElementTag.Sacred,
            HexColor = "#FFF3B0",
            Description = "Излучение и ясность: освещает путь ровно настолько, чтобы стало видно проблему.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Void,
            Id = "void",
            DisplayName = "Пустота",
            Symbol = "П",
            TemperatureK = 2.7,
            DensityKgPerM3 = 0.0001,
            Energy01 = 0.98,
            Purity01 = 0.50,
            Tags = ElementTag.Chthonic | ElementTag.Temporal,
            HexColor = "#3B1F5C",
            Description = "Поглощение и распад: стихия, у которой всегда есть место для ещё одной вещи.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Time,
            Id = "time",
            DisplayName = "Время",
            Symbol = "Т",
            TemperatureK = 1.0,
            DensityKgPerM3 = 0.0001,
            Energy01 = 0.90,
            Purity01 = 0.40,
            Tags = ElementTag.Temporal | ElementTag.Sacred,
            HexColor = "#E0C060",
            Description = "Длительность и эхо: самая дорогая стихия, потому что её нельзя добыть дважды.",
        },
        new ElementDef
        {
            Element = AlchemyElement.Lightning,
            Id = "lightning",
            DisplayName = "Молния",
            Symbol = "Г",
            TemperatureK = 9_000.0,
            DensityKgPerM3 = 0.01,
            Energy01 = 0.92,
            Purity01 = 0.55,
            Tags = ElementTag.Volatile | ElementTag.Conductive | ElementTag.Radiant,
            HexColor = "#9C7BFF",
            Description = "Разряд и мгновенный переход: энергия, которая не умеет ждать.",
        },
    ];

    private static readonly (AlchemyElement First, AlchemyElement Second, AlchemyElement Result, double Affinity, string Note)[] Curated =
    [
        (AlchemyElement.Air, AlchemyElement.Fire, AlchemyElement.Lightning, 0.82, "Искра в сухом воздухе."),
        (AlchemyElement.Air, AlchemyElement.Water, AlchemyElement.Ice, 0.74, "Конденсат, который решил не капать."),
        (AlchemyElement.Air, AlchemyElement.Earth, AlchemyElement.Aether, 0.58, "Пыль, поднятая до тонкой материи."),
        (AlchemyElement.Air, AlchemyElement.Aether, AlchemyElement.Light, 0.78, "Разрежение, доведённое до сияния."),
        (AlchemyElement.Air, AlchemyElement.Metal, AlchemyElement.Lightning, 0.70, "Ветер поёт на проводах."),
        (AlchemyElement.Air, AlchemyElement.Wood, AlchemyElement.Aether, 0.55, "Шелест листвы, ставший эхом."),
        (AlchemyElement.Air, AlchemyElement.Air, AlchemyElement.Aether, 0.66, "Два раза разрежённый воздух уже почти эфир."),
        (AlchemyElement.Earth, AlchemyElement.Fire, AlchemyElement.Metal, 0.85, "Руда, которую уговорили стать металлом."),
        (AlchemyElement.Earth, AlchemyElement.Water, AlchemyElement.Wood, 0.80, "Ил, из которого растёт что-то зелёное."),
        (AlchemyElement.Earth, AlchemyElement.Ice, AlchemyElement.Water, 0.65, "Оттаявшая память породы."),
        (AlchemyElement.Earth, AlchemyElement.Aether, AlchemyElement.Light, 0.62, "Кристалл, поймавший тонкий свет."),
        (AlchemyElement.Earth, AlchemyElement.Time, AlchemyElement.Metal, 0.52, "Ископаемое время сжалось в руду."),
        (AlchemyElement.Earth, AlchemyElement.Earth, AlchemyElement.Metal, 0.60, "Порода под давлением становится рудой."),
        (AlchemyElement.Fire, AlchemyElement.Water, AlchemyElement.Aether, 0.70, "Пар, ушедший за пределы вещества."),
        (AlchemyElement.Fire, AlchemyElement.Metal, AlchemyElement.Light, 0.72, "Раскалённый металл добавил себе сияния."),
        (AlchemyElement.Fire, AlchemyElement.Wood, AlchemyElement.Earth, 0.80, "Остаётся пепел — всегда пепел."),
        (AlchemyElement.Fire, AlchemyElement.Ice, AlchemyElement.Water, 0.78, "Лёд сдался, но остыл не сразу."),
        (AlchemyElement.Fire, AlchemyElement.Void, AlchemyElement.Time, 0.45, "Огонь, горевший дольше, чем было топлива."),
        (AlchemyElement.Fire, AlchemyElement.Fire, AlchemyElement.Light, 0.90, "Пламя, сложенное с пламенем, становится светом."),
        (AlchemyElement.Water, AlchemyElement.Light, AlchemyElement.Aether, 0.70, "Блик на воде стал тонкой материей."),
        (AlchemyElement.Water, AlchemyElement.Lightning, AlchemyElement.Air, 0.68, "Разряд разложил воду на воздух и счёт за ремонт."),
        (AlchemyElement.Water, AlchemyElement.Wood, AlchemyElement.Wood, 0.72, "Вода и волокно сгущаются в живую древесину."),
        (AlchemyElement.Water, AlchemyElement.Water, AlchemyElement.Ice, 0.65, "Стоячая вода выбирает кристалл."),
        (AlchemyElement.Aether, AlchemyElement.Aether, AlchemyElement.Light, 0.72, "Эфир, замкнутый сам на себя, светится."),
        (AlchemyElement.Metal, AlchemyElement.Lightning, AlchemyElement.Light, 0.74, "Проводник, доведённый до свечения."),
        (AlchemyElement.Metal, AlchemyElement.Metal, AlchemyElement.Earth, 0.55, "Усталость металла напоминает породу."),
        (AlchemyElement.Wood, AlchemyElement.Lightning, AlchemyElement.Fire, 0.80, "Молния в сухом стволе не оставляет вариантов."),
        (AlchemyElement.Ice, AlchemyElement.Ice, AlchemyElement.Ice, 0.62, "Сгущение холода: ледниковый монолит."),
        (AlchemyElement.Light, AlchemyElement.Void, AlchemyElement.Time, 0.40, "Свет, упавший в пустоту, возвращается эхом."),
        (AlchemyElement.Light, AlchemyElement.Light, AlchemyElement.Time, 0.58, "Два источника света дают тень, а тень — длительность."),
        (AlchemyElement.Void, AlchemyElement.Void, AlchemyElement.Time, 0.35, "Пустота, повторённая дважды, начинает длиться."),
        (AlchemyElement.Time, AlchemyElement.Metal, AlchemyElement.Earth, 0.50, "Металл, уставший от времени, окаменел."),
        (AlchemyElement.Time, AlchemyElement.Time, AlchemyElement.Void, 0.35, "Время, сложенное с временем, съедает само себя."),
    ];

    private static readonly ElementCombination[] Combinations = BuildCombinations();
    private static readonly ElementCombination[,] Matrix = BuildMatrix();
    private static readonly Dictionary<string, ElementDef> ById = BuildById();

    /// <summary>Все первоэлементы в порядке перечисления.</summary>
    public static IReadOnlyList<ElementDef> AllElements => Definitions;

    /// <summary>Полная таблица сочетаний (78 записей, включая пары одинаковых стихий).</summary>
    public static IReadOnlyList<ElementCombination> AllCombinations => Combinations;

    /// <summary>Ищет описание стихии по значению перечисления.</summary>
    /// <param name="element">Стихия.</param>
    /// <returns>Описание или <see langword="null"/> для недопустимого значения.</returns>
    public static ElementDef? Find(AlchemyElement element)
    {
        int index = (int)element;
        return index >= 0 && index < Definitions.Length ? Definitions[index] : null;
    }

    /// <summary>Возвращает описание стихии или бросает типизированное исключение.</summary>
    /// <param name="element">Стихия.</param>
    /// <exception cref="AlchemyException">Стихия отсутствует в каталоге.</exception>
    public static ElementDef Get(AlchemyElement element)
        => Find(element) ?? throw new AlchemyException(
            AlchemyErrorCode.UnknownElement,
            $"Первоэлемент {(int)element} отсутствует в каталоге.");

    /// <summary>Ищет стихию по строковому идентификатору (без учёта регистра).</summary>
    /// <param name="id">Идентификатор, например <c>fire</c>.</param>
    /// <returns>Описание или <see langword="null"/>.</returns>
    public static ElementDef? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return ById.TryGetValue(id.Trim(), out ElementDef? definition) ? definition : null;
    }

    /// <summary>Пытается найти стихию по строковому идентификатору.</summary>
    /// <param name="id">Идентификатор.</param>
    /// <param name="definition">Найденное описание или <see langword="null"/>.</param>
    public static bool TryFind(string? id, out ElementDef? definition)
    {
        definition = FindById(id);
        return definition is not null;
    }

    /// <summary>Ищет стихию по русскому имени.</summary>
    /// <param name="name">Имя, например «Огонь».</param>
    /// <returns>Описание или <see langword="null"/>.</returns>
    public static ElementDef? FindByName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string trimmed = name.Trim();
        for (int i = 0; i < Definitions.Length; i++)
        {
            if (string.Equals(Definitions[i].DisplayName, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                return Definitions[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает сочетание двух стихий (порядок аргументов не важен).</summary>
    /// <param name="first">Первая стихия.</param>
    /// <param name="second">Вторая стихия.</param>
    /// <returns>Сочетание или <see langword="null"/> для недопустимого значения.</returns>
    public static ElementCombination? GetCombination(AlchemyElement first, AlchemyElement second)
    {
        if (!IsDefined(first) || !IsDefined(second))
        {
            return null;
        }

        return Matrix[(int)first, (int)second];
    }

    /// <summary>Пытается получить сочетание двух стихий по строковым идентификаторам.</summary>
    /// <param name="firstId">Идентификатор первой стихии.</param>
    /// <param name="secondId">Идентификатор второй стихии.</param>
    /// <param name="combination">Сочетание или <see langword="null"/>.</param>
    public static bool TryGetCombination(string? firstId, string? secondId, out ElementCombination? combination)
    {
        combination = null;
        ElementDef? first = FindById(firstId);
        ElementDef? second = FindById(secondId);
        if (first is null || second is null)
        {
            return false;
        }

        combination = Matrix[(int)first.Element, (int)second.Element];
        return true;
    }

    private static bool IsDefined(AlchemyElement element)
    {
        int index = (int)element;
        return index >= 0 && index < Definitions.Length;
    }

    private static Dictionary<string, ElementDef> BuildById()
    {
        var map = new Dictionary<string, ElementDef>(ElementCount, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Definitions.Length; i++)
        {
            map[Definitions[i].Id] = Definitions[i];
        }

        return map;
    }

    private static ElementCombination[] BuildCombinations()
    {
        var list = new List<ElementCombination>(ElementCount * (ElementCount + 1) / 2);
        for (int i = 0; i < ElementCount; i++)
        {
            for (int j = i; j < ElementCount; j++)
            {
                var first = (AlchemyElement)i;
                var second = (AlchemyElement)j;
                if (TryCurated(first, second, out ElementCombination? curated) && curated is not null)
                {
                    list.Add(curated);
                    continue;
                }

                list.Add(Derive(first, second));
            }
        }

        return list.ToArray();
    }

    private static ElementCombination[,] BuildMatrix()
    {
        var matrix = new ElementCombination[ElementCount, ElementCount];
        for (int i = 0; i < Combinations.Length; i++)
        {
            ElementCombination combination = Combinations[i];
            int a = (int)combination.First;
            int b = (int)combination.Second;
            matrix[a, b] = combination;
            matrix[b, a] = combination;
        }

        return matrix;
    }

    private static bool TryCurated(
        AlchemyElement first,
        AlchemyElement second,
        out ElementCombination? combination)
    {
        for (int i = 0; i < Curated.Length; i++)
        {
            (AlchemyElement a, AlchemyElement b, AlchemyElement result, double affinity, string note) = Curated[i];
            bool direct = a == first && b == second;
            bool reversed = a == second && b == first;
            if (!direct && !reversed)
            {
                continue;
            }

            bool exothermic = result is AlchemyElement.Fire or AlchemyElement.Light or AlchemyElement.Lightning
                || first == AlchemyElement.Fire
                || second == AlchemyElement.Fire;
            combination = new ElementCombination(first, second, result, affinity, exothermic, note);
            return true;
        }

        combination = null;
        return false;
    }

    private static ElementCombination Derive(AlchemyElement first, AlchemyElement second)
    {
        ulong hash = AlchemySeeds.Mix(((ulong)(uint)(int)first << 32) | (uint)(int)second | 0x5EED_0000UL);
        var result = (AlchemyElement)(int)(hash % ElementCount);
        double affinity = 0.30 + ((hash >> 8) % 56UL) / 100.0;
        bool exothermic = result is AlchemyElement.Fire or AlchemyElement.Light or AlchemyElement.Lightning
            || first == AlchemyElement.Fire
            || second == AlchemyElement.Fire;
        return new ElementCombination(
            first,
            second,
            result,
            affinity,
            exothermic,
            "Спонтанное сродство стихий из общей таблицы.");
    }
}