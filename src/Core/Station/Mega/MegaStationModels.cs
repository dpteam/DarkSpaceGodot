using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.StationGen;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Слот или интерактивная точка внутри комнаты мега-станции.</summary>
/// <param name="Id">Порядковый номер слота внутри комнаты.</param>
/// <param name="Kind">Тип слота из каталога <see cref="SlotKind"/>.</param>
/// <param name="Label">Подпись слота для карты и HUD.</param>
/// <param name="IsInteractable">Слот подразумевает взаимодействие игрока.</param>
/// <param name="HubInteractableId">Идентификатор интерактива текущего 3D-хаба или пустая строка.</param>
public sealed record StationSlot(
    int Id,
    SlotKind Kind,
    string Label,
    bool IsInteractable,
    string HubInteractableId);

/// <summary>Комната мега-станции: прямоугольник на сетке палубы, службы, слоты и атмосфера.</summary>
public sealed class StationRoom
{
    /// <summary>Порядковый номер комнаты (0..N-1, совпадает с индексом в <see cref="MegaStationPlan.Rooms"/>).</summary>
    public int Id { get; set; }

    /// <summary>Тип комнаты из каталога.</summary>
    public MegaRoomKind Kind { get; set; }

    /// <summary>Стабильный ASCII-идентификатор типа комнаты (например, <c>market_hall</c>).</summary>
    public string TypeId { get; set; } = string.Empty;

    /// <summary>Индекс палубы, на которой расположена комната.</summary>
    public int DeckIndex { get; set; }

    /// <summary>Процедурное название комнаты.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Текст вывески/таблички комнаты.</summary>
    public string SignText { get; set; } = string.Empty;

    /// <summary>Код комнаты на палубе (например, <c>A-07</c>).</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Короткое описание комнаты для карты.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Минимальная координата X прямоугольника комнаты на сетке палубы (ячейки).</summary>
    public int X { get; set; }

    /// <summary>Минимальная координата Y прямоугольника комнаты на сетке палубы (ячейки).</summary>
    public int Y { get; set; }

    /// <summary>Ширина комнаты в ячейках.</summary>
    public int Width { get; set; }

    /// <summary>Глубина комнаты в ячейках.</summary>
    public int Depth { get; set; }

    /// <summary>Вес площади комнаты (1–3).</summary>
    public int SizeWeight { get; set; }

    /// <summary>Основная служба комнаты или <see langword="null"/>.</summary>
    public StationServiceKind? Service { get; set; }

    /// <summary>Все службы комнаты (список из нуля или одного элемента).</summary>
    public IReadOnlyList<StationServiceKind> Services { get; set; } = Array.Empty<StationServiceKind>();

    /// <summary>Слоты комнаты в порядке <see cref="StationSlot.Id"/>.</summary>
    public IReadOnlyList<StationSlot> Slots { get; set; } = Array.Empty<StationSlot>();

    /// <summary>Истина для скрытой/тайной комнаты (не отображается на карте до раскрытия).</summary>
    public bool IsSecret { get; set; }

    /// <summary>Истина, если комната служит якорем текущего 3D-хаба.</summary>
    public bool IsHubAnchor { get; set; }

    /// <summary>Зона текущего 3D-хаба, соответствующая комнате, или пустая строка.</summary>
    public string HubRoomId { get; set; } = string.Empty;

    /// <summary>Ключ иконки/легенды карты.</summary>
    public string IconKey { get; set; } = string.Empty;

    /// <summary>Идентификатор звукового пресета комнаты.</summary>
    public string AmbientSoundId { get; set; } = string.Empty;

    /// <summary>Цвет освещения комнаты в формате <c>#RRGGBB</c>.</summary>
    public string LightColorHex { get; set; } = "#FFFFFF";

    /// <summary>Уровень освещённости 0..100.</summary>
    public int LightLevelPercent { get; set; }

    /// <summary>Высота потолка комнаты в метрах (крупные залы выше обычных отсеков).</summary>
    public double CeilingMeters { get; set; }

    /// <summary>Площадь комнаты в ячейках.</summary>
    public int AreaCells => Width * Depth;

    /// <summary>Координата X центра комнаты.</summary>
    public int CenterX => X + (Width / 2);

    /// <summary>Координата Y центра комнаты.</summary>
    public int CenterY => Y + (Depth / 2);

    /// <summary>Описание типа комнаты из каталога.</summary>
    public MegaRoomDefinition Definition => MegaStationCatalog.GetRoom(Kind);

