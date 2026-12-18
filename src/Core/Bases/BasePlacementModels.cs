using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Bases;

/// <summary>Клетка сетки участка базы (X — колонка, Y — секция).</summary>
/// <param name="X">Колонка сетки (≥ 0).</param>
/// <param name="Y">Секция/ряд сетки (≥ 0).</param>
public readonly record struct BaseGridCell(int X, int Y);

/// <summary>Прямоугольный футпринт модуля до поворота и с учётом поворота.</summary>
/// <param name="Width">Ширина без поворота, клетки.</param>
/// <param name="Height">Высота без поворота, клетки.</param>
/// <param name="Rotation">Поворот по часовой стрелке.</param>
public readonly record struct BaseFootprint(int Width, int Height, BaseRotation Rotation)
{
    /// <summary>Ширина после поворота, клетки.</summary>
    public int RotatedWidth => IsQuarterTurn ? Height : Width;

    /// <summary>Высота после поворота, клетки.</summary>
    public int RotatedHeight => IsQuarterTurn ? Width : Height;

    /// <summary>Число клеток футпринта.</summary>
    public int CellCount => Math.Max(1, RotatedWidth) * Math.Max(1, RotatedHeight);

    /// <summary>Поворот на 90/270 градусов меняет ширину и высоту местами.</summary>
    public bool IsQuarterTurn => Rotation == BaseRotation.Deg90 || Rotation == BaseRotation.Deg270;

    /// <summary>Возвращает клетки футпринта для якоря (верхний левый угол после поворота).</summary>
    /// <param name="anchorX">X якорной клетки.</param>
    /// <param name="anchorY">Y якорной клетки.</param>
    /// <param name="gridWidth">Ширина сетки участка.</param>
    /// <param name="gridHeight">Высота сетки участка.</param>
    /// <param name="buffer">Буфер под клетки (минимум <see cref="BasePlacementRules.MaxFootprintCells"/>).</param>
    /// <param name="count">Число записанных клеток.</param>
    /// <returns><see langword="true"/>, если футпринт целиком помещается в сетку.</returns>
    public bool TryGetCells(
        int anchorX,
        int anchorY,
        int gridWidth,
        int gridHeight,
        Span<BaseGridCell> buffer,
        out int count)
    {
        count = 0;
        int width = RotatedWidth;
        int height = RotatedHeight;
        if (width <= 0 || height <= 0 || anchorX < 0 || anchorY < 0)
        {
            return false;
        }

        if (anchorX + width > gridWidth || anchorY + height > gridHeight)
        {
            return false;
        }

        if (buffer.Length < width * height)
        {
            return false;
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                buffer[count++] = new BaseGridCell(anchorX + x, anchorY + y);
            }
        }

        return true;
    }
}

/// <summary>Размещённый модуль: якорный слот, тип, тир и поворот.</summary>
/// <param name="AnchorSlot">Индекс якорного слота на участке.</param>
/// <param name="Type">Тип модуля.</param>
/// <param name="Tier">Тир 1..3.</param>
/// <param name="Rotation">Поворот футпринта.</param>
public sealed record BasePlacementEntry(
    int AnchorSlot,
    BaseModuleType Type,
    int Tier,
    BaseRotation Rotation);

/// <summary>Заявка на размещение модуля (призрак в редакторе).</summary>
/// <param name="AnchorSlot">Индекс якорного слота.</param>
/// <param name="Type">Тип модуля.</param>
/// <param name="Tier">Тир 1..3.</param>
/// <param name="Rotation">Поворот футпринта.</param>
public sealed record BasePlacementCandidate(
    int AnchorSlot,
    BaseModuleType Type,
    int Tier = 1,
    BaseRotation Rotation = BaseRotation.Deg0);

