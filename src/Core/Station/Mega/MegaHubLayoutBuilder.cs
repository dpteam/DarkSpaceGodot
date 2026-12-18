using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Сторона отсека, которой он примыкает к существующему коридору хаба (общая стена с проёмом).</summary>
public enum MegaHubPocketSide
{
    /// <summary>Общая стена — северная (меньшая координата Z).</summary>
    North = 0,

    /// <summary>Общая стена — южная (большая координата Z).</summary>
    South = 1,

    /// <summary>Общая стена — западная (меньшая координата X).</summary>
    West = 2,

    /// <summary>Общая стена — восточная (большая координата X).</summary>
    East = 3,
}

/// <summary>Прямоугольник отсека на полу хаба в метрах (X — восток, Z — юг, пол на Y = 0).</summary>
/// <param name="MinX">Минимальная X.</param>
/// <param name="MaxX">Максимальная X.</param>
/// <param name="MinZ">Минимальная Z.</param>
/// <param name="MaxZ">Максимальная Z.</param>
public readonly record struct MegaHubPocketRect(float MinX, float MaxX, float MinZ, float MaxZ)
{
    /// <summary>Центр прямоугольника по X.</summary>
    public float CenterX => (MinX + MaxX) * 0.5f;

    /// <summary>Центр прямоугольника по Z.</summary>
    public float CenterZ => (MinZ + MaxZ) * 0.5f;

    /// <summary>Ширина по X, метры.</summary>
    public float Width => MaxX - MinX;

    /// <summary>Глубина по Z, метры.</summary>
    public float Depth => MaxZ - MinZ;

    /// <summary>Проверяет, что прямоугольник не вырожден.</summary>
    /// <param name="minSize">Минимально допустимый размер по каждой оси, метры.</param>
    public bool IsValid(float minSize = 1.0f)
        => MaxX > MinX + minSize && MaxZ > MinZ + minSize;

    /// <summary>Проверяет попадание точки в прямоугольник (включительно).</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="z">Координата Z.</param>
    public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    /// <summary>Проверяет пересечение с другим прямоугольником с учётом зазора.</summary>
    /// <param name="other">Другой прямоугольник.</param>
    /// <param name="gap">Минимальный зазор между прямоугольниками, метры.</param>
    public bool Overlaps(MegaHubPocketRect other, float gap = 0.0f)
        => MinX < other.MaxX + gap && MaxX > other.MinX - gap
        && MinZ < other.MaxZ + gap && MaxZ > other.MinZ - gap;
}

/// <summary>Цвет освещения отсека в линейном виде 0..1 (без зависимости от движка).</summary>
/// <param name="R">Красный канал.</param>
/// <param name="G">Зелёный канал.</param>
/// <param name="B">Синий канал.</param>
public readonly record struct MegaHubRgb(float R, float G, float B)
{
    /// <summary>Тёплый янтарный цвет по умолчанию.</summary>
    public static MegaHubRgb Amber => new(1.0f, 0.74f, 0.30f);
}

/// <summary>
/// Один процедурный отсек мега-плана, пристроенный к существующему коридору хаба.
/// </summary>
/// <remarks>
/// <para>
/// Прямоугольник <see cref="Rect"/> начинается на внешней плоскости общей стены коридора, поэтому
/// геометрия отсека не пересекается с legacy-стеной. <see cref="DoorCenter"/> — координата вдоль общей
/// стены (X для <see cref="MegaHubPocketSide.North"/>/<see cref="MegaHubPocketSide.South"/>,
/// Z для <see cref="MegaHubPocketSide.West"/>/<see cref="MegaHubPocketSide.East"/>).
/// </para>
/// <para>
/// <see cref="RoomAnchorValue"/> и <see cref="ChunkAnchorValue"/> — значения
/// <c>WorldAnchorId.Value</c> из <see cref="MegaStationSeamlessBinding"/>: отсек продолжает иерархию
/// станции в бесшовном мире, а не создаёт новую сцену.
/// </para>
/// </remarks>
public sealed record MegaHubPocketSpec
{
    /// <summary>Порядковый номер отсека (0..N-1) в порядке сайтов.</summary>
    public int Index { get; init; }

    /// <summary>Стабильный ASCII-идентификатор сайта (например, <c>corridor_west_back</c>).</summary>
    public string SiteId { get; init; } = string.Empty;

