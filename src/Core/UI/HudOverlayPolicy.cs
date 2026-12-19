using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>
/// Класс HUD-оверлея в порядке возрастания приоритета отрисовки: базовый HUD, «атмосферные»
/// подсказки полёта/чата, затем полноэкранные панели и системные модалки.
/// </summary>
/// <remarks>
/// Значения намеренно разнесены по десяткам: между слоями можно добавлять новые виды, не
/// переставляя существующие. Сам порядок используют только политика и стек оверлеев —
/// конкретные узлы Godot остаются в своих сценах/слоях.
/// </remarks>
public enum HudOverlayKind
{
    /// <summary>Приборная панель/сканер полёта.</summary>
    ShipHud = 0,

    /// <summary>Постоянный HUD смены: квота, таймер и трекер контракта.</summary>
    RunHud = 1,

    /// <summary>Схема систем корабля и статусы подсистем.</summary>
    SystemsHud = 2,

    /// <summary>HUD прогулки по поверхности (подсказки, запас Oxygen/энергии).</summary>
    SurfaceHud = 3,

    /// <summary>Оверлей захода на посадку.</summary>
    LandingHud = 4,

    /// <summary>Эффекты варпа/портала под остальным HUD.</summary>
    FlightEffects = 5,

    /// <summary>Ведение цели («режим СДВГ») и маркер шага.</summary>
    Guidance = 10,

    /// <summary>Кооп-чат: компактная лента, ввод и панель активности.</summary>
    Chat = 11,

    /// <summary>Сетевой бейдж/панель экипажа «СЕТЬ · КОД · ХОСТ».</summary>
    NetworkBadge = 12,

    /// <summary>Пинг-маркеры экипажа.</summary>
    PingMarkers = 13,

    /// <summary>Маркеры диковинок космоса.</summary>
    CuriosityMarkers = 14,

    /// <summary>Тост достижения.</summary>
    AchievementToast = 15,

    /// <summary>Рынок/торговля.</summary>
    Market = 100,

    /// <summary>Доска контрактов.</summary>
    MissionBoard = 101,

    /// <summary>Бортовой компьютер.</summary>
    Computer = 102,

    /// <summary>Командная палитра.</summary>
    CommandPalette = 103,

    /// <summary>Инвентарь/экспедиция.</summary>
    Inventory = 104,

    /// <summary>Карта системы.</summary>
    SystemMap = 105,

    /// <summary>Карта мироздания.</summary>
    UniverseMap = 106,

    /// <summary>Пауза полёта/хаба.</summary>
    PauseMenu = 110,

    /// <summary>Настройки (звук/вид/управление) — дочерний экран паузы.</summary>
    Settings = 111,

    /// <summary>Экран достижений — дочерний экран паузы.</summary>
    Achievements = 112,

    /// <summary>Экран розыска — дочерний экран паузы.</summary>
    Wanted = 113,

    /// <summary>Панель слотов сохранения/загрузки — дочерний экран паузы.</summary>
    SaveSlots = 114,

    /// <summary>«Путеводитель» — дочерний экран паузы или самостоятельная модалка.</summary>
    Guide = 115,

    /// <summary>Колесо эмоций.</summary>
    EmoteWheel = 116,

    /// <summary>Колесо кооп-пингов.</summary>
    PingWheel = 117,

    /// <summary>«Полётный лист» (итоги смены).</summary>
    RunSummary = 118,

    /// <summary>3D-хаб станции поверх пристыкованного полёта.</summary>
    DockedHub = 119,

    /// <summary>Прогулка внутри корабля.</summary>
    ShipInterior = 120,

    /// <summary>Фоторежим.</summary>
    PhotoMode = 121,

    /// <summary>Диагностический журнал (F3): отладочная модалка поверх HUD и панелей.</summary>
    Diagnostics = 122,

    /// <summary>Дневник пилота (U): записи рейса, заметки, поиск и сводка смены.</summary>
    Diary = 123,

    /// <summary>Модальная панель диалога NPC в хабе станции (перекрывает ambient HUD хаба).</summary>
    Dialogue = 124,

    /// <summary>Модалка потери связи/закрытия комнаты — выше остальных панелей.</summary>
    DisconnectModal = 130,
}

/// <summary>
/// Чистая политика приоритета HUD-оверлеев: что считается модальной панелью, что — фоновым
/// HUD, и что разрешено рисовать при открытом стеке оверлеев.
/// </summary>
/// <remarks>
/// Политика не знает о Godot: <c>SystemFlightView</c> и меню только передают ей набор
/// открытых панелей. Это позволяет тестировать правила без запуска движка и не дублировать
/// условия «чат/тост/пинг не должны лезть поверх путеводителя» по десяткам панелей.
/// </remarks>
public static class HudOverlayPolicy
{
    /// <summary>Фоновый HUD, который живёт в обычном полёте и не является панелью.</summary>
    /// <param name="kind">Класс оверлея.</param>
    /// <returns><see langword="true"/> для ведения, чата, сетевого бейджа, пингов, диковинок и тостов.</returns>
    public static bool IsAmbient(HudOverlayKind kind) => kind switch
    {
        HudOverlayKind.Guidance
            or HudOverlayKind.Chat
            or HudOverlayKind.NetworkBadge
            or HudOverlayKind.PingMarkers
            or HudOverlayKind.CuriosityMarkers
            or HudOverlayKind.AchievementToast => true,
        _ => false,
    };

