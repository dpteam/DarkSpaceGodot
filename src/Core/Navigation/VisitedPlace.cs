using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Тип посещённого места.</summary>
public enum VisitedPlaceKind
{
    /// <summary>Звёздная система.</summary>
    System = 0,

    /// <summary>Планета.</summary>
    Planet = 1,

    /// <summary>Станция.</summary>
    Station = 2,

    /// <summary>Город.</summary>
    City = 3,

    /// <summary>Поселение.</summary>
    Settlement = 4,

    /// <summary>Руины.</summary>
    Ruin = 5,

    /// <summary>POI/аномалия/диковинка.</summary>
    Poi = 6,

    /// <summary>Шахта/добыча.</summary>
    Mine = 7,

    /// <summary>Оазис.</summary>
    Oasis = 8,

    /// <summary>Место силы.</summary>
    PowerPlace = 9,

    /// <summary>Магазин/торговая точка.</summary>
    Shop = 10,

    /// <summary>NPC.</summary>
    Npc = 11,

    /// <summary>Терминал.</summary>
    Terminal = 12,

    /// <summary>Аттрактор (инвертированная галактика).</summary>
    Attractor = 13,

    /// <summary>Свободные координаты.</summary>
    Coordinates = 14,

    /// <summary>Произвольная метка пилота.</summary>
    Custom = 15,
}

/// <summary>Что есть/осталось в посещённом месте (данные/хуки заданий, торговцев, ресурсов).</summary>
public enum VisitedPlaceOfferKind
{
    /// <summary>Активное задание/контракт.</summary>
    ActiveMission = 0,

    /// <summary>Торговец.</summary>
    Trader = 1,

    /// <summary>Ресурсы/добыча.</summary>
    Resource = 2,

    /// <summary>Недоделанное/незавершённое.</summary>
    Unfinished = 3,

    /// <summary>NPC.</summary>
    Npc = 4,

    /// <summary>Магазин.</summary>
    Shop = 5,

    /// <summary>Терминал.</summary>
    Terminal = 6,

    /// <summary>Точка интереса/аномалия.</summary>
    PointOfInterest = 7,
}

/// <summary>Группировка списка посещённых мест.</summary>
public enum VisitedPlacesGroupBy
{
    /// <summary>Без группировки.</summary>
    None = 0,

    /// <summary>По типу места.</summary>
    Kind = 1,

    /// <summary>По региону/системе.</summary>
    Region = 2,
}

/// <summary>Сортировка списка посещённых мест.</summary>
public enum VisitedPlacesSort
{
    /// <summary>Сначала недавние визиты.</summary>
    LastVisitDesc = 0,

    /// <summary>Сначала чаще посещаемые.</summary>
    VisitCountDesc = 1,

    /// <summary>По имени (ordinal).</summary>
    NameAsc = 2,

    /// <summary>По типу, затем по имени.</summary>
    KindAsc = 3,
}

/// <summary>Запись «что там есть/осталось» в посещённом месте.</summary>
public sealed class VisitedPlaceOffer
{
    /// <summary>Вид записи.</summary>
    public VisitedPlaceOfferKind Kind { get; set; }

    /// <summary>Текст записи (например, имя торговца/задания/ресурса).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Осталось ли/активно ли (false — уже закрыто/забрано).</summary>
    public bool IsRemaining { get; set; } = true;

    /// <summary>Создаёт копию записи.</summary>
    /// <returns>Копия.</returns>
    public VisitedPlaceOffer Clone() => new()
    {
        Kind = Kind,
        Text = Text,
        IsRemaining = IsRemaining,
    };
}

/// <summary>Посещённое место: автоматическая метка с историей визитов, заметкой, содержимым и пином.</summary>
public sealed class VisitedPlace
{
    /// <summary>Детерминированный идентификатор места.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Канонический ключ события (может совпадать с Id).</summary>
    public string PlaceKey { get; set; } = string.Empty;