    /// <summary>Идентификатор существующей зоны хаба, в которую открыт проём.</summary>
    public string HubZoneId { get; init; } = string.Empty;

    /// <summary>Сторона, которой отсек примыкает к коридору (общая стена).</summary>
    public MegaHubPocketSide SharedSide { get; init; }

    /// <summary>Прямоугольник отсека на полу, метры.</summary>
    public MegaHubPocketRect Rect { get; init; }

    /// <summary>Центр дверного проёма вдоль общей стены, метры (X или Z — см. remarks типа).</summary>
    public float DoorCenter { get; init; }

    /// <summary>Ширина дверного проёма, метры.</summary>
    public float DoorWidth { get; init; }

    /// <summary>Высота дверного проёма от пола, метры.</summary>
    public float DoorHeight { get; init; }

    /// <summary>Идентификатор комнаты мега-плана.</summary>
    public int MegaRoomId { get; init; }

    /// <summary>Тип комнаты мега-плана.</summary>
    public MegaRoomKind Kind { get; init; }

    /// <summary>Код комнаты (например, <c>A-07</c>).</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Процедурное название комнаты.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Текст вывески отсека.</summary>
    public string SignText { get; init; } = string.Empty;

    /// <summary>Код палубы мега-плана (A, B, C, …).</summary>
    public string DeckCode { get; init; } = string.Empty;

    /// <summary>Служба комнаты (ASCII-имя) или пустая строка.</summary>
    public string ServiceLabel { get; init; } = string.Empty;

    /// <summary>Статус привязки комнаты в <see cref="MegaStationHubPlan"/>.</summary>
    public MegaHubMappingStatus MappingStatus { get; init; }

    /// <summary>Истина для тайного отсека (скрытая комната мега-плана).</summary>
    public bool IsSecret { get; init; }

    /// <summary>Значение якоря комнаты из <see cref="MegaStationSeamlessBinding"/>.</summary>
    public ulong RoomAnchorValue { get; init; }

    /// <summary>Значение якоря чанка стриминга, содержащего комнату.</summary>
    public ulong ChunkAnchorValue { get; init; }

    /// <summary>Индекс чанка стриминга или -1.</summary>
    public int ChunkIndex { get; init; }

    /// <summary>Стабильный ключ якоря комнаты (сеть/отладка).</summary>
    public string AnchorStableKey { get; init; } = string.Empty;

    /// <summary>Значение якоря комнаты, отображённой на зону хаба, к которой ведёт проём (0 — нет).</summary>
    public ulong LinkedHubAnchorValue { get; init; }

    /// <summary>Код комнаты хаба, к которой ведёт проём (пусто — нет).</summary>
    public string LinkedHubRoomCode { get; init; } = string.Empty;

    /// <summary>Цвет освещения отсека из мега-плана.</summary>
    public MegaHubRgb LightColor { get; init; } = MegaHubRgb.Amber;

    /// <summary>Освещённость комнаты 0..100 из мега-плана.</summary>
    public int LightLevelPercent { get; init; }

    /// <summary>Оценка стоимости геометрии отсека (условные единицы, LowSpec-бюджет).</summary>
    public int MeshUnits { get; init; }

    /// <summary>Детерминированная соль для мелкого декора отсека.</summary>
    public int SeedSalt { get; init; }

    /// <summary>Мировая X центра дверного проёма.</summary>
    public float DoorX => SharedSide switch
    {
        MegaHubPocketSide.West => Rect.MinX,
        MegaHubPocketSide.East => Rect.MaxX,
        _ => DoorCenter,
    };

    /// <summary>Мировая Z центра дверного проёма.</summary>
    public float DoorZ => SharedSide switch
    {
        MegaHubPocketSide.North => Rect.MinZ,
        MegaHubPocketSide.South => Rect.MaxZ,
        _ => DoorCenter,
    };

    /// <summary>Мировая X дверного проёма у общей стены с учётом стороны.</summary>
    public float SharedWallX => SharedSide == MegaHubPocketSide.West ? Rect.MinX : Rect.MaxX;

    /// <summary>Мировая Z дверного проёма у общей стены с учётом стороны.</summary>
    public float SharedWallZ => SharedSide == MegaHubPocketSide.North ? Rect.MinZ : Rect.MaxZ;
}

