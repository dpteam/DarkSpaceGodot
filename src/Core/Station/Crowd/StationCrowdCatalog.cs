namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Каталог комнат, маршрутов и точек интереса для процедурной толпы станционного хаба.
/// </summary>
/// <remarks>
/// <para>
/// Координаты — локальные координаты <c>StationHubView</c> (метры, <c>y = 0</c> — пол). Идентификаторы
/// комнат совпадают с зонами хаба (<c>concourse</c>, <c>chapel</c>, <c>bar</c> и т.д.), поэтому
/// room-culling использует уже известную текущую комнату игрока.
/// </para>
/// <para>
/// Данные статичны и не зависят от сида: сид влияет только на то, кто где стоит/ходит
/// (<see cref="StationCrowdPlan"/>). Каталог не знает про Godot и тестируется без движка.
/// </para>
/// </remarks>
public static class StationCrowdCatalog
{
    /// <summary>Максимальная плотность толпы (жителей в плане).</summary>
    public const int MaxResidents = 200;

    /// <summary>Число палитр костюмов в обычном режиме.</summary>
    public const int PaletteCount = 4;

    /// <summary>Число палитр костюмов в LowSpec (меньше материалов/цветов).</summary>
    public const int LowSpecPaletteCount = 2;

    private static readonly StationCrowdRoom[] RoomList =
    {
        Room(0, "concourse", "ЗАЛ ОЖИДАНИЯ", -5.2f, 5.2f, -6.3f, 4.3f, 70,
            "corridor_west", "corridor_chapel", "corridor_bar", "corridor_east"),
        Room(1, "corridor_west", "КОРИДОР · КАНЦЕЛЯРИЯ", -9.3f, -6.2f, -0.9f, 0.7f, 6,
            "concourse", "mission_office"),
        Room(2, "mission_office", "КАНЦЕЛЯРИЯ КОНТРАКТОВ", -15.4f, -10.0f, -3.0f, 2.4f, 14,
            "corridor_west"),
        Room(3, "corridor_chapel", "КОРИДОР · ХРАМ", -5.1f, -3.5f, 5.2f, 8.0f, 6,
            "concourse", "chapel"),
        Room(4, "chapel", "ВСЕЛЕНСКОЕ ПРАВОСЛАВИЕ", -9.1f, 0.6f, 8.6f, 14.3f, 24,
            "corridor_chapel"),
        Room(5, "corridor_bar", "КОРИДОР · БУФЕТ", 3.6f, 5.4f, 5.2f, 7.8f, 6,
            "concourse", "bar"),
        Room(6, "bar", "БУФЕТ «УСТАЛЫЙ ШТОРМАН»", 2.9f, 10.0f, 8.4f, 13.3f, 32,
            "corridor_bar"),
        Room(7, "corridor_east", "КОРИДОР · ШЛЮЗ 3", 6.2f, 8.8f, -1.9f, -0.3f, 6,
            "concourse", "gate_hall"),
        Room(8, "gate_hall", "ШЛЮЗ 3 · ПОСАДКА", 9.4f, 14.8f, -3.1f, 2.2f, 18,
            "corridor_east", "corridor_crew"),
        Room(9, "corridor_crew", "КОРИДОР · КУБРИК", 12.2f, 13.8f, 2.8f, 5.4f, 6,
            "gate_hall", "crew_quarters"),
        Room(10, "crew_quarters", "КУБРИК ЭКИПАЖА", 11.8f, 17.7f, 6.0f, 11.0f, 12,
            "corridor_crew"),
    };

