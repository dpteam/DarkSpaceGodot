using System;
using System.Globalization;
using DarkSpace.Core.UI;

namespace DarkSpace.Core.Pets;

/// <summary>Где карточка компаньона стоит в HUD бесшовного мира.</summary>
public enum PetHudPlacement
{
    /// <summary>Хаб станции: левая колонка между карточкой станции и баннером.</summary>
    Station = 0,

    /// <summary>Поверхность планеты: левая колонка над подсказкой взаимодействия.</summary>
    Surface = 1,
}

/// <summary>Строки карточки компаньона (нужны для проверки раскладки без движка).</summary>
public enum PetCompanionCardRow
{
    /// <summary>Имя питомца и настроение.</summary>
    Title = 0,

    /// <summary>Текущий режим (следовать/ждать/…).</summary>
    Mode = 1,

    /// <summary>Полосы здоровья и настроения.</summary>
    Bars = 2,

    /// <summary>Особая способность и запас еды.</summary>
    Status = 3,

    /// <summary>Постоянная строка горячих клавиш.</summary>
    Hotkeys = 4,

    /// <summary>Сообщение команды или подсказка призыва.</summary>
    Footer = 5,
}

/// <summary>
/// Геометрия HUD-карточки компаньона в логической сетке 640×480: рамка, строки и бюджеты ширины.
/// </summary>
/// <remarks>
/// <para>
/// Раньше карточка была 252×62 и складывала «особая · еда · горячие клавиши» в одну строку:
/// на 640×480 подсказка обрезалась до «F11 пит…», а сама карточка жила на CanvasLayer 23 —
/// выше панели аркады (20) — и висела поверх её доски дартса. Модель разводит раскладку по
/// строкам (статус, горячие клавиши, сообщение — отдельно), расширяет карточку и сажает её
/// в свободные зоны хаба/поверхности, чтобы её можно было проверить юнит-тестом.
/// </para>
/// <para>
/// Слой карточки — <see cref="HudLayerOrder.WorldHudCard"/>: выше фонового HUD мира, но ниже
/// онбординга (<see cref="HudLayerOrder.Onboarding"/>) и любой модалки
/// (<see cref="HudLayerOrder.StationModal"/> и выше). Поэтому панели аркады, диалога, рынка,
/// карты, паузы, настроек, путеводителя, фото и инвентаря всегда перекрывают карточку.
/// </para>
/// </remarks>
public static class PetCompanionHudLayout
{
    /// <summary>Ширина карточки (логические пиксели).</summary>
    public const float CardW = 300.0f;

    /// <summary>Высота карточки: пять текстовых строк и полосы потребностей.</summary>
    public const float CardH = 74.0f;

    /// <summary>Левый край карточки в хабе станции.</summary>
    public const float StationX = 8.0f;

    /// <summary>Верхний край карточки в хабе станции: ниже карточки станции, выше баннера.</summary>
    public const float StationY = 168.0f;

    /// <summary>Левый край карточки на поверхности планеты.</summary>
    public const float SurfaceX = 8.0f;

    /// <summary>Верхний край карточки на поверхности: ниже карточки онбординга.</summary>
    public const float SurfaceY = 246.0f;

    /// <summary>Отступ текста и полос от левого края карточки.</summary>
    public const float TextInsetX = 9.0f;

    /// <summary>Отступ от правого края карточки (подпись настроения прижата вправо).</summary>
    public const float TextInsetRight = 10.0f;

    /// <summary>Ширина правой колонки с подписью настроения.</summary>
    public const float MoodW = 84.0f;

    /// <summary>Зазор между именем и подписью настроения.</summary>
    public const float MoodGap = 4.0f;

    /// <summary>Ширина одной полосы потребности.</summary>
    public const float BarW = 132.0f;

    /// <summary>Высота полосы потребности.</summary>
    public const float BarH = 5.0f;

    /// <summary>Зазор между полосами здоровья и настроения.</summary>
    public const float BarGap = 9.0f;

    /// <summary>Оценка ширины глифа (доля от кегля) для бюджетов текста без движка.</summary>
    /// <remarks>
    /// Намеренно консервативно: реальный шрифт движка на кириллице уже этой оценки, поэтому
    /// тест «строка влезает» ловит обрезку раньше, чем игрок увидит «…» на карточке.
    /// </remarks>
    public const float GlyphWidthFactor = 0.62f;

    /// <summary>Кегль заголовка (имя питомца и настроение).</summary>
    public const int TitleFont = 11;

    /// <summary>Кегль строки режима.</summary>
    public const int BodyFont = 9;

    /// <summary>Кегль статуса, горячих клавиш и сообщения.</summary>
    public const int SmallFont = 8;

    /// <summary>Доступная ширина текста внутри карточки.</summary>
    public static float TextWidth => CardW - TextInsetX - TextInsetRight;

    /// <summary>Логический кадр HUD 640×480.</summary>
    public static PetLayoutRect Screen => new(0.0f, 0.0f, HudLayoutZones.DesignWidth, HudLayoutZones.DesignHeight);

    /// <summary>Рамка карточки для выбранного места.</summary>
    /// <param name="placement">Хаб станции или поверхность планеты.</param>
    /// <returns>Прямоугольник карточки в логической сетке.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если место неизвестно.</exception>
    public static PetLayoutRect Frame(PetHudPlacement placement) => placement switch
    {
        PetHudPlacement.Station => new PetLayoutRect(StationX, StationY, CardW, CardH),
        PetHudPlacement.Surface => new PetLayoutRect(SurfaceX, SurfaceY, CardW, CardH),
        _ => throw new ArgumentOutOfRangeException(nameof(placement), placement, "Неизвестное место карточки пета."),
    };

