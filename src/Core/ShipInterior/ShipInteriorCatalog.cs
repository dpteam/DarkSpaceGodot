using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ShipInterior;

/// <summary>Тип интерактивной точки внутри корабля.</summary>
public enum ShipInteriorInteractableKind
{
    /// <summary>Кресло пилота: возврат в кокпит (режим полёта).</summary>
    PilotSeat,

    /// <summary>Терминал трюма: сводка груза и массы.</summary>
    CargoTerminal,

    /// <summary>Инженерный пульт: статус корабля и топлива.</summary>
    EngineeringConsole,

    /// <summary>Койка в кубрике: короткий отдых без влияния на таймер смены.</summary>
    Bunk,

    /// <summary>Шлюз: выход на станцию в доке или отказ в полёте.</summary>
    Airlock,

    /// <summary>Ящик с личными вещами: детерминированная лорная записка.</summary>
    LoreCrate,
}

/// <summary>Зона (отсек) корабля в локальных координатах интерьера: X — борт, Z — корма/нос.</summary>
/// <param name="Id">Стабильный идентификатор зоны.</param>
/// <param name="Title">Короткое название для HUD.</param>
/// <param name="X0">Минимальная координата X.</param>
/// <param name="X1">Максимальная координата X.</param>
/// <param name="Z0">Минимальная координата Z.</param>
/// <param name="Z1">Максимальная координата Z.</param>
public readonly record struct ShipInteriorRoom(string Id, string Title, float X0, float X1, float Z0, float Z1)
{
    /// <summary>Содержит ли зона точку пола (X; Z).</summary>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    public bool Contains(float x, float z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;
}

/// <summary>Интерактивная точка внутри корабля (стабильный id, тип, подпись, позиция, радиус).</summary>
/// <param name="Id">Стабильный строковый идентификатор.</param>
/// <param name="Kind">Тип точки.</param>
/// <param name="Label">Подпись промпта без клавиши.</param>
/// <param name="X">Координата X, метры.</param>
/// <param name="Y">Высота (обычно 0 — пол), метры.</param>
/// <param name="Z">Координата Z, метры.</param>
/// <param name="Radius">Радиус взаимодействия по горизонтали, метры.</param>
public sealed record ShipInteriorInteractable(
    string Id,
    ShipInteriorInteractableKind Kind,
    string Label,
    float X,
    float Y,
    float Z,
    float Radius)
{
    /// <summary>Готовая подсказка HUD с клавишей по умолчанию.</summary>
    public string Prompt => $"[E] {Label}";
}

/// <summary>
/// Чистый каталог интерьера корабля: отсеки, интерактивные точки, точка входа и проверки
/// допустимости прогулки. Без Godot-типов, детерминирован и пригоден для unit-тестов.
/// </summary>
/// <remarks>
/// Координаты — метры, пол на <c>y = 0</c>; нос корабля смотрит вдоль <c>-Z</c>.
/// Раскладка совпадает с геометрией <c>ShipInteriorView</c> (стены/проёмы/мебель).
/// </remarks>
public static class ShipInteriorCatalog
{
    /// <summary>Точка появления в прогулке (за креслом пилота, взгляд на иллюминатор).</summary>
    public const float SpawnX = 0.85f;

    /// <summary>Высота появления (пол).</summary>
    public const float SpawnY = 0.0f;

    /// <summary>Координата Z появления.</summary>
    public const float SpawnZ = -5.4f;

    /// <summary>Начальное рыскание камеры (0 — взгляд на нос, к иллюминатору).</summary>
    public const float SpawnCameraYaw = 0.0f;

    /// <summary>Максимум строк панели, видимых одновременно (остальные — прокруткой).</summary>
    public const int PanelMaxVisibleLines = 11;

    /// <summary>Длительность короткого отдыха на койке (затемнение), секунды.</summary>
    public const double BunkRestSeconds = 1.8;

    /// <summary>Сколько секунд показывается всплывающее уведомление прогулки.</summary>
    public const double DefaultToastSeconds = 3.2;

