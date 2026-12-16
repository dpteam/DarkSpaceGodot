namespace DarkSpace.Core.Lighting;

/// <summary>Класс светимости звезды (архетип диаграммы Герцшпрунга — Рассела).</summary>
public enum StellarLuminosityClass
{
    /// <summary>Главная последовательность (карлики, в том числе Солнце).</summary>
    MainSequence,

    /// <summary>Субгигант — уходящая с главной последовательности звезда.</summary>
    Subgiant,

    /// <summary>Гигант (красный/оранжевый гигант).</summary>
    Giant,

    /// <summary>Яркий гигант.</summary>
    BrightGiant,

    /// <summary>Сверхгигант (голубой/красный сверхгигант).</summary>
    Supergiant,

    /// <summary>Белый карлик — компактный горячий остаток с очень малым радиусом.</summary>
    WhiteDwarf,
}

/// <summary>Фаза суток по высоте главного светила над горизонтом.</summary>
public enum DayPhase
{
    /// <summary>Ночь: солнце ниже −18° (астрономическая ночь).</summary>
    Night,

    /// <summary>Астрономические сумерки: от −18° до −12°.</summary>
    AstronomicalTwilight,

    /// <summary>Навигационные сумерки: от −12° до −6°.</summary>
    NauticalTwilight,

    /// <summary>Гражданские сумерки: от −6° до 0°.</summary>
    CivilTwilight,

    /// <summary>День: солнце выше горизонта.</summary>
    Day,
}

/// <summary>Тип локального (искусственного/техногенного) источника света.</summary>
public enum LocalLightKind
{
    /// <summary>Освещение станции (окна, прожекторы, огни дока).</summary>
    Station,

    /// <summary>Ходовые/посадочные огни корабля.</summary>
    Ship,

    /// <summary>Факел двигателя (как источник света).</summary>
    Engine,

    /// <summary>Светящаяся поверхность/эмиссия (лава, разломы, аварийные огни).</summary>
    Emissive,
}

/// <summary>Вид вклада в итоговую освещённость точки.</summary>
public enum LightContributionKind
{
    /// <summary>Прямой свет звезды.</summary>
    Star,

    /// <summary>Отражённый свет планеты, луны или кольца.</summary>
    Reflected,

    /// <summary>Локальный искусственный/эмиссионный источник.</summary>
    Local,
}
