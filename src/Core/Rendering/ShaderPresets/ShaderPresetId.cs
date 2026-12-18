namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Идентификаторы пресетов материалов в духе шейдеров Serious Engine.
/// </summary>
/// <remarks>
/// Значения фиксированы: они попадают в JSON-каталог (<c>schema: 1</c>) и в сохранения/тулзы,
/// поэтому переименование члена — это изменение формата (нужна миграция), а добавление нового
/// пресета — только в конец.
/// </remarks>
public enum ShaderPresetId
{
    /// <summary>Непрозрачный базовый слой с alpha-scissor.</summary>
    Base = 0,

    /// <summary>Базовый слой с альфа-смешиванием.</summary>
    BaseTransparent = 1,

    /// <summary>Базовый слой, видимый с обеих сторон.</summary>
    BaseDoubleSided = 2,

    /// <summary>Прозрачный базовый слой, видимый с обеих сторон.</summary>
    BaseTransparentDoubleSided = 3,

    /// <summary>Аддитивный слой (свечение, искры, плазма).</summary>
    Add = 4,

    /// <summary>Аддитивный слой, видимый с обеих сторон.</summary>
    AddDoubleSided = 5,

    /// <summary>Чистый цвет без текстуры и освещения.</summary>
    Color = 6,

    /// <summary>Пресет «не рисовать» (маркер для тулзов и LOD-заглушек).</summary>
    Invisible = 7,

    /// <summary>Полупрозрачный слой (стекло, дымка).</summary>
    Translucent = 8,

    /// <summary>Детализирующий второй слой с UV-тайлингом.</summary>
    Detail = 9,

    /// <summary>Два слоя с независимым тайлингом и alpha-mix.</summary>
    MultiLayer = 10,

    /// <summary>Фейковое отражение без cubemap (полоса блика по UV).</summary>
    Reflection = 11,

    /// <summary>Фейковое отражение, видимое с обеих сторон.</summary>
    ReflectionDoubleSided = 12,

    /// <summary>Фейковое отражение вместе с бликом.</summary>
    ReflectionAndSpecular = 13,

    /// <summary>Фейковое отражение с бликом, видимое с обеих сторон.</summary>
    ReflectionAndSpecularDoubleSided = 14,

    /// <summary>Фейковый блик (без отражения окружения).</summary>
    Specular = 15,

    /// <summary>Фейковый блик, видимый с обеих сторон.</summary>
    SpecularDoubleSided = 16,

    /// <summary>Лава/жидкость: вершинное смещение синусоидой по игровому времени.</summary>
    LavaDisplace = 17,
}