/// <summary>Строка процедурного справочника/терминала отсеков.</summary>
/// <param name="PocketIndex">Номер отсека.</param>
/// <param name="SiteId">Стабильный идентификатор сайта.</param>
/// <param name="Code">Код комнаты.</param>
/// <param name="Name">Название комнаты.</param>
/// <param name="DeckCode">Код палубы.</param>
/// <param name="Status">Статус привязки.</param>
/// <param name="AnchorStableKey">Стабильный ключ якоря.</param>
public sealed record MegaHubDirectoryEntry(
    int PocketIndex,
    string SiteId,
    string Code,
    string Name,
    string DeckCode,
    MegaHubMappingStatus Status,
    string AnchorStableKey);

/// <summary>Готовая детерминированная связь «дверь отсека ↔ якорь зоны хаба».</summary>
/// <param name="PocketIndex">Номер отсека.</param>
/// <param name="SiteId">Стабильный идентификатор сайта.</param>
/// <param name="PocketAnchorValue">Якорь комнаты отсека (<c>WorldAnchorId.Value</c>).</param>
/// <param name="HubAnchorValue">Якорь комнаты, уже отображённой на зону хаба (0 — нет).</param>
/// <param name="HubZoneId">Зона хаба, к которой ведёт дверь.</param>
/// <param name="HubRoomCode">Код комнаты хаба (пусто — нет).</param>
public sealed record MegaHubAnnexLink(
    int PocketIndex,
    string SiteId,
    ulong PocketAnchorValue,
    ulong HubAnchorValue,
    string HubZoneId,
    string HubRoomCode);

/// <summary>Готовый детерминированный план отсеков мега-станции вокруг текущего хаба.</summary>
public sealed class MegaHubLayout
{
    /// <summary>Все отсеки в порядке сайтов.</summary>
    public IReadOnlyList<MegaHubPocketSpec> Pockets { get; init; } = Array.Empty<MegaHubPocketSpec>();

    /// <summary>Строки справочника отсеков для терминала.</summary>
    public IReadOnlyList<MegaHubDirectoryEntry> Directory { get; init; } = Array.Empty<MegaHubDirectoryEntry>();

    /// <summary>Непрерывные связи «якорь отсека ↔ якорь зоны хаба» (по одной на дверь).</summary>
    public IReadOnlyList<MegaHubAnnexLink> Links { get; init; } = Array.Empty<MegaHubAnnexLink>();

    /// <summary>Габарит всех отсеков, метры.</summary>
    public MegaHubPocketRect Bounds { get; init; }

    /// <summary>Число отсеков.</summary>
    public int PocketCount => Pockets.Count;

    /// <summary>Число дверных проёмов (равно числу отсеков).</summary>
    public int DoorCount => Pockets.Count;

    /// <summary>Число тайных отсеков.</summary>
    public int SecretPocketCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Pockets.Count; i++)
            {
                if (Pockets[i].IsSecret)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число обычных отсеков.</summary>
    public int PublicPocketCount => Pockets.Count - SecretPocketCount;

    /// <summary>Суммарная оценка геометрии всех отсеков.</summary>
    public int TotalMeshUnits
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Pockets.Count; i++)
            {
                total += Pockets[i].MeshUnits;
            }

            return total;
        }
    }

    /// <summary>Истина, если каждый отсек уложился в LowSpec-бюджет геометрии.</summary>
    public bool IsWithinLowSpecBudget
    {
        get
        {
            for (int i = 0; i < Pockets.Count; i++)
            {
                if (Pockets[i].MeshUnits > MegaHubLayoutBuilder.LowSpecMaxMeshUnitsPerPocket)
                {
                    return false;
                }
            }

            return true;
        }
    }
}

/// <summary>Настройки построения отсеков вокруг хаба.</summary>
/// <param name="PocketCount">Желаемое число отсеков (6–10).</param>
public sealed record MegaHubLayoutOptions(int PocketCount = MegaHubLayoutBuilder.MaxPocketCount)
{
    /// <summary>Истина для урезанного LowSpec-декора (без лишней геометрии).</summary>
    public bool LowSpec { get; init; } = true;
}

