using System.Collections.Generic;

namespace DarkSpace.Core.StationGen;

/// <summary>Палитра и стиль станции для будущей процедурной визуализации.</summary>
/// <param name="PrimaryHex">Основной цвет корпуса/стен (<c>#RRGGBB</c>).</param>
/// <param name="SecondaryHex">Второй цвет отделки (<c>#RRGGBB</c>).</param>
/// <param name="AccentHex">Акцентный цвет вывесок и направляющих (<c>#RRGGBB</c>).</param>
/// <param name="LightingHex">Базовый цвет освещения (<c>#RRGGBB</c>).</param>
/// <param name="StyleTags">Набор ASCII-тегов стиля (например, <c>industrial</c>, <c>sacred</c>).</param>
public sealed record StationPalette(
    string PrimaryHex,
    string SecondaryHex,
    string AccentHex,
    string LightingHex,
    IReadOnlyList<string> StyleTags);

/// <summary>Вес предпочтительного типа комнаты для типа станции.</summary>
/// <param name="RoomTypeId">Идентификатор типа комнаты из каталога.</param>
/// <param name="Weight">Вес при взвешенном выборе комнаты (положительный).</param>
public sealed record StationRoomWeight(string RoomTypeId, int Weight);

/// <summary>Описание типа/темы станции из каталога.</summary>
/// <param name="Id">Стабильный ASCII-идентификатор типа (уникален в каталоге).</param>
/// <param name="DisplayName">Название типа станции для UI.</param>
/// <param name="SizeClass">Класс размера; задаёт диапазоны комнат, этажей и населения.</param>
/// <param name="SelectionWeight">Вес при выборе типа станции по сиду.</param>
/// <param name="MinRooms">Минимум комнат (включая док и конкорс).</param>
/// <param name="MaxRooms">Максимум комнат (включая док и конкорс).</param>
/// <param name="MinFloors">Минимум этажей.</param>
/// <param name="MaxFloors">Максимум этажей.</param>
/// <param name="PopulationMin">Минимум населения станции.</param>
/// <param name="PopulationMax">Максимум населения станции.</param>
/// <param name="Palette">Палитра и стиль.</param>
/// <param name="PreferredRooms">Предпочтительные комнаты с весами.</param>
/// <param name="RequiredRoomTypes">Обязательные комнаты (сверх общих дока и конкорса).</param>
/// <param name="Risks">Типичные риски станции.</param>
/// <param name="Services">Доступные услуги.</param>
/// <param name="NamePatterns">Шаблоны названия станции с подстановкой <c>{0}</c> — топонима.</param>
/// <param name="Descriptions">Лорные описания станции (выбирается одно детерминированно).</param>
public sealed record StationTypeDefinition(
    string Id,
    string DisplayName,
    StationSizeClass SizeClass,
    int SelectionWeight,
    int MinRooms,
    int MaxRooms,
    int MinFloors,
    int MaxFloors,
    int PopulationMin,
    int PopulationMax,
    StationPalette Palette,
    IReadOnlyList<StationRoomWeight> PreferredRooms,
    IReadOnlyList<string> RequiredRoomTypes,
    IReadOnlyList<StationRisk> Risks,
    IReadOnlyList<StationService> Services,
    IReadOnlyList<string> NamePatterns,
    IReadOnlyList<string> Descriptions);
