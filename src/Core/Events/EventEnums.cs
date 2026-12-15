using System;

namespace DarkSpace.Core.Events;

/// <summary>Категория карты событий «Чернильницы».</summary>
public enum EventCategory
{
    /// <summary>Проверка/бюрократия (инспектор, карантинный контроль, формы).</summary>
    Check = 0,

    /// <summary>Поломка/авария (утечка топлива, смещение груза).</summary>
    Breakdown = 1,

    /// <summary>Рынок/пошлина/сделка.</summary>
    Market = 2,

    /// <summary>Станционное событие (забастовка, тихий пассажир).</summary>
    Station = 3,

    /// <summary>Погода/космическая среда (метеоритный рой).</summary>
    Weather = 4,
}

/// <summary>Редкость карты; влияет на вес при детерминированном перемешивании колоды.</summary>
public enum EventRarity
{
    /// <summary>Частая карта.</summary>
    Common = 0,

    /// <summary>Нечастая карта.</summary>
    Uncommon = 1,

    /// <summary>Редкая карта.</summary>
    Rare = 2,
}

/// <summary>Тяжесть карты: определяет дополнительную тишину и лимит одновременных тяжёлых карт.</summary>
public enum EventSeverity
{
    /// <summary>Лёгкая карта: небольшой штраф или задержка.</summary>
    Light = 0,

    /// <summary>Средняя карта: заметный расход ресурса или времени.</summary>
    Medium = 1,

    /// <summary>Тяжёлая карта: после неё действует <see cref="EventDirectorConfig.HeavySilenceSeconds"/>.</summary>
    Heavy = 2,
}

/// <summary>Локация, в которой находится игрок; задаётся снаружи в <see cref="EventContext"/>.</summary>
public enum EventLocation
{
    /// <summary>Док станции (погрузка, причал, шлюз).</summary>
    Dock = 0,

    /// <summary>Полёт в космосе.</summary>
    Flight = 1,

    /// <summary>Поверхность планеты.</summary>
    Planet = 2,

    /// <summary>Станция вне дока (хаб, буфет, терминалы).</summary>
    Station = 3,
}

/// <summary>Битовая маска допустимых локаций карты.</summary>
[Flags]
public enum EventLocationMask
{
    /// <summary>Нигде.</summary>
    None = 0,

    /// <summary>Док станции.</summary>
    Dock = 1 << 0,

    /// <summary>Полёт.</summary>
    Flight = 1 << 1,

    /// <summary>Планета.</summary>
    Planet = 1 << 2,

    /// <summary>Станция.</summary>
    Station = 1 << 3,

    /// <summary>Все локации.</summary>
    All = Dock | Flight | Planet | Station,
}

/// <summary>Вид безопасного последствия-данных; мир напрямую не мутируется.</summary>
public enum EventEffectKind
{
    /// <summary>Изменение кредитов (отрицательное — штраф, положительное — бонус).</summary>
    CreditsDelta = 0,

    /// <summary>Изменение топлива (отрицательное — расход).</summary>
    FuelDelta = 1,

    /// <summary>Сдвиг/порча груза в единицах (неотрицательное).</summary>
    CargoShift = 2,

    /// <summary>Задержка в секундах (неотрицательная).</summary>
    DelaySeconds = 3,

    /// <summary>Текст уведомления для ленты (числовое значение равно 0).</summary>
    Notice = 4,
}