/// <summary>
/// Детерминированный планировщик процедурных отсеков мега-станции, пристроенных к коридорам
/// текущего 3D-хаба: сайты, двери, комнаты мега-плана, якоря бесшовного мира и LowSpec-бюджеты.
/// </summary>
/// <remarks>
/// <para>
/// Сайты — фиксированные ниши вокруг коридоров legacy-хаба (по две на коридор). План мега-станции
/// определяет, какие комнаты занимают ниши, их коды, вывески, службы, тайны, свет и якоря. Выбор
/// комнат детерминирован от <see cref="MegaStationPlan.StationSeed"/> и не зависит от культуры и
/// порядка вызова: те же входные данные дают тот же список отсеков.
/// </para>
/// <para>
/// Полная связь с бесшовным миром: каждый отсек отдаёт <see cref="MegaHubPocketSpec.RoomAnchorValue"/>
/// и <see cref="MegaHubPocketSpec.ChunkAnchorValue"/> из <see cref="MegaStationSeamlessBinding"/>, а также
/// <see cref="MegaHubPocketSpec.LinkedHubAnchorValue"/> — якорь комнаты, уже отображённой на зону хаба.
/// Проём в общей стене соединяет два якоря без загрузки сцены, телепорта или шторки.
/// </para>
/// <para>
/// Метод чистый: не использует встроенный генератор случайных чисел, время, GUID, хеш-коды объектов
/// и типы движка.
/// </para>
/// </remarks>
public static class MegaHubLayoutBuilder
{
    /// <summary>Минимальное число отсеков.</summary>
    public const int MinPocketCount = 6;

    /// <summary>Максимальное число отсеков.</summary>
    public const int MaxPocketCount = 10;

    /// <summary>Высота дверного проёма, метры.</summary>
    public const float DoorHeightMeters = 2.3f;

    /// <summary>Минимальная ширина дверного проёма, метры.</summary>
    public const float MinDoorWidthMeters = 1.1f;

    /// <summary>Максимальная ширина дверного проёма, метры.</summary>
    public const float MaxDoorWidthMeters = 1.6f;

    /// <summary>LowSpec-бюджет геометрии на один отсек (условные единицы).</summary>
    public const int LowSpecMaxMeshUnitsPerPocket = 40;

    /// <summary>Бюджет геометрии на отсек для профилей выше LowSpec.</summary>
    public const int HighDetailMaxMeshUnitsPerPocket = 64;

    private static readonly MegaHubSite[] Sites =
    {
        new("corridor_west_back", "corridor_west", "mission_office", MegaHubPocketSide.South, -9.15f, -6.40f, -6.50f, -1.25f, -9.10f, -7.90f),
        new("corridor_west_south", "corridor_west", "mission_office", MegaHubPocketSide.North, -9.15f, -6.40f, 1.05f, 4.60f, -9.10f, -7.90f),
        new("corridor_chapel_west", "corridor_chapel", "chapel", MegaHubPocketSide.East, -9.15f, -5.45f, 5.40f, 7.85f, 5.50f, 6.70f),
        new("corridor_chapel_east", "corridor_chapel", "chapel", MegaHubPocketSide.West, -3.15f, 0.30f, 5.40f, 7.70f, 5.50f, 6.70f),
        new("corridor_bar_west", "corridor_bar", "bar", MegaHubPocketSide.East, 1.30f, 3.25f, 5.40f, 7.65f, 5.50f, 6.70f),
        new("corridor_bar_east", "corridor_bar", "bar", MegaHubPocketSide.West, 5.75f, 9.50f, 5.40f, 7.65f, 5.50f, 6.70f),
        new("corridor_crew_west", "corridor_crew", "crew_quarters", MegaHubPocketSide.East, 9.70f, 11.85f, 2.95f, 5.25f, 3.00f, 4.20f),
        new("corridor_crew_east", "corridor_crew", "crew_quarters", MegaHubPocketSide.West, 14.15f, 17.80f, 2.95f, 5.25f, 3.00f, 4.20f),
        new("corridor_east_north", "corridor_east", "gate_hall", MegaHubPocketSide.South, 6.35f, 8.70f, -6.50f, -2.25f, 7.15f, 8.35f),
        new("corridor_east_south", "corridor_east", "gate_hall", MegaHubPocketSide.North, 6.35f, 8.70f, 0.05f, 2.40f, 7.15f, 8.35f),
    };

    /// <summary>Число фиксированных сайтов вокруг коридоров хаба.</summary>
    public static int SiteCount => Sites.Length;

