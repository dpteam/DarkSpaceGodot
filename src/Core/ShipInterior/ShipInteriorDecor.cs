using System;
using System.Collections.Generic;

namespace DarkSpace.Core.ShipInterior;

/// <summary>Ось стены с дверным проёмом.</summary>
public enum ShipInteriorWallAxis
{
    /// <summary>Стена перпендикулярна Z (плоскость <c>z = const</c>), проём тянется вдоль X.</summary>
    AcrossX,

    /// <summary>Стена перпендикулярна X (плоскость <c>x = const</c>), проём тянется вдоль Z.</summary>
    AcrossZ,
}

/// <summary>Дверной проём между двумя отсеками с параметрами рамы и парковки створок.</summary>
/// <param name="Id">Стабильный идентификатор проёма.</param>
/// <param name="FromRoomId">Идентификатор отсека с одной стороны.</param>
/// <param name="ToRoomId">Идентификатор отсека с другой стороны.</param>
/// <param name="Axis">Ось стены: <see cref="ShipInteriorWallAxis.AcrossX"/> — плоскость z=const, иначе x=const.</param>
/// <param name="Plane">Координата плоскости стены (z или x), метры.</param>
/// <param name="OpeningMin">Минимальная координата проёма вдоль стены, метры.</param>
/// <param name="OpeningMax">Максимальная координата проёма вдоль стены, метры.</param>
/// <param name="OpeningTop">Верх проёма (высота), метры.</param>
/// <param name="LeafSide">Сторона стены, где «припаркованы» открытые створки: +1 или -1.</param>
/// <param name="LeafWidth">Ширина каждой открытой створки вдоль стены, метры.</param>
public sealed record ShipInteriorDoorway(
    string Id,
    string FromRoomId,
    string ToRoomId,
    ShipInteriorWallAxis Axis,
    float Plane,
    float OpeningMin,
    float OpeningMax,
    float OpeningTop,
    float LeafSide,
    float LeafWidth);

/// <summary>Стиль декоративной линии/трубы (цвет назначает слой представления).</summary>
public enum ShipInteriorLineStyle
{
    /// <summary>Светлый металл корпуса.</summary>
    HullLight,

    /// <summary>Циановая труба/жила.</summary>
    CyanPipe,

    /// <summary>Ржаво-красная труба реактора.</summary>
    RustPipe,

    /// <summary>Тёмно-бирюзовая труба реактора.</summary>
    TealPipe,

    /// <summary>Оранжевая направляющая на полу.</summary>
    OrangeGuide,

    /// <summary>Циановая направляющая на полу.</summary>
    CyanGuide,

    /// <summary>Синяя полоса на стене коридора.</summary>
    TrimBlue,
}

/// <summary>Прямоугольная декоративная линия/труба/провод в локальных координатах интерьера.</summary>
/// <param name="Id">Стабильный идентификатор.</param>
/// <param name="X">Центр по X, метры.</param>
/// <param name="Y">Центр по Y, метры.</param>
/// <param name="Z">Центр по Z, метры.</param>
/// <param name="SizeX">Размер по X, метры.</param>
/// <param name="SizeY">Размер по Y, метры.</param>
/// <param name="SizeZ">Размер по Z, метры.</param>
/// <param name="Style">Стиль/цвет линии.</param>
public sealed record ShipInteriorLine(
    string Id,
    float X,
    float Y,
    float Z,
    float SizeX,
    float SizeY,
    float SizeZ,
    ShipInteriorLineStyle Style);

/// <summary>Стиль/цвет объёмной таблички (Label3D).</summary>
public enum ShipInteriorLabelStyle
{
    /// <summary>Циан (кокпит, реактор, пульт).</summary>
    Cyan,

    /// <summary>Янтарный (кубрик/кокпит-дверь).</summary>
    Amber,

    /// <summary>Оранжевый (трюм).</summary>
    Orange,

    /// <summary>Зелёный (шлюз).</summary>
    Green,

    /// <summary>Тёплый (записка в кубрике).</summary>
    Warm,

    /// <summary>Тёмный (надпись на ящике).</summary>
    Dark,
}

