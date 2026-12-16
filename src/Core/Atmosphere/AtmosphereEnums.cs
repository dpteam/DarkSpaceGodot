using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Слой атмосферы планеты в модели непрерывного входа.</summary>
public enum AtmosphereLayerKind
{
    /// <summary>Тропосфера — нижний слой с падением температуры по высоте.</summary>
    Troposphere,

    /// <summary>Стратосфера — слой выше тропопаузы.</summary>
    Stratosphere,

    /// <summary>Мезосфера — слой выше стратопаузы.</summary>
    Mesosphere,

    /// <summary>Термосфера — верхний разреженный слой до кармана/границы атмосферы.</summary>
    Thermosphere,

    /// <summary>Космос — выше границы атмосферы (кармана).</summary>
    Space,
}

/// <summary>Класс плотности атмосферы по типу планеты.</summary>
public enum AtmosphereClass
{
    /// <summary>Безвоздушная планета: давления и плотности нет.</summary>
    None,

    /// <summary>Следовая атмосфера (например, ледяные миры).</summary>
    Trace,

    /// <summary>Тонкая атмосфера.</summary>
    Thin,

    /// <summary>Атмосфера земного типа.</summary>
    Standard,

    /// <summary>Плотная атмосфера экстремальных миров.</summary>
    Dense,

    /// <summary>Протяжённая плотная атмосфера газового гиганта без твёрдой поверхности.</summary>
    GasGiant,
}

/// <summary>Фаза бесшовного снижения/взлёта (подсказка для UI; состояние остаётся непрерывным).</summary>
public enum SeamlessFlightPhase
{
    /// <summary>Орбита/внеатмосферный участок.</summary>
    Orbital,

    /// <summary>Вход в атмосферу (выше тропопаузы).</summary>
    Entry,

    /// <summary>Снижение в плотных слоях.</summary>
    Descent,

    /// <summary>Заход/выравнивание у поверхности.</summary>
    Approach,

    /// <summary>Участок непосредственного касания (малые высоты).</summary>
    Touchdown,

    /// <summary>Корабль на поверхности площадки.</summary>
    Landed,

    /// <summary>Уход на второй круг/прерывание входа с набором высоты.</summary>
    GoAround,
}

/// <summary>Виды опасностей атмосферы и поверхности планеты (флаги для UI/оценки риска).</summary>
[Flags]
public enum HazardKind
{
    /// <summary>Опасностей нет.</summary>
    None = 0,

    /// <summary>Аэродинамический нагрев при входе в атмосферу.</summary>
    EntryHeating = 1 << 0,

    /// <summary>Перегрев от горячей поверхности (магма, вулканизм, горячая кора).</summary>
    SurfaceHeat = 1 << 1,

    /// <summary>Переохлаждение корпуса от холодной поверхности.</summary>
    SurfaceCold = 1 << 2,

    /// <summary>Радиация поверхности/атмосферы.</summary>
    Radiation = 1 << 3,

    /// <summary>Токсичная атмосфера/грунт.</summary>
    Toxicity = 1 << 4,

    /// <summary>Избыточное давление (без разрушения корпуса).</summary>
    Pressure = 1 << 5,

    /// <summary>Разрушение корпуса давлением/сжатием (газовый гигант).</summary>
    Crush = 1 << 6,

    /// <summary>Турбулентность/порывы ветра.</summary>
    Turbulence = 1 << 7,
}

/// <summary>Рекомендуемые меры подготовки корабля к посадке/входу (флаги для UI).</summary>
[Flags]
public enum PreparationAction
{
    /// <summary>Подготовка не требуется.</summary>
    None = 0,

    /// <summary>Активное охлаждение корпуса.</summary>
    Cooling = 1 << 0,

    /// <summary>Активный обогрев корпуса.</summary>
    Heating = 1 << 1,

    /// <summary>Теплоизоляция/защита от теплообмена с поверхностью.</summary>
    ThermalInsulation = 1 << 2,

    /// <summary>Усиленный теплозащитный щит для входа.</summary>
    ReinforcedHeatShield = 1 << 3,

    /// <summary>Снизить скорость входа (меньше нагрев и перегрузка).</summary>
    ReduceEntrySpeed = 1 << 4,

    /// <summary>Усиленный корпус под высокое давление.</summary>
    PressureHull = 1 << 5,

    /// <summary>Радиационная защита.</summary>
    RadiationShielding = 1 << 6,

    /// <summary>Фильтр токсичной атмосферы.</summary>
    ToxicFilter = 1 << 7,
}

/// <summary>Уровень риска посадки для сводки UI.</summary>
public enum LandingRiskLevel
{
    /// <summary>Безопасно при штатной подготовке.</summary>
    Safe,

    /// <summary>Требует внимания, но выполнимо.</summary>
    Caution,

    /// <summary>Опасно без специальной подготовки.</summary>
    Dangerous,

    /// <summary>Смертельно/невозможно без экстремальной подготовки или вовсе невозможно.</summary>
    Lethal,
}