    private static readonly StationCrowdLane[] LaneList =
    {
        // Зал ожидания: линии вдоль окон, центральный проход и боковые обходы.
        new(0, -1.6f, -4.3f, 4.6f, -4.3f),
        new(0, -4.6f, -2.4f, 4.6f, -2.4f),
        new(0, -4.6f, -0.8f, 4.6f, -0.8f),
        new(0, -3.8f, 3.4f, 4.6f, 3.4f),
        new(0, -4.8f, -4.2f, -4.8f, 3.4f),
        new(0, 4.8f, -4.2f, 4.8f, 3.4f),

        // Канцелярия контрактов: проходы вдоль стоек.
        new(2, -10.6f, -0.5f, -15.0f, -0.5f),
        new(2, -10.6f, 0.8f, -13.0f, 0.8f),
        new(2, -15.2f, -2.4f, -15.2f, 1.9f),

        // Храм: центральный неф и боковые проходы между скамьями.
        new(4, -4.3f, 8.7f, -4.3f, 13.2f),
        new(4, -8.8f, 9.0f, -8.8f, 13.4f),
        new(4, 0.1f, 9.0f, 0.1f, 13.4f),
        new(4, -8.6f, 8.8f, -0.2f, 8.8f),

        // Буфет: проходы между столиками и барной стойкой.
        new(6, 3.6f, 9.2f, 9.4f, 9.2f),
        new(6, 3.2f, 11.45f, 9.6f, 11.45f),
        new(6, 9.3f, 8.7f, 9.3f, 12.2f),

        // Шлюз 3: две линии вдоль окон и вертикальный проход к двери.
        new(8, 9.6f, -2.7f, 14.4f, -2.7f),
        new(8, 9.6f, 0.9f, 14.0f, 0.9f),
        new(8, 14.5f, -2.8f, 14.5f, 1.4f),

        // Кубрик: проход вдоль коек и у терминала.
        new(10, 12.8f, 6.4f, 12.8f, 9.2f),
        new(10, 14.2f, 6.4f, 17.2f, 6.4f),
        new(10, 15.0f, 7.0f, 15.0f, 10.6f),

        // Коридоры: по одной линии на проход.
        new(1, -9.1f, 0.0f, -6.4f, 0.0f),
        new(3, -4.3f, 5.3f, -4.3f, 7.9f),
        new(5, 4.5f, 5.3f, 4.5f, 7.7f),
        new(7, 6.3f, -1.1f, 8.7f, -1.1f),
        new(9, 13.0f, 2.9f, 13.0f, 5.3f),
    };

    private static readonly StationCrowdSpot[] SpotList =
    {
        // Зал: окно, очередь к стойке «ПРИЁМ ГРЕХОВ», скамьи и терминалы.
        new(0, -3.4f, -5.6f, MathF.PI),
        new(0, 0.2f, -5.6f, MathF.PI),
        new(0, 3.2f, -5.6f, MathF.PI),
        new(0, -4.6f, 2.6f, 1.57f),
        new(0, 4.6f, 2.6f, -1.57f),
        new(0, -2.6f, -4.2f, -2.45f),
        new(0, -2.9f, -3.5f, -2.45f),
        new(0, 0.9f, -4.6f, 0.2f),
        new(0, 4.55f, -5.0f, MathF.PI),
        new(0, -1.0f, 3.9f, 0.0f),
        new(0, 0.8f, 0.6f, 0.4f),
        new(0, 2.8f, 0.2f, -0.6f),

        // Канцелярия: очередь к клерку и второй стол.
        new(2, -12.7f, -1.0f, -2.6f),
        new(2, -12.1f, -0.2f, -2.6f),
        new(2, -13.3f, -1.1f, -2.6f),
        new(2, -15.0f, 1.2f, 0.4f),
        new(2, -11.0f, 1.6f, 0.8f),

        // Храм: скамьи, подсвечники, тихий угол.
        new(4, -6.7f, 10.0f, 0.0f),
        new(4, -6.7f, 11.0f, 0.0f),
        new(4, -1.9f, 10.0f, 0.0f),
        new(4, -1.9f, 11.0f, 0.0f),
        new(4, -7.25f, 12.6f, 0.3f),
        new(4, -1.35f, 12.6f, -0.3f),
        new(4, -8.6f, 9.6f, 0.6f),
        new(4, -2.4f, 12.4f, 0.0f),

        // Буфет: стойка, столики, автоматы и доска.
        new(6, 4.85f, 11.45f, 0.0f),
        new(6, 7.75f, 11.45f, 0.0f),
        new(6, 4.9f, 10.2f, -2.0f),
        new(6, 3.4f, 9.6f, 0.9f),
        new(6, 3.5f, 11.4f, 2.3f),
        new(6, 8.9f, 9.7f, -0.9f),
        new(6, 7.2f, 9.6f, 0.9f),
        new(6, 8.9f, 11.2f, -2.3f),
        new(6, 9.2f, 11.3f, 1.57f),
        new(6, 9.2f, 12.65f, 1.57f),
        new(6, 3.3f, 10.9f, -1.57f),
        new(6, 3.2f, 9.0f, 1.57f),

        // Шлюз: скамья, окно и очередь на посадку.
        new(8, 13.6f, 1.65f, 1.57f),
        new(8, 12.3f, -2.5f, 0.7f),
        new(8, 13.0f, -2.4f, 0.5f),
        new(8, 11.3f, -2.4f, 0.9f),
        new(8, 14.6f, -1.0f, 1.57f),
        new(8, 10.2f, 1.6f, -0.8f),

        // Кубрик: койки, терминал заправки, угол отдыха.
        new(10, 12.9f, 7.4f, -1.57f),
        new(10, 12.9f, 9.8f, -1.57f),
        new(10, 14.6f, 8.9f, 0.5f),
        new(10, 16.8f, 6.6f, -0.4f),
        new(10, 14.2f, 10.4f, -0.6f),

        // Коридоры: редкие прохожие у стен.
        new(1, -7.0f, 0.45f, -1.57f),
        new(3, -3.7f, 6.6f, -1.57f),
        new(5, 5.2f, 6.4f, 1.57f),
        new(7, 8.5f, -0.5f, 1.57f),
        new(9, 13.6f, 4.0f, 1.57f),
    };