/// <summary>Размещение объёмной таблички в интерьере.</summary>
/// <param name="Id">Стабильный идентификатор/имя узла.</param>
/// <param name="Text">Текст таблички.</param>
/// <param name="X">Центр по X, метры.</param>
/// <param name="Y">Центр по Y, метры.</param>
/// <param name="Z">Центр по Z, метры.</param>
/// <param name="YawDegrees">Поворот вокруг Y, градусы (0 — лицом в +Z).</param>
/// <param name="FontSize">Размер шрифта Label3D.</param>
/// <param name="PixelSize">PixelSize Label3D.</param>
/// <param name="Style">Стиль/цвет.</param>
public sealed record ShipInteriorLabel(
    string Id,
    string Text,
    float X,
    float Y,
    float Z,
    float YawDegrees,
    int FontSize,
    float PixelSize,
    ShipInteriorLabelStyle Style);

/// <summary>Осевой AABB в локальных координатах интерьера (для проверок пересечений).</summary>
/// <param name="MinX">Минимум X.</param>
/// <param name="MaxX">Максимум X.</param>
/// <param name="MinY">Минимум Y.</param>
/// <param name="MaxY">Максимум Y.</param>
/// <param name="MinZ">Минимум Z.</param>
/// <param name="MaxZ">Максимум Z.</param>
public readonly record struct ShipInteriorBounds(
    float MinX,
    float MaxX,
    float MinY,
    float MaxY,
    float MinZ,
    float MaxZ)
{
    /// <summary>Строит AABB по центру и размеру.</summary>
    /// <param name="x">Центр X.</param>
    /// <param name="y">Центр Y.</param>
    /// <param name="z">Центр Z.</param>
    /// <param name="sizeX">Размер X.</param>
    /// <param name="sizeY">Размер Y.</param>
    /// <param name="sizeZ">Размер Z.</param>
    public static ShipInteriorBounds FromCenterSize(float x, float y, float z, float sizeX, float sizeY, float sizeZ)
        => new(
            x - (sizeX * 0.5f),
            x + (sizeX * 0.5f),
            y - (sizeY * 0.5f),
            y + (sizeY * 0.5f),
            z - (sizeZ * 0.5f),
            z + (sizeZ * 0.5f));

    /// <summary>Пересекаются ли два AABB (с необязательным зазором).</summary>
    /// <param name="other">Второй AABB.</param>
    /// <param name="margin">Дополнительный зазор; 0 — строгое пересечение объёмов.</param>
    public bool Intersects(ShipInteriorBounds other, float margin = 0.0f)
        => MinX < other.MaxX + margin && MaxX > other.MinX - margin
            && MinY < other.MaxY + margin && MaxY > other.MinY - margin
            && MinZ < other.MaxZ + margin && MaxZ > other.MinZ - margin;
}

/// <summary>
/// Чистый каталог декоративной разметки интерьера: дверные проёмы (рамы и створки),
/// провода/трубы/линии и таблички. Геометрия <c>ShipInteriorView</c> строится по этим данным,
/// а unit-тесты проверяют, что линии не перекрывают таблички и у всех отсеков есть двери.
/// </summary>
public static class ShipInteriorDecorCatalog
{
    /// <summary>Толщина стен интерьера, метры (совпадает с <c>ShipInteriorView.WallThickness</c>).</summary>
    public const float WallThickness = 0.22f;

    /// <summary>Ширина элементов дверной рамы (стоек/перекладины), метры.</summary>
    public const float FrameWidth = 0.10f;

    /// <summary>Глубина дверной рамы по нормали к стене, метры.</summary>
    public const float FrameDepth = 0.28f;

    /// <summary>Толщина пакета створки, метры.</summary>
    public const float LeafThickness = 0.06f;

    /// <summary>Зазор створки от поверхности стены (чтобы не пересекать стену/полосу), метры.</summary>
    public const float LeafWallClearance = 0.04f;

    /// <summary>Толщина плоской таблички для AABB-проверок, метры.</summary>
    public const float LabelThickness = 0.03f;