/// <summary>Строка каталога строительства: определение, футпринт, лимит, стоимость и доступность.</summary>
/// <param name="Definition">Определение модуля из <see cref="BaseCatalog"/>.</param>
/// <param name="Footprint">Футпринт без поворота.</param>
/// <param name="MaxSlopeDegrees">Допустимый уклон грунта, градусы.</param>
/// <param name="ExistingCount">Сколько таких модулей уже стоит на базе.</param>
/// <param name="AtLimit">Достигнут лимит типа на базе.</param>
/// <param name="SiteCompatible">Совместим ли модуль с площадкой.</param>
/// <param name="RequiresOxygen">Нужна ли модулю связь с источником кислорода.</param>
/// <param name="ProvidesOxygen">Является ли модуль источником кислорода.</param>
/// <param name="TotalCostUnits">Суммарное количество единиц ресурсов в стоимости.</param>
/// <param name="Cost">Список статей стоимости.</param>
public sealed record BaseBuildOption(
    BaseModuleDefinition Definition,
    BaseFootprint Footprint,
    double MaxSlopeDegrees,
    int ExistingCount,
    bool AtLimit,
    bool SiteCompatible,
    bool RequiresOxygen,
    bool ProvidesOxygen,
    int TotalCostUnits,
    IReadOnlyList<BaseResourceCost> Cost)
{
    /// <summary>Можно ли предложить модуль сейчас (совместим и не превышен лимит).</summary>
    public bool Available => SiteCompatible && !AtLimit;
}

/// <summary>Проблема предпросмотра размещения; блокирующая или предупреждение.</summary>
/// <param name="Code">Код причины.</param>
/// <param name="Message">Русский текст.</param>
/// <param name="Blocking">Блокирует ли проблема подтверждение.</param>
public sealed record BasePlacementIssue(
    BasePlacementErrorCode Code,
    string Message,
    bool Blocking);