    /// <summary>Полноэкранная/модальная панель, которой принадлежит ввод и верхний слой отрисовки.</summary>
    /// <param name="kind">Класс оверлея.</param>
    /// <returns><see langword="true"/> для всех панелей, системных экранов и модалок.</returns>
    public static bool IsModal(HudOverlayKind kind) => kind switch
    {
        HudOverlayKind.Market
            or HudOverlayKind.MissionBoard
            or HudOverlayKind.Computer
            or HudOverlayKind.CommandPalette
            or HudOverlayKind.Inventory
            or HudOverlayKind.SystemMap
            or HudOverlayKind.UniverseMap
            or HudOverlayKind.Achievements
            or HudOverlayKind.Wanted
            or HudOverlayKind.SaveSlots
            or HudOverlayKind.Settings
            or HudOverlayKind.Guide
            or HudOverlayKind.EmoteWheel
            or HudOverlayKind.PingWheel
            or HudOverlayKind.PauseMenu
            or HudOverlayKind.RunSummary
            or HudOverlayKind.DockedHub
            or HudOverlayKind.ShipInterior
            or HudOverlayKind.PhotoMode
            or HudOverlayKind.Diagnostics
            or HudOverlayKind.Diary
            or HudOverlayKind.Dialogue
            or HudOverlayKind.DisconnectModal => true,
        _ => false,
    };

    /// <summary>
    /// Затеняет ли оверлей фоновый HUD (ведение, пинги, тост, сетевой бейдж). Развёрнутый чат
    /// тоже затеняет фон, но сам остаётся видимым — его рисует <see cref="CrewChromeVisible"/>.
    /// </summary>
    /// <param name="kind">Класс оверлея.</param>
    /// <returns><see langword="true"/> для модальных панелей и развёрнутого чата.</returns>
    public static bool BlocksBackgroundHud(HudOverlayKind kind)
        => IsModal(kind) || kind == HudOverlayKind.Chat;

    /// <summary>Порядок отрисовки: большее значение рисуется выше.</summary>
    /// <param name="kind">Класс оверлея.</param>
    /// <returns>Числовой приоритет из <see cref="HudOverlayKind"/>.</returns>
    public static int DrawPriority(HudOverlayKind kind) => (int)kind;

    /// <summary>Можно ли рисовать фоновый HUD при текущем стеке оверлеев.</summary>
    /// <param name="stack">Стек открытых оверлеев (не <see langword="null"/>).</param>
    /// <returns><see langword="false"/>, если открыта панель или развёрнутый чат.</returns>
    public static bool AmbientHudVisible(OverlayStackModel stack) => !stack.BlocksBackgroundHud;

    /// <summary>Можно ли показывать тост достижения (он не должен перекрывать панель/чат).</summary>
    /// <param name="stack">Стек открытых оверлеев (не <see langword="null"/>).</param>
    /// <returns><see langword="false"/>, если открыта панель или развёрнутый чат.</returns>
    public static bool AchievementToastVisible(OverlayStackModel stack) => !stack.BlocksBackgroundHud;

    /// <summary>
    /// Видима ли компактная строка чата и сетевая панель экипажа. Развёрнутый чат сам является
    /// фоном для панелей, поэтому скрывается только настоящей модалкой.
    /// </summary>
    /// <param name="stack">Стек открытых оверлеев (не <see langword="null"/>).</param>
    /// <returns><see langword="false"/> при открытой модальной панели.</returns>
    public static bool CrewChromeVisible(OverlayStackModel stack) => !stack.HasModal;

    /// <summary>Можно ли рисовать ведение, пинги и маркеры диковинок.</summary>
    /// <param name="stack">Стек открытых оверлеев (не <see langword="null"/>).</param>
    /// <returns><see langword="false"/>, если открыта панель или развёрнутый чат.</returns>
    public static bool FlightMarkersVisible(OverlayStackModel stack) => !stack.BlocksBackgroundHud;