    /// <summary>Смещение базовой линии строки от верхнего края карточки.</summary>
    /// <param name="row">Строка карточки.</param>
    /// <returns>Смещение в логических пикселях.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если строка неизвестна.</exception>
    public static float Baseline(PetCompanionCardRow row) => row switch
    {
        PetCompanionCardRow.Title => 14.0f,
        PetCompanionCardRow.Mode => 27.0f,
        PetCompanionCardRow.Bars => 32.0f,
        PetCompanionCardRow.Status => 47.0f,
        PetCompanionCardRow.Hotkeys => 58.0f,
        PetCompanionCardRow.Footer => 69.0f,
        _ => throw new ArgumentOutOfRangeException(nameof(row), row, "Неизвестная строка карточки пета."),
    };

    /// <summary>Оценка ширины однострочного текста карточки.</summary>
    /// <param name="text">Текст (может быть пустым).</param>
    /// <param name="fontSize">Кегль.</param>
    /// <returns>Оценка ширины в логических пикселях.</returns>
    public static float EstimateWidth(string? text, int fontSize)
        => (text?.Length ?? 0) * fontSize * GlyphWidthFactor;

    /// <summary>Помещается ли строка целиком в доступную ширину карточки без «…».</summary>
    /// <param name="text">Текст (может быть пустым).</param>
    /// <param name="fontSize">Кегль.</param>
    /// <returns><see langword="true"/>, если обрезка не нужна.</returns>
    public static bool FitsSingleLine(string? text, int fontSize)
        => EstimateWidth(text, fontSize) <= TextWidth;
}

/// <summary>
/// Политика видимости HUD-карточки компаньона: карточка уступает любой модалке и панели.
/// </summary>
/// <remarks>
/// Чистая функция без движка: хост передаёт снимок состояния (есть ли данные, идёт ли
/// симуляция, открыта ли модалка/панель), а решение проверяется юнит-тестами. Именно так
/// закрывается регресс «карточка пета висит поверх панели аркады» и «после закрытия панели
/// карточка возвращается».
/// </remarks>
public static class PetCompanionHudPolicy
{
    /// <summary>
    /// Показывать ли карточку в текущем кадре.
    /// </summary>
    /// <param name="hasData">Есть что показывать (активный питомец или подсказка новичку).</param>
    /// <param name="simulating">Идёт ли симуляция хаба/прогулки (нет паузы, старта, меню).</param>
    /// <param name="modalOpen">Открыта ли любая модалка: аркада, диалог, рынок, карта, пауза, настройки, путеводитель, фото, инвентарь.</param>
    /// <param name="panelOpen">Открыта ли панель питомника.</param>
    /// <param name="appFocused">В фокусе ли окно приложения.</param>
    /// <returns><see langword="true"/>, если карточку можно рисовать.</returns>
    public static bool ShouldShowCard(
        bool hasData,
        bool simulating,
        bool modalOpen,
        bool panelOpen,
        bool appFocused = true)
        => hasData && simulating && appFocused && !modalOpen && !panelOpen;
}

/// <summary>
/// Тексты карточки компаньона: короткие строки под логическую сетку 640×480.
/// </summary>
/// <remarks>
/// Строки намеренно разведены по разным рядам карточки: «особая/еда» больше не соревнуется
/// за место с горячими клавишами, поэтому «F11 питомник» печатается целиком. Каждая строка
/// укладывается в <see cref="PetCompanionHudLayout.TextWidth"/> (проверяется тестом).
/// </remarks>
public static class PetCompanionHudText
{
    /// <summary>Подпись готовой особой способности.</summary>
    public const string SpecialReady = "ОСОБАЯ: готова";

    /// <summary>Строка «особая · еда» без горячих клавиш.</summary>
    /// <param name="specialReady">Готова ли особая способность.</param>
    /// <param name="special01">Остаток кулдауна 0…1 (используется, если способность не готова).</param>
    /// <param name="food">Запас еды.</param>
    /// <returns>Готовая строка статуса.</returns>
    public static string StatusLine(bool specialReady, double special01, int food)
    {
        double fraction = double.IsFinite(special01) ? Math.Clamp(special01, 0.0, 1.0) : 0.0;
        int percent = (int)Math.Round(fraction * 100.0, MidpointRounding.AwayFromZero);
        string special = specialReady
            ? SpecialReady
            : string.Create(CultureInfo.InvariantCulture, $"ОСОБАЯ: {percent}%");
        return string.Create(CultureInfo.InvariantCulture, $"{special} · ЕДА {Math.Max(0, food)}");
    }

    /// <summary>Постоянная строка горячих клавиш под текущее устройство.</summary>
    /// <param name="gamepad">Подсказки строятся под геймпад.</param>
    /// <returns>Строка горячих клавиш.</returns>
    public static string Hotkeys(bool gamepad)
        => gamepad ? "RB питомник" : "F10 команда · F11 питомник";

    /// <summary>Подсказка призыва/уборки (нижняя строка, если нет сообщения команды).</summary>
    /// <param name="gamepad">Подсказки строятся под геймпад.</param>
    /// <param name="summoned">Призван ли питомец.</param>
    /// <returns>Строка подсказки.</returns>
    public static string SummonHint(bool gamepad, bool summoned)
    {
        if (gamepad)
        {
            return summoned ? "X — убрать" : "X — вызвать";
        }

        return summoned ? "F8 — убрать" : "F8 — вызвать";
    }

    /// <summary>Горячие клавиши карточки-подсказки, пока питомца нет.</summary>
    /// <param name="gamepad">Подсказки строятся под геймпад.</param>
    /// <returns>Строка «где купить».</returns>
    public static string NoPetHotkeys(bool gamepad)
        => gamepad ? "RB питомник · Y магазин" : "F11 питомник · M магазин";
}