    private static readonly ShipInteriorRoom[] RoomEntries =
    {
        new("cockpit", "КОКПИТ", -2.6f, 2.6f, -9.0f, -4.0f),
        new("corridor", "КОРИДОР", -1.0f, 1.0f, -4.0f, 4.2f),
        new("crew_quarters", "КУБРИК", -5.2f, -1.0f, -4.0f, 0.0f),
        new("cargo_hold", "ТРЮМ", 1.0f, 5.6f, -4.0f, -0.6f),
        new("engineering", "РЕАКТОРНЫЙ ОТСЕК", 1.0f, 5.6f, -0.6f, 4.2f),
        new("airlock", "ШЛЮЗ", -1.6f, 1.6f, 4.2f, 7.0f),
    };

    private static readonly ShipInteriorInteractable[] InteractableEntries =
    {
        new("pilot_seat", ShipInteriorInteractableKind.PilotSeat, "Сесть в кресло пилота", 0.0f, 0.0f, -6.1f, 1.65f),
        new("cargo_terminal", ShipInteriorInteractableKind.CargoTerminal, "Терминал трюма: сводка груза", 4.85f, 0.0f, -2.1f, 1.7f),
        new("lore_crate", ShipInteriorInteractableKind.LoreCrate, "Осмотреть ящик с личными вещами", 2.15f, 0.0f, -2.7f, 1.55f),
        new("engineering_console", ShipInteriorInteractableKind.EngineeringConsole, "Инженерный пульт: статус корабля", 4.9f, 0.0f, 1.4f, 1.7f),
        new("bunk", ShipInteriorInteractableKind.Bunk, "Койка: вздремнуть", -3.9f, 0.0f, -2.0f, 1.6f),
        new("airlock", ShipInteriorInteractableKind.Airlock, "Шлюз заперт в полёте", 0.0f, 0.0f, 6.3f, 1.85f),
    };

    private static readonly string[] BunkLines =
    {
        "Вы вздремнули. Во сне Архитектор спросил, где отчёт.",
        "Сон был коротким, как очередь в буфете перед сменой.",
        "Приснилось, что койка мягче. Это была ошибка датчика.",
        "Вы отдохнули. Смена, впрочем, не заметила.",
        "Во сне вы слышали, как реактор напевает колыбельную.",
        "Подушка пахнет соляркой и лёгкой безнадёгой.",
    };

    private static readonly string[][] LoreNotes =
    {
        new[]
        {
            "ЗАПИСКА НА КРЫШКЕ ЯЩИКА",
            "«Кружка, что стояла здесь, — не трофей и не улика.",
            "Просто некому вымыть. Не трогайте, она прижилась.»",
        },
        new[]
        {
            "НАКЛЕЙКА ГРУЗЧИКА",
            "«Хрупкое. Тяжёлое. Оба пункта верны одновременно.»",
            "Сверху подписано карандашом: «как и жизнь».",
        },
        new[]
        {
            "ЗАПИСКА НА КЛОЧКЕ БУМАГИ",
            "«Список дел: 1) дышать. 2) не спорить с реактором.",
            "3) пункт 3 вычеркнут по соображениям безопасности.»",
        },
        new[]
        {
            "ГРАВИРОВКА НА ЛОЖЕМЕНТЕ",
            "«Здесь лежала батарейка. Теперь лежит надежда.»",
            "Кто-то дописал: «Обе сели.»",
        },
        new[]
        {
            "КАРТОЧКА ОТ СМЕНЫ",
            "«Если вы это читаете, значит, встали с кресла.",
            "Кресло не обидится. Оно вообще ничего не чувствует.»",
        },
    };

    /// <summary>Все отсеки корабля (в порядке приоритета при определении зоны).</summary>
    public static IReadOnlyList<ShipInteriorRoom> Rooms => RoomEntries;

    /// <summary>Все интерактивные точки интерьера.</summary>
    public static IReadOnlyList<ShipInteriorInteractable> Interactables => InteractableEntries;

    /// <summary>Находит отсек по координатам пола (X; Z).</summary>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <returns>Отсек или <see langword="null"/>, если точка вне каталога.</returns>
    public static ShipInteriorRoom? RoomAt(float x, float z)
    {
        for (int i = 0; i < RoomEntries.Length; i++)
        {
            if (RoomEntries[i].Contains(x, z))
            {
                return RoomEntries[i];
            }
        }

        return null;
    }