    /// <summary>Габаритные прямоугольники сайтов (для тестов и отладки), метры.</summary>
    public static IReadOnlyList<MegaHubPocketRect> SiteRects
    {
        get
        {
            var rects = new MegaHubPocketRect[Sites.Length];
            for (int i = 0; i < Sites.Length; i++)
            {
                rects[i] = Sites[i].Rect;
            }

            return rects;
        }
    }

    /// <summary>Строит план отсеков по готовому мега-плану, адаптеру хаба и бесшовной привязке.</summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="hubPlan">План привязки комнат к зонам хаба.</param>
    /// <param name="binding">Бесшовная привязка якорей того же плана.</param>
    /// <param name="options">Настройки; <see langword="null"/> — 10 отсеков, LowSpec.</param>
    /// <returns>Детерминированный план отсеков с дверями, метками и якорями.</returns>
    /// <exception cref="ArgumentNullException">Любой аргумент равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="binding"/> построен для другого плана.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Число отсеков вне 6–10.</exception>
    public static MegaHubLayout Build(
        MegaStationPlan plan,
        MegaStationHubPlan hubPlan,
        MegaStationSeamlessBinding binding,
        MegaHubLayoutOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(hubPlan);
        ArgumentNullException.ThrowIfNull(binding);
        if (!ReferenceEquals(binding.Plan, plan))
        {
            throw new ArgumentException("Бесшовная привязка построена для другого мега-плана.", nameof(binding));
        }

        options ??= new MegaHubLayoutOptions();
        if (options.PocketCount < MinPocketCount || options.PocketCount > MaxPocketCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.PocketCount,
                $"Число отсеков должно быть в диапазоне {MinPocketCount}–{MaxPocketCount}.");
        }

        int requested = Math.Min(options.PocketCount, Sites.Length);
        IReadOnlyList<int> rooms = SelectRooms(plan, hubPlan, requested);
        int count = Math.Min(requested, rooms.Count);
        var pockets = new List<MegaHubPocketSpec>(count);
        var directory = new List<MegaHubDirectoryEntry>(count);
        var links = new List<MegaHubAnnexLink>(count);
        int maxMeshUnits = options.LowSpec ? LowSpecMaxMeshUnitsPerPocket : HighDetailMaxMeshUnitsPerPocket;
        for (int i = 0; i < count; i++)
        {
            MegaHubSite site = Sites[i];
            StationRoom room = plan.Rooms[rooms[i]];
            MegaHubRoomMapping mapping = hubPlan.Rooms[room.Id];
            LinkedRoom? linked = FindLinkedHubRoom(hubPlan, site.LinkedHubZoneId);
            ulong linkedAnchor = linked is null ? 0UL : binding.RoomAnchorId(linked.RoomId).Value;
            int chunkIndex = binding.ChunkIndexForRoom(room.Id);
            ulong chunkAnchor = chunkIndex >= 0 ? binding.ChunkAnchorId(chunkIndex).Value : 0UL;
            MegaStationSeamlessAnchor anchor = binding.RoomAnchors[room.Id];
            int meshUnits = EstimateMeshUnits(room, options.LowSpec, maxMeshUnits);
            MegaHubPocketSpec pocket = new()
            {
                Index = i,
                SiteId = site.SiteId,
                HubZoneId = site.HubZoneId,
                SharedSide = site.SharedSide,
                Rect = site.Rect,
                DoorCenter = site.DoorCenter,
                DoorWidth = site.DoorWidth,
                DoorHeight = DoorHeightMeters,
                MegaRoomId = room.Id,
                Kind = room.Kind,
                Code = room.Code,
                Name = room.Name,
                SignText = string.IsNullOrWhiteSpace(room.SignText) ? room.Name : room.SignText,
                DeckCode = ResolveDeckCode(plan, room.DeckIndex),
                ServiceLabel = room.Service?.ToString() ?? string.Empty,
                MappingStatus = mapping.Status,
                IsSecret = room.IsSecret || mapping.Status == MegaHubMappingStatus.Secret,
                RoomAnchorValue = anchor.AnchorId.Value,
                ChunkAnchorValue = chunkAnchor,
                ChunkIndex = chunkIndex,
                AnchorStableKey = anchor.StableKey,
                LinkedHubAnchorValue = linkedAnchor,
                LinkedHubRoomCode = linked?.Code ?? string.Empty,
                LightColor = ParseColor(room.LightColorHex, room.Definition.LightColorHex),
                LightLevelPercent = room.LightLevelPercent > 0 ? room.LightLevelPercent : room.Definition.LightLevelPercent,
                MeshUnits = meshUnits,
                SeedSalt = PocketSalt(plan.StationSeed, i),
            };
            pockets.Add(pocket);
            directory.Add(new MegaHubDirectoryEntry(
                pocket.Index,
                pocket.SiteId,
                pocket.Code,
                pocket.Name,
                pocket.DeckCode,
                pocket.MappingStatus,
                pocket.AnchorStableKey));
            links.Add(new MegaHubAnnexLink(
                pocket.Index,
                pocket.SiteId,
                pocket.RoomAnchorValue,
                pocket.LinkedHubAnchorValue,
                pocket.HubZoneId,
                pocket.LinkedHubRoomCode));
        }