    private static readonly ShipInteriorDoorway[] DoorwayEntries =
    {
        new("cockpit_corridor", "cockpit", "corridor", ShipInteriorWallAxis.AcrossX, -4.0f, -1.0f, 1.0f, 2.1f, -1.0f, 0.85f),
        new("corridor_crew", "corridor", "crew_quarters", ShipInteriorWallAxis.AcrossZ, -1.0f, -3.1f, -1.3f, 2.1f, 1.0f, 0.78f),
        new("corridor_cargo", "corridor", "cargo_hold", ShipInteriorWallAxis.AcrossZ, 1.0f, -3.1f, -1.3f, 2.1f, -1.0f, 0.78f),
        new("corridor_engineering", "corridor", "engineering", ShipInteriorWallAxis.AcrossZ, 1.0f, 1.1f, 2.9f, 2.1f, -1.0f, 0.78f),
        new("corridor_airlock", "corridor", "airlock", ShipInteriorWallAxis.AcrossX, 4.2f, -0.85f, 0.85f, 2.1f, 1.0f, 0.54f),
    };

    private static readonly ShipInteriorLine[] LineEntries =
    {
        // Потолочные трубы коридора уведены к потолку и от стен с табличками (x ±0.83, y 2.32).
        new("corridor_pipe_a", -0.62f, 2.49f, 0.0f, 0.10f, 0.10f, 7.60f, ShipInteriorLineStyle.HullLight),
        new("corridor_pipe_b", -0.50f, 2.49f, 0.0f, 0.06f, 0.06f, 7.60f, ShipInteriorLineStyle.CyanPipe),
        new("corridor_pipe_c", 0.62f, 2.49f, 0.0f, 0.10f, 0.10f, 7.60f, ShipInteriorLineStyle.HullLight),
        new("corridor_trim_l_a", -0.88f, 1.18f, -3.60f, 0.02f, 0.07f, 0.80f, ShipInteriorLineStyle.TrimBlue),
        new("corridor_trim_l_b", -0.88f, 1.18f, 1.42f, 0.02f, 0.07f, 5.24f, ShipInteriorLineStyle.TrimBlue),
        new("corridor_trim_r_a", 0.88f, 1.18f, -3.60f, 0.02f, 0.07f, 0.80f, ShipInteriorLineStyle.TrimBlue),
        new("corridor_trim_r_b", 0.88f, 1.18f, -0.10f, 0.02f, 0.07f, 2.20f, ShipInteriorLineStyle.TrimBlue),
        new("corridor_trim_r_c", 0.88f, 1.18f, 3.52f, 0.02f, 0.07f, 1.06f, ShipInteriorLineStyle.TrimBlue),
        new("corridor_floor_guide", 0.0f, 0.012f, 0.1f, 0.09f, 0.024f, 7.60f, ShipInteriorLineStyle.OrangeGuide),
        new("corridor_floor_guide_l", -0.55f, 0.012f, -0.3f, 0.04f, 0.024f, 6.40f, ShipInteriorLineStyle.CyanGuide),
        new("reactor_pipe_a", 3.8f, 2.46f, 2.0f, 0.14f, 0.14f, 2.20f, ShipInteriorLineStyle.HullLight),
        new("reactor_pipe_b", 4.7f, 2.46f, 2.6f, 0.12f, 0.12f, 2.80f, ShipInteriorLineStyle.RustPipe),
        new("reactor_pipe_c", 2.2f, 2.50f, 3.90f, 2.80f, 0.10f, 0.10f, ShipInteriorLineStyle.TealPipe),
    };

