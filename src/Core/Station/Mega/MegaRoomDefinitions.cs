using System.Collections.Generic;
using DarkSpace.Core.StationGen;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Описание слота комнаты мега-станции с привязкой к интерактиву текущего хаба (если есть).</summary>
/// <param name="Kind">Тип слота из каталога <see cref="SlotKind"/>.</param>
/// <param name="Label">Подпись слота для карты и HUD.</param>
/// <param name="IsInteractable">Слот подразумевает взаимодействие игрока.</param>
/// <param name="ChanceBasisPoints">Шанс появления слота (0..10000; 10000 — обязательный).</param>
/// <param name="HubInteractableId">Идентификатор интерактива текущего 3D-хаба или пустая строка.</param>
public sealed record MegaSlotSpec(
    SlotKind Kind,
    string Label,
    bool IsInteractable,
    int ChanceBasisPoints,
    string HubInteractableId);

/// <summary>Описание типа комнаты мега-станции из каталога.</summary>
/// <param name="Kind">Тип комнаты.</param>
/// <param name="Id">Стабильный ASCII-идентификатор.</param>
/// <param name="DisplayName">Название для UI.</param>
/// <param name="Category">Категория для зонирования и весов.</param>
/// <param name="Service">Основная служба комнаты или <see langword="null"/>.</param>
/// <param name="SizeWeight">Вес площади (1 — малая, 2 — средняя, 3 — большая).</param>
/// <param name="FloorRule">Ограничение по палубе (главная / верхние / любая).</param>
/// <param name="MaxPerStation">Максимум комнат этого типа на станции (0 — без лимита).</param>
/// <param name="BaseWeight">Базовый вес при доборе комнат.</param>
/// <param name="HiddenOnly">Комната используется только как тайная (не попадает в обычный добор).</param>
/// <param name="AllowedStationTypes">Разрешённые типы станций (пустой список — все).</param>
/// <param name="Slots">Описания слотов комнаты.</param>
/// <param name="SignPatterns">Шаблоны названий с подстановкой <c>{0}</c> — позывного.</param>
/// <param name="Description">Короткое описание комнаты для карты.</param>
/// <param name="AmbientSoundId">Идентификатор звукового пресета.</param>
/// <param name="LightColorHex">Цвет света <c>#RRGGBB</c>.</param>
/// <param name="LightLevelPercent">Освещённость 0..100.</param>
/// <param name="IconKey">Ключ иконки/легенды карты.</param>
public sealed record MegaRoomDefinition(
    MegaRoomKind Kind,
    string Id,
    string DisplayName,
    StationRoomCategory Category,
    StationServiceKind? Service,
    int SizeWeight,
    RoomFloorRule FloorRule,
    int MaxPerStation,
    int BaseWeight,
    bool HiddenOnly,
    IReadOnlyList<string> AllowedStationTypes,
    IReadOnlyList<MegaSlotSpec> Slots,
    IReadOnlyList<string> SignPatterns,
    string Description,
    string AmbientSoundId,
    string LightColorHex,
    int LightLevelPercent,
    string IconKey);

/// <summary>Требуемое количество комнат определённого типа на станции данного типа.</summary>
/// <param name="Kind">Тип комнаты.</param>
/// <param name="Count">Минимальное количество.</param>
public sealed record MegaRequiredRoom(MegaRoomKind Kind, int Count);

/// <summary>Вес предпочтительной комнаты для типа станции.</summary>
/// <param name="Kind">Тип комнаты.</param>
/// <param name="Weight">Вес при доборе (положительный; переопределяет базовый вес).</param>
public sealed record MegaRoomWeight(MegaRoomKind Kind, int Weight);

/// <summary>Профиль типа станции для мега-генератора (требуемые и предпочтительные комнаты).</summary>
/// <param name="StationTypeId">Идентификатор типа из <see cref="StationCatalog"/>.</param>
/// <param name="RequiredRooms">Минимальный набор комнат сверх обязательных служб.</param>
/// <param name="PreferredRooms">Предпочтительные комнаты с весами.</param>
public sealed record MegaStationProfile(
    string StationTypeId,
    IReadOnlyList<MegaRequiredRoom> RequiredRooms,
    IReadOnlyList<MegaRoomWeight> PreferredRooms);