    // Крупная мебель по маршрутам ходьбы: столы буфета, стойка, скамьи храма и стол кубрика.
    // По этим окружностям ходящие жители мягко обходят мебель (стоящие точки остаются на
    // своих местах — они и есть «у мебели»). Окружности держим внутри проходимой зоны,
    // чтобы житель мог обойти мебель, не упираясь в стену.
    private static readonly StationCrowdKeepout[] ObstacleList =
    {
        // Буфет: два круглых стола и стойка бара.
        new(3.9f, 10.5f, 0.86f),
        new(8.05f, 10.4f, 0.86f),
        new(4.5f, 12.62f, 0.55f),
        new(6.3f, 12.62f, 0.55f),
        new(8.1f, 12.62f, 0.55f),

        // Храм: три ряда скамей по двум колонкам.
        new(-6.7f, 10.25f, 1.05f),
        new(-1.9f, 10.25f, 1.05f),
        new(-6.7f, 11.15f, 1.05f),
        new(-1.9f, 11.15f, 1.05f),
        new(-6.7f, 12.05f, 1.05f),
        new(-1.9f, 12.05f, 1.05f),

        // Канцелярия: стойка клерка; кубрик: общий стол.
        new(-13.4f, -2.4f, 0.50f),
        new(16.1f, 8.5f, 0.80f),
    };

    // Точки существующих NPC и интерактивов, вокруг которых процедурная толпа не встаёт,
    // чтобы не перекрывать диалоги и подсказки [E]. Радиус — 0.9 м.
    private static readonly StationCrowdKeepout[] KeepoutList =
    {
        new(-3.6f, -5.42f, 0.9f),   // монах-бухгалтер
        new(2.35f, -6.0f, 0.9f),    // пассажир с чемоданом
        new(-13.4f, -2.72f, 0.9f),  // клерк контрактов
        new(-2.95f, 13.35f, 0.9f),  // отец-настоятель
        new(6.3f, 13.2f, 0.9f),     // бармен
        new(13.5f, 9.95f, 0.9f),    // инженер-снабженец
        new(15.3f, 9.85f, 0.9f),    // терминал заправки
        new(-13.4f, -2.15f, 0.9f),  // стойка клерка
        new(6.3f, 12.62f, 0.9f),    // барная стойка
        new(4.55f, -5.9f, 0.9f),    // терминал «Галнет»
        new(-1.75f, 0.9f, 2.2f),    // точка старта игрока в зале ожидания
    };