    private static readonly ShipInteriorLabel[] LabelEntries =
    {
        new("cockpit_title", "КОКПИТ · «УТРЕННЯЯ ЗВЕЗДА»", 0.0f, 2.40f, -8.82f, 0.0f, 30, 0.0038f, ShipInteriorLabelStyle.Cyan),
        new("corridor_sign_cockpit", "КОКПИТ", 0.0f, 2.32f, -3.82f, 0.0f, 30, 0.0048f, ShipInteriorLabelStyle.Amber),
        new("corridor_sign_crew", "КУБРИК", -0.83f, 2.32f, -2.2f, 90.0f, 30, 0.0048f, ShipInteriorLabelStyle.Amber),
        new("corridor_sign_cargo", "ТРЮМ", 0.83f, 2.32f, -2.2f, -90.0f, 30, 0.0048f, ShipInteriorLabelStyle.Orange),
        new("corridor_sign_engineering", "РЕАКТОР", 0.83f, 2.32f, 2.0f, -90.0f, 28, 0.0048f, ShipInteriorLabelStyle.Cyan),
        new("corridor_sign_airlock", "ШЛЮЗ", 0.0f, 2.32f, 4.01f, 180.0f, 30, 0.0048f, ShipInteriorLabelStyle.Green),
        new("crew_wall_note", "СМЕНА КОНЧЕНА — ЛЮК ЗАКРЫТ", -1.80f, 1.62f, -3.83f, 0.0f, 26, 0.0030f, ShipInteriorLabelStyle.Warm),
        new("lore_crate_label", "ЛИЧНОЕ", 1.6f, 0.66f, -3.0f, 0.0f, 22, 0.0028f, ShipInteriorLabelStyle.Dark),
        new("cargo_wall_sign", "ТРЮМ · ГРУЗ 07", 3.3f, 2.27f, -3.83f, 0.0f, 30, 0.0040f, ShipInteriorLabelStyle.Orange),
        new("cargo_door_sign", "ТРЮМ", 1.18f, 2.34f, -2.2f, 90.0f, 30, 0.0042f, ShipInteriorLabelStyle.Orange),
        new("engineering_console_label", "РЕАКТОР · СТАТУС", 5.07f, 1.68f, 1.4f, -90.0f, 22, 0.0034f, ShipInteriorLabelStyle.Cyan),
        new("engineering_wall_sign", "РЕАКТОРНЫЙ ОТСЕК", 3.3f, 2.30f, 4.01f, 180.0f, 28, 0.0046f, ShipInteriorLabelStyle.Cyan),
        new("airlock_sign", "ШЛЮЗ · ВЫХОД", 0.0f, 2.40f, 6.80f, 180.0f, 28, 0.0040f, ShipInteriorLabelStyle.Green),
    };

    /// <summary>Все дверные проёмы между отсеками (5 внутренних переходов; внешние створки шлюза — отдельная геометрия).</summary>
    public static IReadOnlyList<ShipInteriorDoorway> Doorways => DoorwayEntries;

    /// <summary>Все декоративные линии/трубы/провода/полосы.</summary>
    public static IReadOnlyList<ShipInteriorLine> Lines => LineEntries;

    /// <summary>Все объёмные таблички интерьера.</summary>
    public static IReadOnlyList<ShipInteriorLabel> Labels => LabelEntries;

    /// <summary>Находит дверной проём по идентификатору.</summary>
    /// <param name="id">Идентификатор проёма.</param>
    public static ShipInteriorDoorway? FindDoorway(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < DoorwayEntries.Length; i++)
        {
            if (string.Equals(DoorwayEntries[i].Id, id, StringComparison.Ordinal))
            {
                return DoorwayEntries[i];
            }
        }