    /// <summary>Ищет интерактивную точку по стабильному идентификатору.</summary>
    /// <param name="id">Идентификатор точки.</param>
    public static ShipInteriorInteractable? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < InteractableEntries.Length; i++)
        {
            if (string.Equals(InteractableEntries[i].Id, id, StringComparison.Ordinal))
            {
                return InteractableEntries[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Ближайшая интерактивная точка в пределах радиуса (по горизонтали; по высоте —
    /// пока игрок не улетел выше разумного, в прыжке взаимодействие сохраняется).
    /// </summary>
    /// <param name="x">Координата X игрока, метры.</param>
    /// <param name="y">Высота игрока, метры.</param>
    /// <param name="z">Координата Z игрока, метры.</param>
    public static ShipInteriorInteractable? FindNearest(float x, float y, float z)
    {
        if (y < -1.0f || y > 1.6f)
        {
            return null;
        }

        ShipInteriorInteractable? best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < InteractableEntries.Length; i++)
        {
            ShipInteriorInteractable item = InteractableEntries[i];
            float dx = item.X - x;
            float dz = item.Z - z;
            float distance = MathF.Sqrt((dx * dx) + (dz * dz));
            if (distance <= item.Radius && distance < bestDistance)
            {
                bestDistance = distance;
                best = item;
            }
        }

        return best;
    }

    /// <summary>Можно ли открыть прогулку по кораблю из текущего состояния полёта.</summary>
    /// <param name="leaving">Идёт выход в меню.</param>
    /// <param name="transitioning">Идёт портальный переход.</param>
    /// <param name="dockedHubOpen">Открыт доковый хаб станции.</param>
    /// <param name="photoOpen">Открыт фоторежим.</param>
    /// <param name="pauseOpen">Открыта пауза.</param>
    /// <param name="summaryOpen">Открыт «Полётный лист».</param>
    /// <param name="netDisconnected">Сетевая сессия потеряна.</param>
    /// <param name="modalOpen">Открыта модальная панель/колесо/чат.</param>
    /// <param name="runActive">Смена активна.</param>
    /// <param name="landingActive">Идёт посадка/взлёт или корабль на поверхности.</param>
    /// <param name="destroyed">Корабль разрушен.</param>
    /// <param name="wheelGuardActive">Действует защита от эха колеса/пинга.</param>
    public static bool CanEnter(
        bool leaving,
        bool transitioning,
        bool dockedHubOpen,
        bool photoOpen,
        bool pauseOpen,
        bool summaryOpen,
        bool netDisconnected,
        bool modalOpen,
        bool runActive,
        bool landingActive,
        bool destroyed,
        bool wheelGuardActive)
    {
        return !leaving
            && !transitioning
            && !dockedHubOpen
            && !photoOpen
            && !pauseOpen
            && !summaryOpen
            && !netDisconnected
            && !modalOpen
            && runActive
            && !landingActive
            && !destroyed
            && !wheelGuardActive;
    }

    /// <summary>Подпись точки шлюза с учётом докового состояния корабля.</summary>
    /// <param name="dockedStation">Пристыкован ли корабль к станции.</param>
    /// <param name="stationName">Название станции (может быть пустым).</param>
    public static string AirlockLabel(bool dockedStation, string? stationName)
    {
        if (!dockedStation)
        {
            return "Шлюз заперт в полёте";
        }

        if (string.IsNullOrWhiteSpace(stationName))
        {
            return "Выйти на станцию";
        }

        string name = stationName.Trim();
        const int maxNameLength = 20;
        if (name.Length > maxNameLength)
        {
            name = string.Concat(name.AsSpan(0, maxNameLength - 1), "…");
        }

        return $"Выйти на станцию «{name}»";
    }

    /// <summary>Сообщение при попытке открыть шлюз в полёте.</summary>
    public const string AirlockDeniedMessage = "ШЛЮЗ ЗАПЕРТ: КОРАБЛЬ В ПОЛЁТЕ. СОСТЫКУЙТЕСЬ СО СТАНЦИЕЙ (G)";

    /// <summary>Возвращает строки лорной записки из ящика (детерминированно от сида мира).</summary>
    /// <param name="worldSeed">Сид мира.</param>
    public static IReadOnlyList<string> LoreNote(ulong worldSeed)
    {
        int index = (int)(worldSeed % (ulong)LoreNotes.Length);
        return LoreNotes[index];
    }

    /// <summary>Возвращает шутливую строку отдыха на койке (детерминированно от сида мира).</summary>
    /// <param name="worldSeed">Сид мира.</param>
    public static string BunkLine(ulong worldSeed)
    {
        int index = (int)((worldSeed / 7UL) % (ulong)BunkLines.Length);
        return BunkLines[index];
    }

    /// <summary>Собирает панель терминала трюма из снимка груза.</summary>
    /// <param name="info">Данные груза и массы.</param>
    public static ShipInteriorPanel BuildCargoPanel(ShipInteriorCargoInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var lines = new List<string>();
        int tradeUsed = 0;
        for (int i = 0; i < info.TradeCargo.Count; i++)
        {
            tradeUsed += Math.Max(0, info.TradeCargo[i].Quantity);
        }

        lines.Add($"ТРЮМ: ЗАНЯТО {tradeUsed} / {Math.Max(0, info.Capacity)}");
        lines.Add("МАССА КОРАБЛЯ: " + Format1(info.ShipMass));
        lines.Add(string.Empty);
        lines.Add("ТОВАРЫ:");
        if (info.TradeCargo.Count == 0)
        {
            lines.Add("  пусто — даже крысы не завелись");
        }
        else
        {
            for (int i = 0; i < info.TradeCargo.Count; i++)
            {
                ShipInteriorCargoLine line = info.TradeCargo[i];
                lines.Add($"  {line.Name} × {line.Quantity}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("ЛИЧНЫЙ ГРУЗ:");
        if (info.Items.Count == 0)
        {
            lines.Add("  пусто");
        }
        else
        {
            for (int i = 0; i < info.Items.Count; i++)
            {
                ShipInteriorCargoLine line = info.Items[i];
                lines.Add($"  {line.Name} × {line.Quantity}");
            }
        }

        lines.Add(string.Empty);
        lines.Add("Терминал не выдаёт груз: только считает и вздыхает.");
        return new ShipInteriorPanel("ТЕРМИНАЛ ТРЮМА · СВОДКА ГРУЗА", lines);
    }

    /// <summary>Преобразует словари снимка (товары и личные предметы) в отсортированные строки панели.</summary>
    /// <param name="tradeCargo">Торговый трюм: id товара → количество.</param>
    /// <param name="cargo">Личный груз: id предмета → количество.</param>
    /// <param name="capacity">Вместимость трюма.</param>
    /// <param name="shipMass">Масса корабля.</param>
    public static ShipInteriorCargoInfo BuildCargoInfo(
        IReadOnlyDictionary<int, int>? tradeCargo,
        IReadOnlyDictionary<int, int>? cargo,
        int capacity,
        double shipMass)
    {
        var tradeLines = new List<ShipInteriorCargoLine>();
        if (tradeCargo is not null)
        {
            foreach (KeyValuePair<int, int> pair in tradeCargo)
            {
                if (pair.Value <= 0)
                {
                    continue;
                }

                string name = pair.Key >= 0 && pair.Key < CommodityCatalog.Count
                    ? CommodityCatalog.GetById(pair.Key).Name
                    : $"Товар #{pair.Key}";
                tradeLines.Add(new ShipInteriorCargoLine(name, pair.Value));
            }
        }

        tradeLines.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));

        var itemLines = new List<ShipInteriorCargoLine>();
        if (cargo is not null)
        {
            foreach (KeyValuePair<int, int> pair in cargo)
            {
                if (pair.Value <= 0)
                {
                    continue;
                }

                string name = ItemDefs.TryGet(pair.Key, out ItemDef? definition) && definition is not null
                    ? definition.Name
                    : $"Предмет #{pair.Key}";
                itemLines.Add(new ShipInteriorCargoLine(name, pair.Value));
            }
        }

        itemLines.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));
        return new ShipInteriorCargoInfo(capacity, shipMass, tradeLines, itemLines);
    }

    /// <summary>Собирает панель инженерного пульта из статуса корабля.</summary>
    /// <param name="info">Данные статуса.</param>
    public static ShipInteriorPanel BuildEngineeringPanel(ShipInteriorEngineeringInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var lines = new List<string>
        {
            info.Destroyed ? "КОРПУС: РАЗРУШЕН" : "КОРПУС: В НОРМЕ",
            "ПРОФИЛЬ: " + (info.Newtonian ? "FRONTIER 6DOF" : "CLASSIC ELITE"),
        };

        string mode;
        if (info.DockedStation)
        {
            mode = "СТЫКОВКА" + (string.IsNullOrWhiteSpace(info.StationName) ? string.Empty : $" «{info.StationName.Trim()}»");
        }
        else if (info.Supercruise)
        {
            mode = "СУПЕРКРУИЗ";
        }
        else
        {
            mode = "ИМПУЛЬС";
        }

        lines.Add("РЕЖИМ: " + mode);
        lines.Add("ТОПЛИВО: " + Format1(info.Fuel));
        lines.Add("МАССА: " + Format1(info.ShipMass));
        lines.Add("ЗАПАС Δv: " + Format1(info.RemainingDeltaV) + " м/с");
        lines.Add("СКОРОСТЬ: " + info.Speed.ToString("0.0000", CultureInfo.InvariantCulture) + " а.е./с");
        lines.Add("АВТОПИЛОТ: " + (info.AutoNavActive ? "ВЕДЁТ К ЦЕЛИ" : "ОТКЛЮЧЁН"));
        lines.Add(
            "СМЕНА #" + (info.RunIndex + 1).ToString(CultureInfo.InvariantCulture)
            + " · ОСТАЛОСЬ " + FormatTime(info.RunTimeRemainingSeconds));
        lines.Add(string.Empty);
        lines.Add("Щиток тёплый. Пахнет озоновой ностальгией.");
        return new ShipInteriorPanel("ИНЖЕНЕРНЫЙ ПУЛЬТ · СТАТУС КОРАБЛЯ", lines);
    }

    /// <summary>Собирает панель отдыха на койке.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    public static ShipInteriorPanel BuildBunkPanel(ulong worldSeed)
    {
        var lines = new List<string>
        {
            BunkLine(worldSeed),
            string.Empty,
            "Таймер смены не остановился: отдых — это роскошь, а не опция.",
        };
        return new ShipInteriorPanel("КОЙКА · КОРОТКИЙ ОТДЫХ", lines);
    }

    /// <summary>Собирает панель осмотра ящика с личными вещами.</summary>
    /// <param name="worldSeed">Сид мира.</param>
    public static ShipInteriorPanel BuildLorePanel(ulong worldSeed)
    {
        IReadOnlyList<string> note = LoreNote(worldSeed);
        var lines = new List<string>(note.Count + 2);
        for (int i = 0; i < note.Count; i++)
        {
            lines.Add(note[i]);
        }

        lines.Add(string.Empty);
        lines.Add("Больше в ящике ничего полезного. Как обычно.");
        return new ShipInteriorPanel("ЯЩИК С ЛИЧНЫМИ ВЕЩАМИ", lines);
    }

    /// <summary>Собирает панель-отказ для запертого шлюза.</summary>
    public static ShipInteriorPanel BuildAirlockDeniedPanel()
    {
        return new ShipInteriorPanel(
            "ШЛЮЗ · ЗАПЕРТО",
            new[]
            {
                "Корабль в полёте: шлюз заблокирован автоматикой.",
                "Состыкуйтесь со станцией (G), и люк откроется.",
                string.Empty,
                "Стучать бесполезно. Проверено.",
            });
    }

    private static string Format1(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private static string FormatTime(double seconds)
    {
        int total = Math.Max(0, (int)Math.Ceiling(seconds - 1e-9));
        int minutes = total / 60;
        int remainder = total % 60;
        return minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + remainder.ToString("00", CultureInfo.InvariantCulture);
    }
}

/// <summary>Строка списка груза/предметов в панели терминала трюма.</summary>
/// <param name="Name">Отображаемое название.</param>
/// <param name="Quantity">Количество.</param>
public sealed record ShipInteriorCargoLine(string Name, int Quantity);

/// <summary>Данные для панели терминала трюма (из снимка симуляции).</summary>
/// <param name="Capacity">Вместимость трюма.</param>
/// <param name="ShipMass">Масса корабля.</param>
/// <param name="TradeCargo">Торговые товары.</param>
/// <param name="Items">Личные предметы в грузе.</param>
public sealed record ShipInteriorCargoInfo(
    int Capacity,
    double ShipMass,
    IReadOnlyList<ShipInteriorCargoLine> TradeCargo,
    IReadOnlyList<ShipInteriorCargoLine> Items);

/// <summary>Данные для панели инженерного пульта (из снимка симуляции).</summary>
/// <param name="Fuel">Топливо.</param>
/// <param name="ShipMass">Масса корабля.</param>
/// <param name="RemainingDeltaV">Оставшийся запас Δv, м/с.</param>
/// <param name="Speed">Скорость, а.е./с.</param>
/// <param name="Supercruise">Активен ли суперкруиз.</param>
/// <param name="DockedStation">Пристыкован ли корабль к станции.</param>
/// <param name="StationName">Название станции.</param>
/// <param name="Destroyed">Разрушен ли корабль.</param>
/// <param name="AutoNavActive">Активна ли автонавигация.</param>
/// <param name="Newtonian">Профиль Frontier6DOF (иначе ClassicElite).</param>
/// <param name="RunIndex">Номер смены (с нуля).</param>
/// <param name="RunTimeRemainingSeconds">Оставшееся время смены, секунды.</param>
public sealed record ShipInteriorEngineeringInfo(
    double Fuel,
    double ShipMass,
    double RemainingDeltaV,
    double Speed,
    bool Supercruise,
    bool DockedStation,
    string StationName,
    bool Destroyed,
    bool AutoNavActive,
    bool Newtonian,
    int RunIndex,
    double RunTimeRemainingSeconds);

/// <summary>Готовая текстовая панель интерьера (заголовок и строки).</summary>
/// <param name="Title">Заголовок панели.</param>
/// <param name="Lines">Строки содержимого.</param>
public sealed record ShipInteriorPanel(string Title, IReadOnlyList<string> Lines)
{
    /// <summary>Число строк содержимого.</summary>
    public int LineCount => Lines.Count;

    /// <summary>Максимально допустимая прокрутка (верхняя граница для <see cref="ShipInteriorModel.ScrollPanel"/>).</summary>
    public int MaxScroll => Math.Max(0, Lines.Count - ShipInteriorCatalog.PanelMaxVisibleLines);
}

/// <summary>
/// Чистое безопасное состояние прогулки по кораблю: открыта ли она, открыта ли панель,
/// прокрутка, всплывающее уведомление, затемнение отдыха и время. Без Godot-типов.
/// </summary>
public sealed class ShipInteriorModel
{
    private double _restElapsed;
    private double _restDuration;

    /// <summary>Открыта ли прогулка по кораблю.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Открыта ли информационная панель (терминал/пульт/койка/ящик/отказ шлюза).</summary>
    public bool PanelOpen { get; private set; }

    /// <summary>Открыта ли пауза поверх прогулки (Esc/B/Start в интерьере).</summary>
    public bool PauseOpen { get; private set; }

    /// <summary>Текущая панель или <see langword="null"/>.</summary>
    public ShipInteriorPanel? Panel { get; private set; }

    /// <summary>Смещение прокрутки панели в строках.</summary>
    public int PanelScroll { get; private set; }

    /// <summary>Текст всплывающего уведомления (пусто — нет уведомления).</summary>
    public string Toast { get; private set; } = string.Empty;

    /// <summary>Оставшееся время уведомления, секунды.</summary>
    public double ToastRemaining { get; private set; }

    /// <summary>Время с открытия прогулки, секунды.</summary>
    public double Elapsed { get; private set; }

    /// <summary>Прозрачность затемнения отдыха 0..1 (0 — нет затемнения).</summary>
    public double RestFade { get; private set; }

    /// <summary>Идёт ли сейчас короткий отдых (затемнение).</summary>
    public bool RestActive => _restElapsed < _restDuration;

    /// <summary>Сколько строк панели видно начиная с <see cref="PanelScroll"/>.</summary>
    public int VisibleLineCount
    {
        get
        {
            if (Panel is null)
            {
                return 0;
            }

            return Math.Min(ShipInteriorCatalog.PanelMaxVisibleLines, Math.Max(0, Panel.Lines.Count - PanelScroll));
        }
    }

    /// <summary>Открывает прогулку и сбрасывает панель/уведомления/отдых.</summary>
    public void Open()
    {
        IsOpen = true;
        PanelOpen = false;
        PauseOpen = false;
        Panel = null;
        PanelScroll = 0;
        Toast = string.Empty;
        ToastRemaining = 0.0;
        Elapsed = 0.0;
        _restElapsed = 0.0;
        _restDuration = 0.0;
        RestFade = 0.0;
    }

    /// <summary>Закрывает прогулку и всё её состояние.</summary>
    public void Close()
    {
        IsOpen = false;
        PanelOpen = false;
        PauseOpen = false;
        Panel = null;
        PanelScroll = 0;
        Toast = string.Empty;
        ToastRemaining = 0.0;
        _restElapsed = 0.0;
        _restDuration = 0.0;
        RestFade = 0.0;
    }

    /// <summary>Показывает уведомление на заданное время (по умолчанию <see cref="ShipInteriorCatalog.DefaultToastSeconds"/>).</summary>
    /// <param name="text">Текст уведомления.</param>
    /// <param name="seconds">Длительность, секунды.</param>
    public void ShowToast(string text, double seconds = ShipInteriorCatalog.DefaultToastSeconds)
    {
        Toast = text ?? string.Empty;
        ToastRemaining = string.IsNullOrEmpty(Toast) ? 0.0 : Math.Max(0.0, seconds);
    }

    /// <summary>Открывает панель; повторный вызов заменяет содержимое и сбрасывает прокрутку.</summary>
    /// <param name="panel">Панель.</param>
    public void OpenPanel(ShipInteriorPanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        Panel = panel;
        PanelOpen = true;
        PanelScroll = 0;
    }

    /// <summary>Закрывает панель.</summary>
    public void ClosePanel()
    {
        PanelOpen = false;
        Panel = null;
        PanelScroll = 0;
    }

    /// <summary>
    /// Открывает паузу поверх прогулки. Если была открыта информационная панель — она закрывается,
    /// чтобы модальные состояния не накладывались друг на друга.
    /// </summary>
    /// <returns><see langword="true"/>, если пауза открыта; <see langword="false"/>, если прогулка закрыта или пауза уже открыта.</returns>
    public bool OpenPause()
    {
        if (!IsOpen || PauseOpen)
        {
            return false;
        }

        if (PanelOpen)
        {
            ClosePanel();
        }

        PauseOpen = true;
        return true;
    }

    /// <summary>Закрывает паузу поверх прогулки, возвращая управление прогулке.</summary>
    public void ClosePause()
    {
        PauseOpen = false;
    }

    /// <summary>Прокручивает панель на заданное число строк с ограничением по краям.</summary>
    /// <param name="deltaLines">Сдвиг в строках (плюс — вниз).</param>
    public void ScrollPanel(int deltaLines)
    {
        if (!PanelOpen || Panel is null)
        {
            return;
        }

        PanelScroll = Math.Clamp(PanelScroll + deltaLines, 0, Panel.MaxScroll);
    }

    /// <summary>Запускает короткий отдых (плавное затемнение и возврат) без паузы симуляции.</summary>
    /// <param name="seconds">Длительность, секунды.</param>
    public void StartRest(double seconds = ShipInteriorCatalog.BunkRestSeconds)
    {
        _restDuration = Math.Max(0.05, seconds);
        _restElapsed = 0.0;
        RestFade = 0.0;
    }

    /// <summary>Продвигает таймеры модели на шаг кадра.</summary>
    /// <param name="delta">Шаг, секунды; неотрицательный, NaN/Infinity игнорируются.</param>
    public void Tick(double delta)
    {
        if (!double.IsFinite(delta) || delta <= 0.0)
        {
            return;
        }

        Elapsed += delta;
        if (ToastRemaining > 0.0)
        {
            ToastRemaining = Math.Max(0.0, ToastRemaining - delta);
            if (ToastRemaining <= 0.0)
            {
                Toast = string.Empty;
            }
        }

        if (_restElapsed < _restDuration)
        {
            _restElapsed = Math.Min(_restDuration, _restElapsed + delta);
            double t = _restElapsed / _restDuration;
            // Треугольная волна 0 → 1 → 0: мягко затемняет и возвращает кадр.
            RestFade = t < 0.5 ? t * 2.0 : (1.0 - t) * 2.0;
        }
        else
        {
            RestFade = 0.0;
        }
    }
}