    /// <summary>
    /// Совпадает ли цель ведения/навигации с выбранной целью корабля. Второй маркер и вторая
    /// подпись дистанции для той же цели — дубль: её уже рисует ShipHud.
    /// </summary>
    /// <param name="selectedBodyIndex">Индекс выбранной цели в снимке (станция — служебный индекс).</param>
    /// <param name="destinationIsStation">Цель ведения/навигации — станция.</param>
    /// <param name="destinationBodyIndex">Индекс тела назначения (для станции не используется).</param>
    /// <param name="stationTargetIndex">Служебный индекс станции в снимке.</param>
    /// <returns><see langword="true"/>, если оба маркера указывают на одну и ту же цель.</returns>
    public static bool IsSameSelectedTarget(
        int selectedBodyIndex,
        bool destinationIsStation,
        int destinationBodyIndex,
        int stationTargetIndex)
        => destinationIsStation
            ? selectedBodyIndex == stationTargetIndex
            : selectedBodyIndex >= 0 && destinationBodyIndex == selectedBodyIndex;
}

/// <summary>
/// Упорядоченный стек открытых HUD-оверлеев. Верхний элемент — самый приоритетный по
/// <see cref="HudOverlayPolicy.DrawPriority"/>; дубликаты не накапливаются.
/// </summary>
/// <remarks>
/// Модель чистая: не зависит от Godot и не выделяет память сверх списка. Вызывающий код
/// синхронизирует её с фактическими флагами панелей (в полёте — раз в кадр) и спрашивает
/// <see cref="HasModal"/>/<see cref="BlocksBackgroundHud"/>, а не пересчитывает условия сам.
/// </remarks>
public sealed class OverlayStackModel
{
    private readonly List<HudOverlayKind> _open = new();

    /// <summary>Сколько оверлеев сейчас в стеке.</summary>
    public int Count => _open.Count;

    /// <summary>Открытые оверлеи в порядке возрастания приоритета (последний — верхний).</summary>
    public IReadOnlyList<HudOverlayKind> Open => _open;

    /// <summary>Самый приоритетный открытый оверлей или <see langword="null"/> для пустого стека.</summary>
    public HudOverlayKind? Top => _open.Count == 0 ? null : _open[^1];

    /// <summary>Открыта ли хотя бы одна полноэкранная/модальная панель.</summary>
    public bool HasModal
    {
        get
        {
            for (int i = 0; i < _open.Count; i++)
            {
                if (HudOverlayPolicy.IsModal(_open[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Нужно ли прятать фоновый HUD (панель или развёрнутый чат уже открыты).</summary>
    public bool BlocksBackgroundHud
    {
        get
        {
            for (int i = 0; i < _open.Count; i++)
            {
                if (HudOverlayPolicy.BlocksBackgroundHud(_open[i]))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Открыт ли указанный оверлей.</summary>
    /// <param name="kind">Класс оверлея.</param>
    /// <returns><see langword="true"/>, если он есть в стеке.</returns>
    public bool IsOpen(HudOverlayKind kind) => _open.Contains(kind);

    /// <summary>
    /// Добавляет оверлей с сохранением порядка приоритета. Повторный <c>Push</c> не создаёт
    /// дубликат, а переставляет оверлей на его приоритетное место.
    /// </summary>
    /// <param name="kind">Класс оверлея.</param>
    /// <returns><see langword="true"/>, если стек изменился.</returns>
    public bool Push(HudOverlayKind kind)
    {
        int current = _open.IndexOf(kind);
        if (current >= 0 && current == _open.Count - 1)
        {
            return false;
        }

        if (current >= 0)
        {
            _open.RemoveAt(current);
        }

        InsertByPriority(kind);
        return true;
    }

    /// <summary>Убирает оверлей из стека, если он открыт.</summary>
    /// <param name="kind">Класс оверлея.</param>
    /// <returns><see langword="true"/>, если стек изменился.</returns>
    public bool Remove(HudOverlayKind kind) => _open.Remove(kind);

    /// <summary>
    /// Полностью заменяет стек переданным набором (для синхронизации с флагами UI).
    /// Порядок входа не важен: стек сортируется по приоритету, дубликаты отбрасываются.
    /// </summary>
    /// <param name="kinds">Открытые оверлеи; может быть пустым.</param>
    /// <remarks>
    /// Не передавайте сюда <see cref="Open"/> самого стека — буфер должен быть отдельным.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="kinds"/> равен <see langword="null"/>.</exception>
    public void SetOpen(IReadOnlyList<HudOverlayKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(kinds);

        _open.Clear();
        for (int i = 0; i < kinds.Count; i++)
        {
            HudOverlayKind kind = kinds[i];
            if (!_open.Contains(kind))
            {
                InsertByPriority(kind);
            }
        }
    }

    /// <summary>Очищает стек (например, при смене сцены или выходе в меню).</summary>
    public void Clear() => _open.Clear();

    private void InsertByPriority(HudOverlayKind kind)
    {
        int priority = HudOverlayPolicy.DrawPriority(kind);
        int index = _open.Count;
        for (int i = 0; i < _open.Count; i++)
        {
            if (HudOverlayPolicy.DrawPriority(_open[i]) > priority)
            {
                index = i;
                break;
            }
        }

        _open.Insert(index, kind);
    }
}