    /// <summary>Тип места.</summary>
    public VisitedPlaceKind Kind { get; set; }

    /// <summary>Отображаемое имя.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Узел карты мироздания (системы), если есть.</summary>
    public string SystemNodeId { get; set; } = string.Empty;

    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; set; } = -1;

    /// <summary>Индекс системы или −1.</summary>
    public int SystemIndex { get; set; } = -1;

    /// <summary>Индекс тела/планеты или −1.</summary>
    public int BodyIndex { get; set; } = -1;

    /// <summary>Знаковый индекс Аттрактора или 0.</summary>
    public int AttractorIndex { get; set; }

    /// <summary>Координаты X, св. лет.</summary>
    public double X { get; set; }

    /// <summary>Координаты Y, св. лет.</summary>
    public double Y { get; set; }

    /// <summary>Координаты Z, св. лет.</summary>
    public double Z { get; set; }

    /// <summary>Стабильный ключ якоря бесшовного мира.</summary>
    public string AnchorKey { get; set; } = string.Empty;

    /// <summary>Ключ региона (система/сектор) для группировки.</summary>
    public string RegionKey { get; set; } = string.Empty;

    /// <summary>Счётчик визитов (≥ 1).</summary>
    public int VisitCount { get; set; } = 1;

    /// <summary>Игровое время первого визита.</summary>
    public double FirstVisitGameTime { get; set; }

    /// <summary>Игровое время последнего визита.</summary>
    public double LastVisitGameTime { get; set; }

    /// <summary>История визитов (игровое время, по возрастанию, до 16 записей).</summary>
    public List<double> VisitHistory { get; set; } = new();

    /// <summary>Заметка пилота.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>Ключ иконки (по умолчанию — тип места).</summary>
    public string IconKey { get; set; } = string.Empty;

    /// <summary>Цвет метки (#RRGGBB).</summary>
    public string ColorHex { get; set; } = "#FFFFFF";

    /// <summary>Булавка/пин игрока.</summary>
    public bool IsPinned { get; set; }

    /// <summary>Что есть/осталось в месте (задания/торговцы/ресурсы/недоделанное).</summary>
    public List<VisitedPlaceOffer> Offers { get; set; } = new();

    /// <summary>Возвращает координаты места как вектор.</summary>
    /// <returns>Координаты в световых годах.</returns>
    public Vector3D CoordinatesLy => new(X, Y, Z);

    /// <summary>Есть ли активные/незавершённые записи.</summary>
    public bool HasRemainingOffers
    {
        get
        {
            for (int i = 0; i < Offers.Count; i++)
            {
                if (Offers[i].IsRemaining)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Глубокая копия места.</summary>
    /// <returns>Копия.</returns>
    public VisitedPlace Clone()
    {
        var offers = new List<VisitedPlaceOffer>(Offers.Count);
        for (int i = 0; i < Offers.Count; i++)
        {
            offers.Add(Offers[i].Clone());
        }

        return new VisitedPlace
        {
            Id = Id,
            PlaceKey = PlaceKey,
            Kind = Kind,
            Name = Name,
            SystemNodeId = SystemNodeId,
            GalaxyIndex = GalaxyIndex,
            SystemIndex = SystemIndex,
            BodyIndex = BodyIndex,
            AttractorIndex = AttractorIndex,
            X = X,
            Y = Y,
            Z = Z,
            AnchorKey = AnchorKey,
            RegionKey = RegionKey,
            VisitCount = VisitCount,
            FirstVisitGameTime = FirstVisitGameTime,
            LastVisitGameTime = LastVisitGameTime,
            VisitHistory = new List<double>(VisitHistory),
            Note = Note,
            IconKey = IconKey,
            ColorHex = ColorHex,
            IsPinned = IsPinned,
            Offers = offers,
        };
    }
}

/// <summary>Событие посещения для детерминированной автоматической метки.</summary>
public sealed record PlaceVisitEvent
{
    /// <summary>Тип места.</summary>
    public required VisitedPlaceKind Kind { get; init; }

    /// <summary>Имя места.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Узел карты (система).</summary>
    public string SystemNodeId { get; init; } = string.Empty;

    /// <summary>Индекс галактики или −1.</summary>
    public int GalaxyIndex { get; init; } = -1;

    /// <summary>Индекс системы или −1.</summary>
    public int SystemIndex { get; init; } = -1;

    /// <summary>Индекс тела или −1.</summary>
    public int BodyIndex { get; init; } = -1;

    /// <summary>Знаковый индекс Аттрактора или 0.</summary>
    public int AttractorIndex { get; init; }

    /// <summary>Координаты X, св. лет.</summary>
    public double X { get; init; }

    /// <summary>Координаты Y, св. лет.</summary>
    public double Y { get; init; }

    /// <summary>Координаты Z, св. лет.</summary>
    public double Z { get; init; }

    /// <summary>Заданы ли координаты.</summary>
    public bool HasCoordinates { get; init; }

    /// <summary>Ключ якоря бесшовного мира.</summary>
    public string AnchorKey { get; init; } = string.Empty;

    /// <summary>Ключ региона (необязательно).</summary>
    public string RegionKey { get; init; } = string.Empty;

    /// <summary>Игровое время визита.</summary>
    public double GameTime { get; init; }

    /// <summary>Заметка (необязательно).</summary>
    public string? Note { get; init; }

    /// <summary>Иконка (необязательно).</summary>
    public string? IconKey { get; init; }

    /// <summary>Цвет (необязательно).</summary>
    public string? ColorHex { get; init; }

    /// <summary>Записи «что там есть/осталось».</summary>
    public IReadOnlyList<VisitedPlaceOffer>? Offers { get; init; }
}

/// <summary>Правила и фабрики событий посещения: ключи, лимиты, цвета, иконки, названия.</summary>
public static class PlaceVisitRules
{
    /// <summary>Максимум мест в журнале.</summary>
    public const int MaxPlaces = 256;

    /// <summary>Максимум заметки.</summary>
    public const int MaxNoteLength = 120;

    /// <summary>Максимум имени места.</summary>
    public const int MaxNameLength = 64;

    /// <summary>Максимум текста записи «что там есть».</summary>
    public const int MaxOfferTextLength = 80;

    /// <summary>Максимум записей у одного места.</summary>
    public const int MaxOffers = 16;

    /// <summary>Максимум истории визитов.</summary>
    public const int MaxHistory = 16;

    /// <summary>Максимум счётчика визитов.</summary>
    public const int MaxVisitCount = 1_000_000;

    /// <summary>Максимальное игровое время в журнале.</summary>
    public const double MaxGameTime = 1.0e12;

    /// <summary>Строит канонический ключ события (детерминированно, без культуры).</summary>
    /// <param name="visit">Событие визита.</param>
    /// <returns>Ключ.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="visit"/> равен <see langword="null"/>.</exception>
    public static string BuildEventKey(PlaceVisitEvent visit)
    {
        ArgumentNullException.ThrowIfNull(visit);
        string kind = visit.Kind.ToString().ToLowerInvariant();
        string systemPart;
        if (!string.IsNullOrWhiteSpace(visit.SystemNodeId))
        {
            systemPart = visit.SystemNodeId.Trim();
        }
        else if (visit.GalaxyIndex >= 0 && visit.SystemIndex >= 0)
        {
            systemPart = "g" + visit.GalaxyIndex.ToString(CultureInfo.InvariantCulture)
                + "s" + visit.SystemIndex.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            systemPart = "free";
        }

        string bodyPart = visit.BodyIndex >= 0 ? "b" + visit.BodyIndex.ToString(CultureInfo.InvariantCulture) : "b-";
        string attractorPart = visit.AttractorIndex != 0
            ? "a" + visit.AttractorIndex.ToString(CultureInfo.InvariantCulture)
            : "a0";
        string coordPart = visit.HasCoordinates
            ? visit.X.ToString("0.###", CultureInfo.InvariantCulture) + ","
                + visit.Y.ToString("0.###", CultureInfo.InvariantCulture) + ","
                + visit.Z.ToString("0.###", CultureInfo.InvariantCulture)
            : string.Empty;
        string namePart = SanitizeText(visit.Name, MaxNameLength).ToLowerInvariant();
        string key = kind + ":" + systemPart + ":" + bodyPart + ":" + attractorPart;
        if (coordPart.Length > 0)
        {
            key += ":c" + coordPart;
        }

        if (namePart.Length > 0 && visit.Kind is not (VisitedPlaceKind.System or VisitedPlaceKind.Planet))
        {
            key += ":" + namePart;
        }

        return SanitizeText(key, 160);
    }

    /// <summary>Строит id места по событию (совпадает с ключом события).</summary>
    /// <param name="visit">Событие визита.</param>
    /// <returns>Id.</returns>
    public static string BuildPlaceId(PlaceVisitEvent visit) => BuildEventKey(visit);

    /// <summary>Очищает строку от управляющих символов и ограничивает длину.</summary>
    /// <param name="text">Исходный текст.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    /// <returns>Очищенная строка.</returns>
    public static string SanitizeText(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text) || maxLength <= 0)
        {
            return string.Empty;
        }

        string trimmed = text.Trim();
        var chars = new List<char>(Math.Min(trimmed.Length, maxLength));
        for (int i = 0; i < trimmed.Length && chars.Count < maxLength; i++)
        {
            char c = trimmed[i];
            if (!char.IsControl(c))
            {
                chars.Add(c);
            }
        }

        return new string(chars.ToArray()).Trim();
    }

    /// <summary>Нормализует игровое время (NaN/∞/отрицательное → 0).</summary>
    /// <param name="time">Время.</param>
    /// <returns>Безопасное время.</returns>
    public static double SanitizeTime(double time)
    {
        if (double.IsNaN(time) || double.IsInfinity(time) || time < 0.0)
        {
            return 0.0;
        }

        return time > MaxGameTime ? MaxGameTime : time;
    }

    /// <summary>Нормализует координату (NaN/∞ → 0).</summary>
    /// <param name="value">Координата.</param>
    /// <returns>Безопасное значение.</returns>
    public static double SanitizeCoordinate(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, -1.0e12, 1.0e12);
    }

    /// <summary>Проверяет и нормализует цвет <c>#RRGGBB</c>.</summary>
    /// <param name="hex">Цвет.</param>
    /// <param name="fallback">Цвет по умолчанию.</param>
    /// <returns>Корректный цвет.</returns>
    public static string SanitizeColor(string? hex, string fallback)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return fallback;
        }

        string value = hex.Trim();
        if (value.Length != 7 || value[0] != '#')
        {
            return fallback;
        }

        for (int i = 1; i < value.Length; i++)
        {
            char c = value[i];
            bool digit = c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
            if (!digit)
            {
                return fallback;
            }
        }

        return value.ToUpperInvariant();
    }

    /// <summary>Русское название типа места.</summary>
    /// <param name="kind">Тип места.</param>
    /// <returns>Название.</returns>
    public static string KindTitle(VisitedPlaceKind kind) => kind switch
    {
        VisitedPlaceKind.System => "система",
        VisitedPlaceKind.Planet => "планета",
        VisitedPlaceKind.Station => "станция",
        VisitedPlaceKind.City => "город",
        VisitedPlaceKind.Settlement => "поселение",
        VisitedPlaceKind.Ruin => "руины",
        VisitedPlaceKind.Poi => "POI",
        VisitedPlaceKind.Mine => "шахта",
        VisitedPlaceKind.Oasis => "оазис",
        VisitedPlaceKind.PowerPlace => "место силы",
        VisitedPlaceKind.Shop => "магазин",
        VisitedPlaceKind.Npc => "NPC",
        VisitedPlaceKind.Terminal => "терминал",
        VisitedPlaceKind.Attractor => "аттрактор",
        VisitedPlaceKind.Coordinates => "координаты",
        _ => "метка",
    };

    /// <summary>Русское название вида записи «что там есть».</summary>
    /// <param name="kind">Вид записи.</param>
    /// <returns>Название.</returns>
    public static string OfferKindTitle(VisitedPlaceOfferKind kind) => kind switch
    {
        VisitedPlaceOfferKind.ActiveMission => "задание",
        VisitedPlaceOfferKind.Trader => "торговец",
        VisitedPlaceOfferKind.Resource => "ресурсы",
        VisitedPlaceOfferKind.Unfinished => "недоделано",
        VisitedPlaceOfferKind.Npc => "NPC",
        VisitedPlaceOfferKind.Shop => "магазин",
        VisitedPlaceOfferKind.Terminal => "терминал",
        VisitedPlaceOfferKind.PointOfInterest => "POI",
        _ => "есть",
    };

    /// <summary>Цвет по умолчанию для типа места.</summary>
    /// <param name="kind">Тип места.</param>
    /// <returns>Цвет <c>#RRGGBB</c>.</returns>
    public static string DefaultColorHex(VisitedPlaceKind kind) => kind switch
    {
        VisitedPlaceKind.System => "#40E0D0",
        VisitedPlaceKind.Planet => "#7FB8FF",
        VisitedPlaceKind.Station => "#66FFBF",
        VisitedPlaceKind.City => "#FFD966",
        VisitedPlaceKind.Settlement => "#FFB86B",
        VisitedPlaceKind.Ruin => "#C08BFF",
        VisitedPlaceKind.Poi => "#FF7FD0",
        VisitedPlaceKind.Mine => "#FFC04D",
        VisitedPlaceKind.Oasis => "#5CE1E6",
        VisitedPlaceKind.PowerPlace => "#B388FF",
        VisitedPlaceKind.Shop => "#FFD166",
        VisitedPlaceKind.Npc => "#9EF01A",
        VisitedPlaceKind.Terminal => "#41D3FF",
        VisitedPlaceKind.Attractor => "#FF5C7A",
        VisitedPlaceKind.Coordinates => "#B0C4DE",
        _ => "#FFFFFF",
    };

    /// <summary>Ключ иконки по умолчанию для типа места.</summary>
    /// <param name="kind">Тип места.</param>
    /// <returns>Символьный ключ.</returns>
    public static string DefaultIconKey(VisitedPlaceKind kind) => kind switch
    {
        VisitedPlaceKind.System => "sys",
        VisitedPlaceKind.Planet => "pln",
        VisitedPlaceKind.Station => "stn",
        VisitedPlaceKind.City => "city",
        VisitedPlaceKind.Settlement => "set",
        VisitedPlaceKind.Ruin => "ruin",
        VisitedPlaceKind.Poi => "poi",
        VisitedPlaceKind.Mine => "mine",
        VisitedPlaceKind.Oasis => "oas",
        VisitedPlaceKind.PowerPlace => "pow",
        VisitedPlaceKind.Shop => "shop",
        VisitedPlaceKind.Npc => "npc",
        VisitedPlaceKind.Terminal => "trm",
        VisitedPlaceKind.Attractor => "att",
        VisitedPlaceKind.Coordinates => "crd",
        _ => "pin",
    };

    /// <summary>Регион по умолчанию (система/индекс).</summary>
    /// <param name="visit">Событие.</param>
    /// <returns>Ключ региона.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="visit"/> равен <see langword="null"/>.</exception>
    public static string DefaultRegionKey(PlaceVisitEvent visit)
    {
        ArgumentNullException.ThrowIfNull(visit);
        if (!string.IsNullOrWhiteSpace(visit.RegionKey))
        {
            return SanitizeText(visit.RegionKey, 80);
        }

        if (!string.IsNullOrWhiteSpace(visit.SystemNodeId))
        {
            return visit.SystemNodeId.Trim();
        }

        if (visit.GalaxyIndex >= 0 && visit.SystemIndex >= 0)
        {
            return "g" + visit.GalaxyIndex.ToString(CultureInfo.InvariantCulture)
                + ":s" + visit.SystemIndex.ToString(CultureInfo.InvariantCulture);
        }

        if (visit.AttractorIndex != 0)
        {
            return "attractor:" + visit.AttractorIndex.ToString(CultureInfo.InvariantCulture);
        }

        return "free";
    }

    /// <summary>Событие визита в систему.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="name">Имя системы.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <param name="systemNodeId">Узел карты (если известен).</param>
    /// <returns>Событие.</returns>
    public static PlaceVisitEvent ForSystem(int galaxyIndex, int systemIndex, string name, double gameTime, string? systemNodeId = null)
    {
        string nodeId = !string.IsNullOrWhiteSpace(systemNodeId)
            ? systemNodeId!.Trim()
            : TrySystemNodeId(galaxyIndex, systemIndex);
        return new PlaceVisitEvent
        {
            Kind = VisitedPlaceKind.System,
            Name = name,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            SystemNodeId = nodeId,
            AnchorKey = nodeId.Length > 0 ? NavigationTarget.SystemAnchorKey(galaxyIndex, systemIndex) : string.Empty,
            GameTime = gameTime,
        };
    }

    /// <summary>Событие визита на планету.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="name">Имя планеты.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <param name="systemNodeId">Узел карты.</param>
    /// <returns>Событие.</returns>
    public static PlaceVisitEvent ForPlanet(int galaxyIndex, int systemIndex, int bodyIndex, string name, double gameTime, string? systemNodeId = null)
    {
        string nodeId = !string.IsNullOrWhiteSpace(systemNodeId)
            ? systemNodeId!.Trim()
            : TrySystemNodeId(galaxyIndex, systemIndex);
        return new PlaceVisitEvent
        {
            Kind = VisitedPlaceKind.Planet,
            Name = name,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            SystemNodeId = nodeId,
            AnchorKey = "nav:body:" + galaxyIndex.ToString(CultureInfo.InvariantCulture) + ":"
                + systemIndex.ToString(CultureInfo.InvariantCulture) + ":" + bodyIndex.ToString(CultureInfo.InvariantCulture),
            GameTime = gameTime,
        };
    }

    /// <summary>Событие визита на станцию.</summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="name">Имя станции.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <param name="systemNodeId">Узел карты.</param>
    /// <returns>Событие.</returns>
    public static PlaceVisitEvent ForStation(int galaxyIndex, int systemIndex, string name, double gameTime, string? systemNodeId = null)
    {
        string nodeId = !string.IsNullOrWhiteSpace(systemNodeId)
            ? systemNodeId!.Trim()
            : TrySystemNodeId(galaxyIndex, systemIndex);
        return new PlaceVisitEvent
        {
            Kind = VisitedPlaceKind.Station,
            Name = name,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            SystemNodeId = nodeId,
            AnchorKey = "nav:station:" + galaxyIndex.ToString(CultureInfo.InvariantCulture) + ":"
                + systemIndex.ToString(CultureInfo.InvariantCulture),
            GameTime = gameTime,
        };
    }

    /// <summary>Событие визита в место указанного типа (город, руины, шахта, магазин, NPC, терминал и т. п.).</summary>
    /// <param name="kind">Тип места.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="bodyIndex">Индекс тела или −1.</param>
    /// <param name="name">Имя места.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <param name="systemNodeId">Узел карты.</param>
    /// <param name="regionKey">Регион.</param>
    /// <param name="anchorKey">Якорь.</param>
    /// <returns>Событие.</returns>
    public static PlaceVisitEvent ForPlace(
        VisitedPlaceKind kind,
        int galaxyIndex,
        int systemIndex,
        int bodyIndex,
        string name,
        double gameTime,
        string? systemNodeId = null,
        string? regionKey = null,
        string? anchorKey = null)
    {
        string nodeId = !string.IsNullOrWhiteSpace(systemNodeId)
            ? systemNodeId!.Trim()
            : TrySystemNodeId(galaxyIndex, systemIndex);
        return new PlaceVisitEvent
        {
            Kind = kind,
            Name = name,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            BodyIndex = bodyIndex,
            SystemNodeId = nodeId,
            RegionKey = regionKey ?? string.Empty,
            AnchorKey = anchorKey ?? string.Empty,
            GameTime = gameTime,
        };
    }

    /// <summary>Событие визита к Аттрактору.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <returns>Событие.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static PlaceVisitEvent ForAttractor(AttractorNode node, double gameTime)
    {
        ArgumentNullException.ThrowIfNull(node);
        return new PlaceVisitEvent
        {
            Kind = VisitedPlaceKind.Attractor,
            Name = node.Name,
            AttractorIndex = node.SignedIndex,
            X = node.X,
            Y = node.Y,
            Z = node.Z,
            HasCoordinates = true,
            AnchorKey = AttractorSeamless.AnchorStableKey(node.SignedIndex),
            RegionKey = "attractor:" + node.SignedIndex.ToString(CultureInfo.InvariantCulture),
            GameTime = gameTime,
        };
    }

    /// <summary>Событие визита к Аттрактору по индексу.</summary>
    /// <param name="signedIndex">Знаковый индекс −1…−256.</param>
    /// <param name="name">Имя.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <returns>Событие.</returns>
    public static PlaceVisitEvent ForAttractorIndex(int signedIndex, string? name, double gameTime)
    {
        string id = AttractorIndex.TryFromSigned(signedIndex, out AttractorIndex index)
            ? index.Id
            : "attractor:" + signedIndex.ToString(CultureInfo.InvariantCulture);
        return new PlaceVisitEvent
        {
            Kind = VisitedPlaceKind.Attractor,
            Name = string.IsNullOrWhiteSpace(name) ? "Аттрактор " + id : name,
            AttractorIndex = signedIndex,
            AnchorKey = AttractorIndex.TryFromSigned(signedIndex, out _) ? AttractorSeamless.AnchorStableKey(signedIndex) : "nav:" + id,
            RegionKey = "attractor:" + signedIndex.ToString(CultureInfo.InvariantCulture),
            GameTime = gameTime,
        };
    }

    /// <summary>Событие визита в свободные координаты.</summary>
    /// <param name="name">Имя точки.</param>
    /// <param name="x">X, св. лет.</param>
    /// <param name="y">Y, св. лет.</param>
    /// <param name="z">Z, св. лет.</param>
    /// <param name="gameTime">Игровое время.</param>
    /// <returns>Событие.</returns>
    public static PlaceVisitEvent ForCoordinates(string name, double x, double y, double z, double gameTime)
    {
        double sx = SanitizeCoordinate(x);
        double sy = SanitizeCoordinate(y);
        double sz = SanitizeCoordinate(z);
        return new PlaceVisitEvent
        {
            Kind = VisitedPlaceKind.Coordinates,
            Name = name,
            X = sx,
            Y = sy,
            Z = sz,
            HasCoordinates = true,
            AnchorKey = "nav:coord:" + sx.ToString("0.###", CultureInfo.InvariantCulture) + ","
                + sy.ToString("0.###", CultureInfo.InvariantCulture) + ","
                + sz.ToString("0.###", CultureInfo.InvariantCulture),
            RegionKey = "coords",
            GameTime = gameTime,
        };
    }

    private static string TrySystemNodeId(int galaxyIndex, int systemIndex)
    {
        if (galaxyIndex < 0 || systemIndex < 0 || galaxyIndex >= UniverseMapConfig.GalaxyCount)
        {
            return string.Empty;
        }

        return NavigationTarget.SystemNodeId(galaxyIndex, systemIndex);
    }
}