        return new MegaHubLayout
        {
            Pockets = pockets,
            Directory = directory,
            Links = links,
            Bounds = ComputeBounds(pockets),
        };
    }

    /// <summary>Строит план отсеков, самостоятельно вычисляя адаптер хаба и бесшовную привязку.</summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="options">Настройки; <see langword="null"/> — 10 отсеков, LowSpec.</param>
    /// <returns>Детерминированный план отсеков.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static MegaHubLayout Build(MegaStationPlan plan, MegaHubLayoutOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Build(plan, MegaStationHubAdapter.Build(plan), MegaStationSeamlessBinding.Create(plan), options);
    }

    /// <summary>Проверяет, попадает ли точка в один из отсеков, и возвращает его.</summary>
    /// <param name="layout">План отсеков.</param>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <returns>Отсек или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="layout"/> равен <see langword="null"/>.</exception>
    public static MegaHubPocketSpec? FindPocket(MegaHubLayout layout, float x, float z)
    {
        ArgumentNullException.ThrowIfNull(layout);
        for (int i = 0; i < layout.Pockets.Count; i++)
        {
            MegaHubPocketSpec pocket = layout.Pockets[i];
            if (pocket.Rect.Contains(x, z))
            {
                return pocket;
            }
        }

        return null;
    }

    private static IReadOnlyList<int> SelectRooms(MegaStationPlan plan, MegaStationHubPlan hubPlan, int count)
    {
        var anchors = new List<int>();
        var secrets = new List<int>();
        var mapped = new List<int>();
        for (int i = 0; i < hubPlan.Rooms.Count; i++)
        {
            MegaHubRoomMapping mapping = hubPlan.Rooms[i];
            switch (mapping.Status)
            {
                case MegaHubMappingStatus.Anchor:
                    anchors.Add(mapping.MegaRoomId);
                    break;
                case MegaHubMappingStatus.Secret:
                    secrets.Add(mapping.MegaRoomId);
                    break;
                default:
                    mapped.Add(mapping.MegaRoomId);
                    break;
            }
        }

        int rotation = (int)(Mix64(plan.StationSeed ^ 0x4D45474148554231UL) % (ulong)Math.Max(1, hubPlan.Rooms.Count));
        var ordered = new List<int>(count);
        AppendRotated(ordered, anchors, rotation, count);
        AppendRotated(ordered, secrets, rotation, count);
        AppendRotated(ordered, mapped, rotation, count);

        if (ordered.Count > count)
        {
            ordered.RemoveRange(count, ordered.Count - count);
        }

        if (count > 1 && secrets.Count > 0 && ordered.TrueForAll(id => !plan.Rooms[id].IsSecret))
        {
            int secret = Rotate(secrets, rotation)[0];
            ordered[ordered.Count - 1] = secret;
        }

        return ordered;
    }

    private static void AppendRotated(List<int> target, List<int> source, int rotation, int limit)
    {
        if (source.Count == 0 || target.Count >= limit)
        {
            return;
        }

        List<int> rotated = Rotate(source, rotation);
        for (int i = 0; i < rotated.Count && target.Count < limit; i++)
        {
            target.Add(rotated[i]);
        }
    }

    private static List<int> Rotate(List<int> source, int rotation)
    {
        var result = new List<int>(source.Count);
        if (source.Count == 0)
        {
            return result;
        }

        int start = rotation % source.Count;
        for (int i = 0; i < source.Count; i++)
        {
            result.Add(source[(start + i) % source.Count]);
        }

        return result;
    }

    private static LinkedRoom? FindLinkedHubRoom(MegaStationHubPlan hubPlan, string zoneId)
    {
        for (int i = 0; i < hubPlan.Rooms.Count; i++)
        {
            MegaHubRoomMapping mapping = hubPlan.Rooms[i];
            if (mapping.Status == MegaHubMappingStatus.Mapped
                && string.Equals(mapping.HubZoneId, zoneId, StringComparison.Ordinal))
            {
                return new LinkedRoom(mapping.MegaRoomId, mapping.Code);
            }
        }

        return null;
    }

    private static int EstimateMeshUnits(StationRoom room, bool lowSpec, int maxMeshUnits)
    {
        // Пол/потолок + три стены + рама проёма + свет + вывеска — база; декор добирается по типу комнаты.
        int units = 24;
        if (!lowSpec)
        {
            units += 16;
        }

        if (room.Service.HasValue)
        {
            units += 3;
        }

        if (room.IsSecret)
        {
            units += 2;
        }

        return Math.Min(units, maxMeshUnits);
    }

    private static string ResolveDeckCode(MegaStationPlan plan, int deckIndex)
    {
        StationDeck? deck = plan.FindDeck(deckIndex);
        return deck?.Code ?? "?";
    }

    private static int PocketSalt(ulong stationSeed, int index)
    {
        ulong mixed = Mix64(stationSeed ^ ((ulong)(index + 1) * 0x9E3779B97F4A7C15UL));
        return (int)(mixed & 0x7FFFFFFFUL);
    }

    private static ulong Mix64(ulong value)
    {
        unchecked
        {
            value += 0x9E3779B97F4A7C15UL;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }

    private static MegaHubPocketRect ComputeBounds(List<MegaHubPocketSpec> pockets)
    {
        if (pockets.Count == 0)
        {
            return default;
        }

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        for (int i = 0; i < pockets.Count; i++)
        {
            MegaHubPocketRect rect = pockets[i].Rect;
            minX = Math.Min(minX, rect.MinX);
            maxX = Math.Max(maxX, rect.MaxX);
            minZ = Math.Min(minZ, rect.MinZ);
            maxZ = Math.Max(maxZ, rect.MaxZ);
        }

        return new MegaHubPocketRect(minX, maxX, minZ, maxZ);
    }

    private static MegaHubRgb ParseColor(string? primary, string? fallback)
    {
        return TryParseHex(primary, out MegaHubRgb color) || TryParseHex(fallback, out color)
            ? color
            : MegaHubRgb.Amber;
    }

    private static bool TryParseHex(string? text, out MegaHubRgb color)
    {
        color = MegaHubRgb.Amber;
        if (string.IsNullOrEmpty(text) || text.Length < 6)
        {
            return false;
        }

        int start = text[0] == '#' ? 1 : 0;
        if (text.Length - start < 6)
        {
            return false;
        }

        if (!TryParseByte(text, start, out int r) || !TryParseByte(text, start + 2, out int g)
            || !TryParseByte(text, start + 4, out int b))
        {
            return false;
        }

        color = new MegaHubRgb(r / 255.0f, g / 255.0f, b / 255.0f);
        return true;
    }

    private static bool TryParseByte(string text, int index, out int value)
    {
        value = 0;
        int high = HexDigit(text[index]);
        int low = HexDigit(text[index + 1]);
        if (high < 0 || low < 0)
        {
            return false;
        }

        value = (high * 16) + low;
        return true;
    }

    private static int HexDigit(char c)
    {
        if (c >= '0' && c <= '9')
        {
            return c - '0';
        }

        if (c >= 'a' && c <= 'f')
        {
            return 10 + (c - 'a');
        }

        if (c >= 'A' && c <= 'F')
        {
            return 10 + (c - 'A');
        }

        return -1;
    }

    private sealed record LinkedRoom(int RoomId, string Code);

    private sealed record MegaHubSite(
        string SiteId,
        string HubZoneId,
        string LinkedHubZoneId,
        MegaHubPocketSide SharedSide,
        float MinX,
        float MaxX,
        float MinZ,
        float MaxZ,
        float DoorMin,
        float DoorMax)
    {
        public MegaHubPocketRect Rect => new(MinX, MaxX, MinZ, MaxZ);

        public float DoorCenter => (DoorMin + DoorMax) * 0.5f;

        public float DoorWidth => DoorMax - DoorMin;
    }
}