/// <summary>Полный предпросмотр размещения модуля (призрак, ссылки, стоимость, проблемы).</summary>
/// <param name="CanBuild">Можно ли подтвердить размещение.</param>
/// <param name="Code">Код первой блокирующей проблемы (или <see cref="BasePlacementErrorCode.None"/>).</param>
/// <param name="Message">Текст первой блокирующей проблемы.</param>
/// <param name="Type">Тип модуля.</param>
/// <param name="Tier">Тир.</param>
/// <param name="AnchorSlot">Якорный слот.</param>
/// <param name="Rotation">Поворот.</param>
/// <param name="Cells">Клетки футпринта (пусто, если вне сетки).</param>
/// <param name="MaxSlopeDegrees">Максимальный уклон под футпринтом, градусы.</param>
/// <param name="SlopeLimitDegrees">Допуск модуля, градусы.</param>
/// <param name="PowerLinked">Есть ли путь питания до генератора.</param>
/// <param name="OxygenLinked">Есть ли путь кислорода до источника.</param>
/// <param name="RequiresOxygen">Требуется ли кислородная связь.</param>
/// <param name="PowerSourceSlot">Слот ближайшего/доступного генератора или −1.</param>
/// <param name="OxygenSourceSlot">Слот источника кислорода или −1.</param>
/// <param name="Cost">Стоимость постройки.</param>
/// <param name="MissingItemId">Первый нехватающий предмет или −1.</param>
/// <param name="MissingCount">Сколько единиц не хватает.</param>
/// <param name="Issues">Все проблемы (блокирующие и предупреждения).</param>
public sealed record BasePlacementPreview(
    bool CanBuild,
    BasePlacementErrorCode Code,
    string Message,
    BaseModuleType Type,
    int Tier,
    int AnchorSlot,
    BaseRotation Rotation,
    IReadOnlyList<BaseGridCell> Cells,
    double MaxSlopeDegrees,
    double SlopeLimitDegrees,
    bool PowerLinked,
    bool OxygenLinked,
    bool RequiresOxygen,
    int PowerSourceSlot,
    int OxygenSourceSlot,
    IReadOnlyList<BaseResourceCost> Cost,
    int MissingItemId,
    int MissingCount,
    IReadOnlyList<BasePlacementIssue> Issues)
{
    /// <summary>Есть ли несмертельные предупреждения.</summary>
    public bool HasWarnings
    {
        get
        {
            for (int i = 0; i < Issues.Count; i++)
            {
                if (!Issues[i].Blocking)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Создаёт пустой предпросмотр без данных (до привязки базы).</summary>
    /// <param name="message">Причина.</param>
    public static BasePlacementPreview Empty(string message) => new(
        false,
        BasePlacementErrorCode.InvalidParameter,
        message,
        BaseModuleType.Generator,
        1,
        -1,
        BaseRotation.Deg0,
        Array.Empty<BaseGridCell>(),
        0.0,
        0.0,
        false,
        false,
        false,
        -1,
        -1,
        Array.Empty<BaseResourceCost>(),
        -1,
        0,
        new[] { new BasePlacementIssue(BasePlacementErrorCode.InvalidParameter, message, true) });
}

/// <summary>Результат операции размещения/сноса/апгрейда модуля базы.</summary>
/// <param name="Success">Успешна ли операция.</param>
/// <param name="Code">Код причины.</param>
/// <param name="Message">Русский текст (пусто при успехе).</param>
/// <param name="Preview">Предпросмотр (для сноса/апгрейда заполнен минимально).</param>
/// <param name="SlotIndex">Затронутый слот или −1.</param>
public sealed record BasePlacementActionResult(
    bool Success,
    BasePlacementErrorCode Code,
    string Message,
    BasePlacementPreview Preview,
    int SlotIndex)
{
    /// <summary>Создаёт успешный результат.</summary>
    /// <param name="preview">Предпросмотр операции.</param>
    /// <param name="slotIndex">Затронутый слот.</param>
    public static BasePlacementActionResult Ok(BasePlacementPreview preview, int slotIndex)
        => new(true, BasePlacementErrorCode.None, string.Empty, preview, slotIndex);

    /// <summary>Создаёт отказ.</summary>
    /// <param name="code">Код причины.</param>
    /// <param name="message">Русский текст.</param>
    /// <param name="preview">Предпросмотр или пустой.</param>
    /// <param name="slotIndex">Затронутый слот или −1.</param>
    public static BasePlacementActionResult Fail(
        BasePlacementErrorCode code,
        string message,
        BasePlacementPreview? preview = null,
        int slotIndex = -1)
        => new(false, code, message, preview ?? BasePlacementPreview.Empty(message), slotIndex);
}

/// <summary>Русские тексты отказов редактора базы.</summary>
public static class BasePlacementMessages
{
    /// <summary>Отказ «футпринт вне сетки».</summary>
    /// <param name="type">Тип модуля.</param>
    public static string OutOfBounds(BaseModuleDefinition type)
        => string.Create(CultureInfo.InvariantCulture, $"Модуль «{type.Name}» не помещается на сетке участка: выберите другую клетку или поворот.");

    /// <summary>Отказ «клетки заняты».</summary>
    /// <param name="x">Колонка.</param>
    /// <param name="y">Секция.</param>
    public static string Collision(int x, int y)
        => string.Create(CultureInfo.InvariantCulture, $"Клетка ({x}; {y}) занята: модули не могут пересекаться.");

    /// <summary>Отказ «слишком крутой уклон».</summary>
    /// <param name="slope">Фактический уклон.</param>
    /// <param name="limit">Допуск.</param>
    public static string SlopeTooSteep(double slope, double limit)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"Уклон грунта {slope:0.0}° превышает допуск {limit:0.0}°: нужна ровная площадка.");

    /// <summary>Отказ «нет питания».</summary>
    public const string NoPowerLink = "Нет энергетической связи с работающим генератором: поставьте генератор рядом или постройте линию модулей.";

    /// <summary>Отказ «нет кислорода».</summary>
    public const string NoOxygenLink = "Нет связи с источником кислорода: нужна оранжерея или жилой блок Mk-II/III в одной сети.";

    /// <summary>Предупреждение «дефицит энергии после постройки».</summary>
    /// <param name="deficit">Дефицит, ед.</param>
    public static string PowerDeficit(double deficit)
        => string.Create(CultureInfo.InvariantCulture, $"После постройки энергии не хватит на {deficit:0} ед.: часть модулей останется без питания.");

    /// <summary>Предупреждение «кислородная сеть пока не нужна» (космическая база).</summary>
    public const string OxygenNotRequired = "Космическая база: кислородная сеть не требуется, отсеки герметичны.";
}