    /// <summary>Проверяет, принадлежит ли ячейка прямоугольнику комнаты.</summary>
    /// <param name="cellX">Координата X на сетке палубы.</param>
    /// <param name="cellY">Координата Y на сетке палубы.</param>
    public bool ContainsCell(int cellX, int cellY)
        => cellX >= X && cellX < X + Width && cellY >= Y && cellY < Y + Depth;

    /// <summary>Проверяет, предоставляет ли комната указанную службу.</summary>
    /// <param name="service">Служба.</param>
    public bool HasService(StationServiceKind service)
    {
        for (int i = 0; i < Services.Count; i++)
        {
            if (Services[i] == service)
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Палуба (этаж) мега-станции: код, название, тема, сетка и список комнат.</summary>
public sealed class StationDeck
{
    /// <summary>Индекс палубы (0 — главная).</summary>
    public int Index { get; set; }

    /// <summary>Короткий код палубы (A, B, C, …).</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Название палубы для UI.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Тема/зонирование палубы.</summary>
    public StationDeckTheme Theme { get; set; }

    /// <summary>Короткое описание палубы.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Ширина сетки палубы в ячейках.</summary>
    public int GridWidth { get; set; }

    /// <summary>Глубина сетки палубы в ячейках.</summary>
    public int GridDepth { get; set; }

    /// <summary>Истина для скрытой/секретной палубы.</summary>
    public bool IsSecret { get; set; }

    /// <summary>Высота потолка палубы в метрах: максимум по обычным комнатам палубы.</summary>
    public double CeilingMeters { get; set; }

    /// <summary>Идентификаторы комнат палубы в порядке кодов.</summary>
    public IReadOnlyList<int> RoomIds { get; set; } = Array.Empty<int>();
}

/// <summary>Связь между комнатами: коридор, дверь, лифт, служебный или тайный проход.</summary>
public sealed class StationConnection
{
    /// <summary>Порядковый номер связи.</summary>
    public int Id { get; set; }

    /// <summary>Идентификатор первой комнаты.</summary>
    public int RoomAId { get; set; }

    /// <summary>Идентификатор второй комнаты.</summary>
    public int RoomBId { get; set; }

    /// <summary>Тип прохода.</summary>
    public StationConnectionKind Kind { get; set; }

    /// <summary>Истина для дополнительной петли сверх остовного дерева.</summary>
    public bool IsLoop { get; set; }

    /// <summary>Истина для вертикальной связи (лифт, подъёмник, лестница).</summary>
    public bool IsVertical { get; set; }

    /// <summary>Палуба первой комнаты.</summary>
    public int DeckA { get; set; }

    /// <summary>Палуба второй комнаты.</summary>
    public int DeckB { get; set; }

    /// <summary>Истина для тайной/служебной связи, скрытой от обычной карты.</summary>
    public bool IsSecret { get; set; }

    /// <summary>Подпись прохода для карты (например, «Лифт A–B»).</summary>
    public string Label { get; set; } = string.Empty;
}

/// <summary>Тайна станции: скрытая комната/ниша, хранилище, головоломка, слух или секретный этаж.</summary>
public sealed class StationSecret
{
    /// <summary>Порядковый номер тайны.</summary>
    public int Id { get; set; }

    /// <summary>Вид тайны.</summary>
    public StationSecretKind Kind { get; set; }

    /// <summary>Комната тайны (скрытая комната или комната-носитель для тайны на месте).</summary>
    public int RoomId { get; set; }

    /// <summary>Обычная комната, из которой можно обнаружить/попасть в тайну.</summary>
    public int EntryRoomId { get; set; }

    /// <summary>Палуба тайны.</summary>
    public int DeckIndex { get; set; }

    /// <summary>Название тайны для дневника/карты.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Короткая подсказка-загадка для UI и слухов.</summary>
    public string Hint { get; set; } = string.Empty;

    /// <summary>Текст слуха, раскрывающего тайну.</summary>
    public string RumorText { get; set; } = string.Empty;

    /// <summary>Способы обнаружения тайны (флаги; не пусто).</summary>
    public StationSecretDetection Detection { get; set; }

    /// <summary>Требуемый уровень навыка восприятия/взлома (0..6).</summary>
    public int RequiredSkill { get; set; }

    /// <summary>Требуемая профессия (ASCII id) или пустая строка.</summary>
    public string RequiredProfessionId { get; set; } = string.Empty;

    /// <summary>Требуемый предмет (ASCII id) или пустая строка.</summary>
    public string RequiredItemId { get; set; } = string.Empty;

    /// <summary>Шанс случайной находки в базисных пунктах (0..10000).</summary>
    public int RandomFindChanceBasisPoints { get; set; }

    /// <summary>Вид награды.</summary>
    public StationSecretRewardKind RewardKind { get; set; }

    /// <summary>Подпись награды.</summary>
    public string RewardLabel { get; set; } = string.Empty;

    /// <summary>Кредиты награды (0..100000).</summary>
    public int RewardCredits { get; set; }

    /// <summary>Опасность тайны 1..5.</summary>
    public int DangerLevel { get; set; }

    /// <summary>Сложность замка 0..5 (требуется взлом/ключ/профессия).</summary>
    public int LockDifficulty { get; set; }

    /// <summary>Идентификатор ключа (ASCII) или пустая строка.</summary>
    public string KeyId { get; set; } = string.Empty;

    /// <summary>Истина, если тайна включает отдельную скрытую комнату.</summary>
    public bool IsHiddenRoom { get; set; }

    /// <summary>Идентификатор тайной связи с комнатой или -1 для тайн на месте.</summary>
    public int ConnectionId { get; set; } = -1;
}

/// <summary>Слух станции: может раскрывать конкретную тайну или быть общим фоном.</summary>
/// <param name="Id">Порядковый номер слуха.</param>
/// <param name="RoomId">Комната, где чаще всего звучит слух.</param>
/// <param name="SecretId">Связанная тайна или -1.</param>
/// <param name="Text">Текст слуха.</param>
/// <param name="Source">Источник (например, «бар», «кубрик», «табло»).</param>
public sealed record StationRumor(int Id, int RoomId, int SecretId, string Text, string Source);

/// <summary>Новость/объявление станции для табло и СМИ.</summary>
/// <param name="Id">Порядковый номер.</param>
/// <param name="Headline">Заголовок.</param>
/// <param name="Text">Текст новости.</param>
/// <param name="Tone">Тон (neutral / rumor / warning / dark).</param>
public sealed record StationNewsItem(int Id, string Headline, string Text, string Tone);

/// <summary>Указатель/табличка на палубе для навигации и UI-карты.</summary>
/// <param name="Id">Порядковый номер.</param>
/// <param name="DeckIndex">Палуба указателя.</param>
/// <param name="RoomId">Комната, к которой ведёт указатель.</param>
/// <param name="Text">Текст указателя.</param>
/// <param name="Direction">Стрелка направления (←, →, ↑, ↓, ↕, •).</param>
/// <param name="IconKey">Ключ иконки.</param>
public sealed record StationSign(int Id, int DeckIndex, int RoomId, string Text, string Direction, string IconKey);

/// <summary>Чанк стриминга комнат: группа комнат одной палубы для подгрузки.</summary>
/// <param name="Index">Порядковый номер чанка.</param>
/// <param name="DeckIndex">Палуба чанка.</param>
/// <param name="RoomIds">Комнаты чанка в порядке загрузки.</param>
/// <param name="EstimatedMeshUnits">Оценка стоимости геометрии (условные единицы).</param>
/// <param name="LodLevel">Уровень детализации (0 — максимальный, 3 — далёкий).</param>
/// <param name="ContainsSecretRoom">Есть ли в чанке скрытые комнаты.</param>
public sealed record MegaStationStreamChunk(
    int Index,
    int DeckIndex,
    IReadOnlyList<int> RoomIds,
    int EstimatedMeshUnits,
    int LodLevel,
    bool ContainsSecretRoom);

/// <summary>План стриминга и бюджеты LowSpec/Balanced/High, рассчитанные по мега-плану.</summary>
public sealed class MegaStationStreamingPlan
{
    /// <summary>Профиль качества, для которого посчитан план.</summary>
    public StationQualityProfile Quality { get; set; }

    /// <summary>Максимум одновременно активных комнат.</summary>
    public int ActiveRoomBudget { get; set; }

    /// <summary>Максимум одновременно активных палуб.</summary>
    public int ActiveDeckBudget { get; set; }

    /// <summary>Максимум одновременно загруженных чанков.</summary>
    public int MaxLoadedChunks { get; set; }

    /// <summary>Целевой размер чанка в комнатах.</summary>
    public int ChunkSize { get; set; }

    /// <summary>Лимит комнат уровня LOD0 (полная геометрия).</summary>
    public int Lod0RoomLimit { get; set; }

    /// <summary>Бюджет геометрии одного чанка в условных единицах (LowSpec ниже, High выше).</summary>
    public int MeshUnitBudget { get; set; }

    /// <summary>Бюджет памяти активного набора чанков в килобайтах.</summary>
    public int MemoryBudgetKb { get; set; }

    /// <summary>Оценка самого тяжёлого чанка плана в условных единицах геометрии.</summary>
    public int EstimatedPeakChunkMeshUnits { get; set; }

    /// <summary>Оценка памяти активного набора чанков (первые <see cref="MaxLoadedChunks"/> чанков), КБ.</summary>
    public int EstimatedLoadedMemoryKb { get; set; }

    /// <summary>Чанки станции (покрывают все комнаты ровно по одному разу).</summary>
    public IReadOnlyList<MegaStationStreamChunk> Chunks { get; set; } = Array.Empty<MegaStationStreamChunk>();

    /// <summary>Получить бюджет active комнат для профиля качества.</summary>
    /// <param name="quality">Профиль качества.</param>
    public static int ActiveRoomsFor(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => 12,
        StationQualityProfile.High => 60,
        _ => 28,
    };

    /// <summary>Получить бюджет активных палуб для профиля качества.</summary>
    /// <param name="quality">Профиль качества.</param>
    public static int ActiveDecksFor(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => 1,
        StationQualityProfile.High => 5,
        _ => 2,
    };

    /// <summary>Получить лимит загруженных чанков для профиля качества.</summary>
    /// <param name="quality">Профиль качества.</param>
    public static int LoadedChunksFor(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => 3,
        StationQualityProfile.High => 14,
        _ => 6,
    };

    /// <summary>Получить размер чанка для профиля качества.</summary>
    /// <param name="quality">Профиль качества.</param>
    public static int ChunkSizeFor(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => 6,
        StationQualityProfile.High => 12,
        _ => 8,
    };

    /// <summary>Получить лимит LOD0-комнат для профиля качества.</summary>
    /// <param name="quality">Профиль качества.</param>
    public static int Lod0LimitFor(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => 4,
        StationQualityProfile.High => 24,
        _ => 10,
    };

    /// <summary>Получить бюджет геометрии чанка в условных единицах.</summary>
    /// <param name="quality">Профиль качества.</param>
    public static int MeshUnitsBudgetFor(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => 3600,
        StationQualityProfile.High => 16000,
        _ => 7200,
    };

    /// <summary>Получить бюджет памяти активного набора чанков в килобайтах.</summary>
    /// <param name="quality">Профиль качества.</param>
    public static int MemoryBudgetKbFor(StationQualityProfile quality) => quality switch
    {
        StationQualityProfile.LowSpec => 16 * 1024,
        StationQualityProfile.High => 128 * 1024,
        _ => 48 * 1024,
    };
}

/// <summary>Единый масштаб мега-плана: ячейка сетки и высота палубы в метрах.</summary>
/// <remarks>
/// План — метрический источник данных для 3D: геометрия комнат, коридоров и атриумов
/// рассчитывается из ячеек и высоты потолка, без дублирования констант в представлении.
/// </remarks>
public static class MegaStationScale
{
    /// <summary>Размер одной ячейки плана по умолчанию (метры).</summary>
    public const double DefaultCellSizeMeters = 2.0;

    /// <summary>Высота палубы (пол–пол) по умолчанию (метры); выше обычных жилых этажей.</summary>
    public const double DefaultDeckHeightMeters = 8.0;

    /// <summary>Минимальная ширина улицы/коридора между рядами комнат (ячейки).</summary>
    public const int MinCorridorWidthCells = 3;

    /// <summary>Ширина широкой авеню между рядами (ячейки).</summary>
    public const int AvenueWidthCells = 7;
}

/// <summary>
/// Полная детерминированная мега-станция: метаданные, палубы, комнаты, связи, тайны,
/// навигация, слухи/новости и план стриминга.
/// </summary>
public sealed class MegaStationPlan
{
    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс станции в системе.</summary>
    public int StationIndex { get; set; }

    /// <summary>Производный сид экземпляра станции.</summary>
    public ulong StationSeed { get; set; }

    /// <summary>Идентификатор типа станции из <see cref="StationCatalog"/>.</summary>
    public string StationTypeId { get; set; } = string.Empty;

    /// <summary>Отображаемое имя типа станции.</summary>
    public string StationTypeName { get; set; } = string.Empty;

    /// <summary>Тир масштаба станции.</summary>
    public MegaStationTier Tier { get; set; }

    /// <summary>Класс размера типа станции из каталога StationGen.</summary>
    public StationSizeClass SizeClass { get; set; }

    /// <summary>Фракция станции.</summary>
    public FactionType Faction { get; set; }

    /// <summary>Культурный уклад станции.</summary>
    public SettlementCulture Culture { get; set; }

    /// <summary>Идентификатор религии (ASCII).</summary>
    public string ReligionId { get; set; } = string.Empty;

    /// <summary>Название религии для UI.</summary>
    public string ReligionName { get; set; } = string.Empty;

    /// <summary>Уровень технологий 1..10.</summary>
    public int TechLevel { get; set; }

    /// <summary>Уровень богатства 1..10.</summary>
    public int Wealth { get; set; }

    /// <summary>Процедурное название станции.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Регистрационный код станции.</summary>
    public string RegistryCode { get; set; } = string.Empty;

    /// <summary>Лорное описание станции.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Население станции.</summary>
    public int Population { get; set; }

    /// <summary>Размер одной ячейки плана в метрах (для геометрии 3D).</summary>
    public double CellSizeMeters { get; set; } = MegaStationScale.DefaultCellSizeMeters;

    /// <summary>Высота палубы (пол–пол) в метрах; комнаты с высоким потолком занимают её целиком.</summary>
    public double DeckHeightMeters { get; set; } = MegaStationScale.DefaultDeckHeightMeters;

    /// <summary>Палубы станции по возрастанию индекса.</summary>
    public IReadOnlyList<StationDeck> Decks { get; set; } = Array.Empty<StationDeck>();

    /// <summary>Комнаты станции по возрастанию <see cref="StationRoom.Id"/>.</summary>
    public IReadOnlyList<StationRoom> Rooms { get; set; } = Array.Empty<StationRoom>();

    /// <summary>Связи между комнатами (обычные, вертикальные, тайные).</summary>
    public IReadOnlyList<StationConnection> Connections { get; set; } = Array.Empty<StationConnection>();

    /// <summary>Тайны станции.</summary>
    public IReadOnlyList<StationSecret> Secrets { get; set; } = Array.Empty<StationSecret>();

    /// <summary>Указатели и таблички палуб.</summary>
    public IReadOnlyList<StationSign> Signs { get; set; } = Array.Empty<StationSign>();

    /// <summary>Слухи станции (включая подсказки к тайнам).</summary>
    public IReadOnlyList<StationRumor> Rumors { get; set; } = Array.Empty<StationRumor>();

    /// <summary>Новости и объявления для табло/СМИ.</summary>
    public IReadOnlyList<StationNewsItem> News { get; set; } = Array.Empty<StationNewsItem>();

    /// <summary>Комната входа/дока (старт игрока, достижимость всех обычных комнат).</summary>
    public int EntryRoomId { get; set; }

    /// <summary>План стриминга и бюджеты для выбранного профиля качества.</summary>
    public MegaStationStreamingPlan Streaming { get; set; } = new();

    /// <summary>Количество обычных (не скрытых) комнат.</summary>
    public int PublicRoomCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Rooms.Count; i++)
            {
                if (!Rooms[i].IsSecret)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Количество скрытых комнат.</summary>
    public int SecretRoomCount => Rooms.Count - PublicRoomCount;

    /// <summary>Количество петель (неостовных связей).</summary>
    public int LoopCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Connections.Count; i++)
            {
                if (Connections[i].IsLoop)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Находит комнату по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public StationRoom? FindRoom(int roomId)
        => roomId >= 0 && roomId < Rooms.Count && Rooms[roomId].Id == roomId ? Rooms[roomId] : null;

    /// <summary>Находит палубу по индексу или возвращает <see langword="null"/>.</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    public StationDeck? FindDeck(int deckIndex)
        => deckIndex >= 0 && deckIndex < Decks.Count && Decks[deckIndex].Index == deckIndex ? Decks[deckIndex] : null;

    /// <summary>Находит тайну по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="secretId">Идентификатор тайны.</param>
    public StationSecret? FindSecret(int secretId)
        => secretId >= 0 && secretId < Secrets.Count && Secrets[secretId].Id == secretId ? Secrets[secretId] : null;

    /// <summary>Находит комнату-док (точку входа) или возвращает <see langword="null"/>.</summary>
    public StationRoom? EntryRoom => FindRoom(EntryRoomId);

    /// <summary>Ширина комнаты в метрах по масштабу плана.</summary>
    /// <param name="room">Комната плана.</param>
    public double RoomWidthMeters(StationRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return room.Width * CellSizeMeters;
    }

    /// <summary>Глубина комнаты в метрах по масштабу плана.</summary>
    /// <param name="room">Комната плана.</param>
    public double RoomDepthMeters(StationRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return room.Depth * CellSizeMeters;
    }

    /// <summary>Уровень пола палубы в метрах от нуля станции.</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    public double DeckFloorMeters(int deckIndex) => deckIndex * DeckHeightMeters;

    /// <summary>Уровень потолка палубы в метрах от нуля станции.</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    public double DeckUpperMeters(int deckIndex) => DeckFloorMeters(deckIndex) + DeckHeightMeters;

    /// <summary>Высота потолка палубы в метрах (максимум по комнатам, но не выше высоты палубы).</summary>
    /// <param name="deckIndex">Индекс палубы.</param>
    public double DeckCeilingMeters(int deckIndex)
    {
        StationDeck? deck = FindDeck(deckIndex);
        return deck?.CeilingMeters ?? 0.0;
    }

    /// <summary>Возвращает идентификаторы всех обычных комнат, предоставляющих службу.</summary>
    /// <param name="service">Служба.</param>
    public List<int> GetServiceRooms(StationServiceKind service)
    {
        var result = new List<int>();
        for (int i = 0; i < Rooms.Count; i++)
        {
            StationRoom room = Rooms[i];
            if (!room.IsSecret && room.HasService(service))
            {
                result.Add(room.Id);
            }
        }

        return result;
    }

    /// <summary>Проверяет, есть ли на станции обычная комната с указанной службой.</summary>
    /// <param name="service">Служба.</param>
    public bool HasService(StationServiceKind service)
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            StationRoom room = Rooms[i];
            if (!room.IsSecret && room.HasService(service))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Ищет кратчайший маршрут между комнатами по графу связей (BFS).
    /// </summary>
    /// <param name="fromRoomId">Начальная комната.</param>
    /// <param name="toRoomId">Целевая комната.</param>
    /// <param name="allowSecrets">Учитывать ли тайные связи и скрытые комнаты.</param>
    /// <returns>Список идентификаторов комнат от начальной до целевой; пустой, если маршрут не найден.</returns>
    public List<int> ComputeRoute(int fromRoomId, int toRoomId, bool allowSecrets = false)
    {
        var route = new List<int>();
        if (FindRoom(fromRoomId) is null || FindRoom(toRoomId) is null)
        {
            return route;
        }

        if (fromRoomId == toRoomId)
        {
            route.Add(fromRoomId);
            return route;
        }

        int count = Rooms.Count;
        var adjacency = new List<int>[count];
        for (int i = 0; i < count; i++)
        {
            adjacency[i] = new List<int>(4);
        }

        for (int i = 0; i < Connections.Count; i++)
        {
            StationConnection c = Connections[i];
            if (c.IsSecret && !allowSecrets)
            {
                continue;
            }

            // Связь с несуществующей комнатой (битый/старый план) пропускаем: маршрут строится
            // по корректной части графа, а карта не падает с IndexOutOfRange.
            if (c.RoomAId < 0 || c.RoomAId >= count || c.RoomBId < 0 || c.RoomBId >= count)
            {
                continue;
            }

            if (!allowSecrets && (Rooms[c.RoomAId].IsSecret || Rooms[c.RoomBId].IsSecret))
            {
                continue;
            }

            adjacency[c.RoomAId].Add(c.RoomBId);
            adjacency[c.RoomBId].Add(c.RoomAId);
        }

        var previous = new int[count];
        for (int i = 0; i < count; i++)
        {
            previous[i] = -1;
        }

        var visited = new bool[count];
        var queue = new Queue<int>();
        visited[fromRoomId] = true;
        queue.Enqueue(fromRoomId);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            if (current == toRoomId)
            {
                break;
            }

            List<int> neighbours = adjacency[current];
            for (int i = 0; i < neighbours.Count; i++)
            {
                int next = neighbours[i];
                if (visited[next])
                {
                    continue;
                }

                visited[next] = true;
                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        if (!visited[toRoomId])
        {
            return route;
        }

        int cursor = toRoomId;
        while (cursor != -1)
        {
            route.Add(cursor);
            if (cursor == fromRoomId)
            {
                break;
            }

            cursor = previous[cursor];
        }

        route.Reverse();
        return route;
    }
}