        return null;
    }

    /// <summary>Дверные проёмы, примыкающие к указанному отсеку.</summary>
    /// <param name="roomId">Идентификатор отсека из <see cref="ShipInteriorCatalog"/>.</param>
    public static IReadOnlyList<ShipInteriorDoorway> DoorwaysForRoom(string roomId)
    {
        var list = new List<ShipInteriorDoorway>();
        for (int i = 0; i < DoorwayEntries.Length; i++)
        {
            ShipInteriorDoorway doorway = DoorwayEntries[i];
            if (string.Equals(doorway.FromRoomId, roomId, StringComparison.Ordinal)
                || string.Equals(doorway.ToRoomId, roomId, StringComparison.Ordinal))
            {
                list.Add(doorway);
            }
        }

        return list;
    }

    /// <summary>AABB декоративной линии.</summary>
    /// <param name="line">Линия из каталога.</param>
    public static ShipInteriorBounds LineBounds(ShipInteriorLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return ShipInteriorBounds.FromCenterSize(line.X, line.Y, line.Z, line.SizeX, line.SizeY, line.SizeZ);
    }

    /// <summary>Оценочная ширина текста таблички в метрах (для AABB-проверок без Godot).</summary>
    /// <param name="label">Табличка.</param>
    public static float EstimateLabelWidth(ShipInteriorLabel label)
    {
        ArgumentNullException.ThrowIfNull(label);
        float glyph = label.FontSize * label.PixelSize;
        float units = 0.0f;
        for (int i = 0; i < label.Text.Length; i++)
        {
            char c = label.Text[i];
            units += c switch
            {
                ' ' => 0.36f,
                '·' or '.' or ',' or '—' or '-' or '«' or '»' => 0.42f,
                _ => 0.62f,
            };
        }

        return Math.Max(glyph, units * glyph);
    }

    /// <summary>AABB таблички с учётом её поворота вокруг Y.</summary>
    /// <param name="label">Табличка из каталога.</param>
    public static ShipInteriorBounds LabelBounds(ShipInteriorLabel label)
    {
        ArgumentNullException.ThrowIfNull(label);
        float width = EstimateLabelWidth(label);
        float height = label.FontSize * label.PixelSize * 1.25f;
        double radians = label.YawDegrees * (Math.PI / 180.0);
        bool alongZ = Math.Abs(Math.Sin(radians)) > 0.5;
        float sizeX = alongZ ? LabelThickness : width;
        float sizeZ = alongZ ? width : LabelThickness;
        return ShipInteriorBounds.FromCenterSize(label.X, label.Y, label.Z, sizeX, height, sizeZ);
    }

    /// <summary>Три AABB дверной рамы: две стойки и перекладина.</summary>
    /// <param name="doorway">Дверной проём.</param>
    public static IReadOnlyList<ShipInteriorBounds> FrameBounds(ShipInteriorDoorway doorway)
    {
        ArgumentNullException.ThrowIfNull(doorway);
        float halfDepth = FrameDepth * 0.5f;
        float lintelTop = doorway.OpeningTop + FrameWidth;
        if (doorway.Axis == ShipInteriorWallAxis.AcrossX)
        {
            return new[]
            {
                new ShipInteriorBounds(doorway.OpeningMin - FrameWidth, doorway.OpeningMin, 0.0f, doorway.OpeningTop, doorway.Plane - halfDepth, doorway.Plane + halfDepth),
                new ShipInteriorBounds(doorway.OpeningMax, doorway.OpeningMax + FrameWidth, 0.0f, doorway.OpeningTop, doorway.Plane - halfDepth, doorway.Plane + halfDepth),
                new ShipInteriorBounds(doorway.OpeningMin - FrameWidth, doorway.OpeningMax + FrameWidth, doorway.OpeningTop, lintelTop, doorway.Plane - halfDepth, doorway.Plane + halfDepth),
            };
        }

        return new[]
        {
            new ShipInteriorBounds(doorway.Plane - halfDepth, doorway.Plane + halfDepth, 0.0f, doorway.OpeningTop, doorway.OpeningMin - FrameWidth, doorway.OpeningMin),
            new ShipInteriorBounds(doorway.Plane - halfDepth, doorway.Plane + halfDepth, 0.0f, doorway.OpeningTop, doorway.OpeningMax, doorway.OpeningMax + FrameWidth),
            new ShipInteriorBounds(doorway.Plane - halfDepth, doorway.Plane + halfDepth, doorway.OpeningTop, lintelTop, doorway.OpeningMin - FrameWidth, doorway.OpeningMax + FrameWidth),
        };
    }

    /// <summary>AABB открытой (припаркованной у стены) створки двери.</summary>
    /// <param name="doorway">Дверной проём.</param>
    /// <param name="positiveSide"><see langword="true"/> — створка со стороны <see cref="ShipInteriorDoorway.OpeningMax"/>, иначе со стороны <see cref="ShipInteriorDoorway.OpeningMin"/>.</param>
    public static ShipInteriorBounds LeafBounds(ShipInteriorDoorway doorway, bool positiveSide)
    {
        ArgumentNullException.ThrowIfNull(doorway);
        float height = Math.Max(0.1f, doorway.OpeningTop - 0.06f);
        float centerY = 0.02f + (height * 0.5f);
        float alongCenter = positiveSide
            ? doorway.OpeningMax + FrameWidth + (doorway.LeafWidth * 0.5f)
            : doorway.OpeningMin - FrameWidth - (doorway.LeafWidth * 0.5f);
        // Створка парит в 4 см от стены: не пересекает стену, настенные полосы и раму.
        float normalCenter = doorway.Plane + (doorway.LeafSide * ((WallThickness * 0.5f) + LeafWallClearance + (LeafThickness * 0.5f)));
        if (doorway.Axis == ShipInteriorWallAxis.AcrossX)
        {
            return new ShipInteriorBounds(
                alongCenter - (doorway.LeafWidth * 0.5f),
                alongCenter + (doorway.LeafWidth * 0.5f),
                centerY - (height * 0.5f),
                centerY + (height * 0.5f),
                normalCenter - (LeafThickness * 0.5f),
                normalCenter + (LeafThickness * 0.5f));
        }

        return new ShipInteriorBounds(
            normalCenter - (LeafThickness * 0.5f),
            normalCenter + (LeafThickness * 0.5f),
            centerY - (height * 0.5f),
            centerY + (height * 0.5f),
            alongCenter - (doorway.LeafWidth * 0.5f),
            alongCenter + (doorway.LeafWidth * 0.5f));
    }

    /// <summary>
    /// Проверяет разметку на пересечения: таблички не пересекают линии и дверные рамы/створки,
    /// у каждого отсека есть дверь, проёмы валидны. Возвращает список ошибок (пустой — всё чисто).
    /// </summary>
    public static IReadOnlyList<string> ValidateLayout()
    {
        var errors = new List<string>();
        var coveredRooms = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < DoorwayEntries.Length; i++)
        {
            ShipInteriorDoorway doorway = DoorwayEntries[i];
            coveredRooms.Add(doorway.FromRoomId);
            coveredRooms.Add(doorway.ToRoomId);
            if (doorway.OpeningMax <= doorway.OpeningMin || doorway.OpeningTop <= 0.5f)
            {
                errors.Add($"Дверь {doorway.Id}: некорректный проём.");
            }

            if (doorway.LeafSide != 1.0f && doorway.LeafSide != -1.0f)
            {
                errors.Add($"Дверь {doorway.Id}: сторона створок должна быть +1 или -1.");
            }

            if (doorway.LeafWidth <= 0.1f)
            {
                errors.Add($"Дверь {doorway.Id}: нулевая ширина створки.");
            }

            if (ShipInteriorCatalog.RoomAt(
                    doorway.Axis == ShipInteriorWallAxis.AcrossX ? (doorway.OpeningMin + doorway.OpeningMax) * 0.5f : doorway.Plane,
                    doorway.Axis == ShipInteriorWallAxis.AcrossZ ? (doorway.OpeningMin + doorway.OpeningMax) * 0.5f : doorway.Plane) is null)
            {
                errors.Add($"Дверь {doorway.Id}: проём вне отсеков.");
            }
        }

        foreach (ShipInteriorRoom room in ShipInteriorCatalog.Rooms)
        {
            if (!coveredRooms.Contains(room.Id))
            {
                errors.Add($"Отсек {room.Id}: нет двери.");
            }
        }

        var frameBounds = new List<ShipInteriorBounds>();
        var leafBounds = new List<ShipInteriorBounds>();
        for (int i = 0; i < DoorwayEntries.Length; i++)
        {
            foreach (ShipInteriorBounds bounds in FrameBounds(DoorwayEntries[i]))
            {
                frameBounds.Add(bounds);
            }

            leafBounds.Add(LeafBounds(DoorwayEntries[i], positiveSide: true));
            leafBounds.Add(LeafBounds(DoorwayEntries[i], positiveSide: false));
        }

        for (int i = 0; i < LabelEntries.Length; i++)
        {
            ShipInteriorLabel label = LabelEntries[i];
            ShipInteriorBounds labelBounds = LabelBounds(label);
            for (int j = 0; j < LineEntries.Length; j++)
            {
                ShipInteriorLine line = LineEntries[j];
                if (labelBounds.Intersects(LineBounds(line)))
                {
                    errors.Add($"Табличка {label.Id} пересекает линию {line.Id}.");
                }
            }

            for (int j = 0; j < frameBounds.Count; j++)
            {
                if (labelBounds.Intersects(frameBounds[j]))
                {
                    errors.Add($"Табличка {label.Id} пересекает дверную раму #{j}.");
                }
            }

            for (int j = 0; j < leafBounds.Count; j++)
            {
                if (labelBounds.Intersects(leafBounds[j]))
                {
                    errors.Add($"Табличка {label.Id} пересекает дверную створку #{j}.");
                }
            }
        }

        return errors;
    }
}
