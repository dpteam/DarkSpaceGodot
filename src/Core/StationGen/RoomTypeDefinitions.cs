using System.Collections.Generic;

namespace DarkSpace.Core.StationGen;

/// <summary>Атмосфера комнаты: данные для будущего звука, освещения и визуализации.</summary>
/// <param name="AmbientSoundId">Стабильный ASCII-идентификатор звукового пресета.</param>
/// <param name="AmbientSoundLabel">Человекочитаемое описание звука для UI и документации.</param>
/// <param name="LightPresetId">Стабильный ASCII-идентификатор светового пресета.</param>
/// <param name="LightColorHex">Основной цвет освещения в формате <c>#RRGGBB</c>.</param>
/// <param name="LightLevelPercent">Уровень освещённости 0..100.</param>
public sealed record RoomAtmosphere(
    string AmbientSoundId,
    string AmbientSoundLabel,
    string LightPresetId,
    string LightColorHex,
    int LightLevelPercent);

/// <summary>Описание слота/интерактивной точки внутри комнаты.</summary>
/// <param name="Kind">Тип слота.</param>
/// <param name="Label">Подпись слота для HUD/визуализации.</param>
/// <param name="IsRequired">Слот обязателен для комнаты данного типа.</param>
/// <param name="IsInteractable">Слот подразумевает взаимодействие игрока.</param>
/// <param name="ChanceBasisPoints">Шанс появления опционального слота (0..10000); для обязательных игнорируется.</param>
public sealed record RoomSlotSpec(
    SlotKind Kind,
    string Label,
    bool IsRequired,
    bool IsInteractable,
    int ChanceBasisPoints);

/// <summary>Описание типа комнаты/помещения из каталога.</summary>
/// <param name="Id">Стабильный ASCII-идентификатор типа (уникален в каталоге).</param>
/// <param name="DisplayName">Название типа комнаты для UI.</param>
/// <param name="Category">Категория помещения.</param>
/// <param name="SizeClass">Класс размера комнаты (влияет на целевую площадь при разбиении палубы).</param>
/// <param name="AreaWeight">Вес площади при разбиении палубы (1 — малая, 2 — средняя, 3 — большая).</param>
/// <param name="MinAreaCells">Минимальная площадь комнаты в ячейках (валидатор).</param>
/// <param name="MaxAreaCells">Максимальная площадь комнаты в ячейках (валидатор).</param>
/// <param name="FloorRule">Ограничение по этажу.</param>
/// <param name="MaxPerStation">Максимум таких комнат на станции (0 — без ограничения).</param>
/// <param name="AllowedStationTypes">Разрешённые типы станций; пустой список — разрешена на всех.</param>
/// <param name="Slots">Обязательные и опциональные слоты комнаты.</param>
/// <param name="Atmosphere">Атмосфера комнаты (звук, свет).</param>
/// <param name="SignPatterns">Шаблоны вывесок/названий комнат с подстановкой <c>{0}</c> — позывного.</param>
public sealed record RoomTypeDefinition(
    string Id,
    string DisplayName,
    RoomCategory Category,
    StationSizeClass SizeClass,
    int AreaWeight,
    int MinAreaCells,
    int MaxAreaCells,
    RoomFloorRule FloorRule,
    int MaxPerStation,
    IReadOnlyList<string> AllowedStationTypes,
    IReadOnlyList<RoomSlotSpec> Slots,
    RoomAtmosphere Atmosphere,
    IReadOnlyList<string> SignPatterns);