    /// <summary>Комнаты хаба, доступные толпе.</summary>
    public static IReadOnlyList<StationCrowdRoom> Rooms => RoomList;

    /// <summary>Маршруты ходьбы внутри комнат.</summary>
    public static IReadOnlyList<StationCrowdLane> Lanes => LaneList;

    /// <summary>Точки интереса для стоящих жителей.</summary>
    public static IReadOnlyList<StationCrowdSpot> Spots => SpotList;

    /// <summary>Запретные зоны вокруг существующих NPC/интерактивов.</summary>
    public static IReadOnlyList<StationCrowdKeepout> Keepouts => KeepoutList;

    /// <summary>
    /// Окружности крупной мебели на маршрутах ходьбы: жители мягко обходят их,
    /// но игрок не блокируется (мебель уже имеет физические коллайдеры).
    /// </summary>
    public static IReadOnlyList<StationCrowdKeepout> Obstacles => ObstacleList;

    /// <summary>Находит комнату по стабильному идентификатору.</summary>
    /// <param name="roomId">Идентификатор комнаты (например, <c>concourse</c>).</param>
    /// <returns>Комната или <see langword="null"/>, если id пустой/неизвестный.</returns>
    public static StationCrowdRoom? FindRoom(string? roomId)
    {
        if (string.IsNullOrWhiteSpace(roomId))
        {
            return null;
        }

        for (int i = 0; i < RoomList.Length; i++)
        {
            if (string.Equals(RoomList[i].Id, roomId, StringComparison.Ordinal))
            {
                return RoomList[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает индекс комнаты по id или <c>-1</c>, если комната неизвестна.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public static int IndexOfRoom(string? roomId) => FindRoom(roomId)?.Index ?? -1;

    /// <summary>Ищет комнату по координатам игрока (fallback, когда текущая зона ещё не определена).</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="z">Координата Z.</param>
    /// <returns>Индекс комнаты или <c>-1</c>.</returns>
    public static int RoomIndexAt(float x, float z)
    {
        for (int i = 0; i < RoomList.Length; i++)
        {
            if (RoomList[i].Contains(x, z))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Проверяет видимость комнаты при room-culling: текущая комната и её смежные комнаты видны.
    /// </summary>
    /// <param name="currentRoomId">Текущая комната игрока.</param>
    /// <param name="roomIndex">Проверяемая комната.</param>
    /// <remarks>
    /// Пустой/неизвестный <paramref name="currentRoomId"/> не включает комнату: вызывающая сторона
    /// должна передать <see langword="null"/> для отладочного обзора всех комнат.
    /// </remarks>
    public static bool IsRoomVisible(string? currentRoomId, int roomIndex)
    {
        if (roomIndex < 0 || roomIndex >= RoomList.Length)
        {
            return false;
        }

        if (currentRoomId is null)
        {
            return true;
        }

        StationCrowdRoom? current = FindRoom(currentRoomId);
        if (current is null)
        {
            return false;
        }

        if (current.Index == roomIndex)
        {
            return true;
        }

        IReadOnlyList<string> neighbours = current.Neighbours;
        for (int i = 0; i < neighbours.Count; i++)
        {
            int neighbourIndex = IndexOfRoom(neighbours[i]);
            if (neighbourIndex == roomIndex)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет, попадает ли точка в запретную зону существующего NPC/интерактива.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="z">Координата Z.</param>
    public static bool IsKeepout(float x, float z)
    {
        for (int i = 0; i < KeepoutList.Length; i++)
        {
            if (KeepoutList[i].Contains(x, z))
            {
                return true;
            }
        }

        return false;
    }

    private static StationCrowdRoom Room(
        int index,
        string id,
        string title,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        int weight,
        params string[] neighbours)
        => new(index, id, title, minX, maxX, minZ, maxZ, weight, neighbours);
}