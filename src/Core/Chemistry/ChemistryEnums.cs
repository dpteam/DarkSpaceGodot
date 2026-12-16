namespace DarkSpace.Core.Chemistry;

/// <summary>Категория химического элемента в периодической таблице.</summary>
public enum ElementCategory
{
    /// <summary>Щелочной металл (группа 1, кроме водорода).</summary>
    AlkaliMetal,

    /// <summary>Щёлочноземельный металл (группа 2).</summary>
    AlkalineEarthMetal,

    /// <summary>Переходный металл (d-блок).</summary>
    TransitionMetal,

    /// <summary>Постпереходный металл (p-блок).</summary>
    PostTransitionMetal,

    /// <summary>Полуметалл (металлоид).</summary>
    Metalloid,

    /// <summary>Реакционноспособный неметалл.</summary>
    ReactiveNonmetal,

    /// <summary>Галоген (группа 17).</summary>
    Halogen,

    /// <summary>Инертный (благородный) газ (группа 18).</summary>
    NobleGas,

    /// <summary>Лантаноид (f-блок, 57–71).</summary>
    Lanthanide,

    /// <summary>Актиноид (f-блок, 89–103).</summary>
    Actinide,
}

/// <summary>Агрегатное состояние простого вещества при нормальных условиях (298.15 К, 101.325 кПа).</summary>
public enum ElementStateAtStp
{
    /// <summary>Твёрдое тело.</summary>
    Solid,

    /// <summary>Жидкость.</summary>
    Liquid,

    /// <summary>Газ.</summary>
    Gas,
}

/// <summary>Тип радиоактивного распада изотопа.</summary>
public enum DecayMode
{
    /// <summary>Стабильный изотоп (распад отсутствует).</summary>
    None,

    /// <summary>Альфа-распад (вылет ядра гелия-4).</summary>
    Alpha,

    /// <summary>Бета-минус-распад (электрон + антинейтрино).</summary>
    BetaMinus,

    /// <summary>Бета-плюс-распад (позитрон + нейтрино).</summary>
    BetaPlus,

    /// <summary>Электронный захват (поглощение орбитального электрона ядром).</summary>
    ElectronCapture,

    /// <summary>Гамма-излучение (изомерный переход, без изменения массы).</summary>
    Gamma,

    /// <summary>Спонтанное деление тяжёлого ядра.</summary>
    SpontaneousFission,
}

/// <summary>Вид химической субстанции в каталоге.</summary>
public enum SubstanceKind
{
    /// <summary>Химический элемент или простое вещество (включая молекулярные H2/O2).</summary>
    Element,

    /// <summary>Химическое соединение.</summary>
    Compound,

    /// <summary>Смесь (например, дым).</summary>
    Mixture,

    /// <summary>Отдельный изотоп (например, U-235).</summary>
    Isotope,
}

/// <summary>Агрегатное состояние порции вещества.</summary>
public enum MaterialPhase
{
    /// <summary>Твёрдое.</summary>
    Solid,

    /// <summary>Жидкое.</summary>
    Liquid,

    /// <summary>Газообразное.</summary>
    Gas,

    /// <summary>Плазма (зарезервировано для будущих фаз).</summary>
    Plasma,
}

/// <summary>Виды ионизирующего излучения (битовая маска).</summary>
[Flags]
public enum RadiationKind
{
    /// <summary>Нет излучения.</summary>
    None = 0,

    /// <summary>Альфа-излучение (ядра гелия-4).</summary>
    Alpha = 1,

    /// <summary>Бета-излучение (электроны/позитроны).</summary>
    Beta = 2,

    /// <summary>Гамма-излучение (фотоны высокой энергии).</summary>
    Gamma = 4,

    /// <summary>Нейтронное излучение.</summary>
    Neutron = 8,

    /// <summary>Все виды излучения.</summary>
    All = Alpha | Beta | Gamma | Neutron,
}

/// <summary>Среда/материал экранирования для ослабления излучения.</summary>
public enum MediumKind
{
    /// <summary>Вакуум (не ослабляет).</summary>
    Vacuum,

    /// <summary>Воздух при нормальных условиях.</summary>
    Air,

    /// <summary>Вода.</summary>
    Water,

    /// <summary>Грунт/реголит.</summary>
    Regolith,

    /// <summary>Конструкционный металл (сталь/алюминий).</summary>
    Metal,

    /// <summary>Свинец.</summary>
    Lead,

    /// <summary>Скафандр (композит с поглотителем).</summary>
    Spacesuit,
}

/// <summary>Класс опасности среды, против которого работает защита.</summary>
public enum HazardKind
{
    /// <summary>Радиация (мощность дозы, Зв/ч).</summary>
    Radiation,

    /// <summary>Холод (температура ниже порога, °C).</summary>
    Cold,

    /// <summary>Жара (температура выше порога, °C).</summary>
    Heat,

    /// <summary>Токсичность (безразмерный уровень 0..1).</summary>
    Toxicity,
}

/// <summary>Упрощённая стадия острой лучевой болезни по накопленной дозе.</summary>
public enum RadiationSicknessStage
{
    /// <summary>Клинически значимых эффектов нет.</summary>
    None,

    /// <summary>Продромальный период (тошнота, слабость, изменения крови).</summary>
    Prodromal,

    /// <summary>Лёгкая степень лучевой болезни.</summary>
    Mild,

    /// <summary>Средняя степень лучевой болезни.</summary>
    Moderate,

    /// <summary>Тяжёлая степень лучевой болезни.</summary>
    Severe,

    /// <summary>Крайне тяжёлая степень.</summary>
    VerySevere,

    /// <summary>Летальная доза без интенсивной терапии.</summary>
    Lethal,
}
