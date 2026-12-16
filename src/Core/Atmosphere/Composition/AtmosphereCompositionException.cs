using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Типизированные коды ошибок модуля состава атмосферы.</summary>
public enum AtmosphereErrorCode
{
    /// <summary>Ошибки нет.</summary>
    None = 0,

    /// <summary>Пустой JSON.</summary>
    EmptyJson = 1,

    /// <summary>Повреждённый или неполный JSON.</summary>
    CorruptedJson = 2,

    /// <summary>Неподдерживаемая версия схемы сохранения.</summary>
    UnsupportedVersion = 3,

    /// <summary>Неизвестный пресет.</summary>
    UnknownPreset = 4,

    /// <summary>Неизвестный тип планеты.</summary>
    UnknownPlanetType = 5,

    /// <summary>Неизвестный биом.</summary>
    UnknownBiome = 6,

    /// <summary>Неизвестный вид атмосферы.</summary>
    UnknownSpecies = 7,

    /// <summary>Некорректная доля вида (нефинитная, отрицательная, &gt; 1 или дубликат).</summary>
    InvalidFraction = 8,

    /// <summary>Сумма долей не равна 1 (в пределах допуска).</summary>
    FractionsNotNormalized = 9,

    /// <summary>Некорректное давление.</summary>
    InvalidPressure = 10,

    /// <summary>Некорректная температура.</summary>
    InvalidTemperature = 11,

    /// <summary>Некорректная гравитация.</summary>
    InvalidGravity = 12,

    /// <summary>Некорректные параметры колонки/слоёв/глубины.</summary>
    InvalidColumn = 13,

    /// <summary>Несогласованный безвоздушный мир (нулевое давление с составом/слоями или наоборот).</summary>
    InconsistentAirless = 14,

    /// <summary>Нефинитное числовое значение.</summary>
    InvalidNumericValue = 15,
}

/// <summary>
/// Типизированное исключение модуля состава атмосферы с машиночитаемым кодом <see cref="Code"/>
/// и именем проблемного поля <see cref="Field"/>.
/// </summary>
public sealed class AtmosphereCompositionException : Exception
{
    /// <summary>Создаёт типизированное исключение.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Человекочитаемое описание (русское).</param>
    /// <param name="field">Имя проблемного поля (если известно).</param>
    /// <param name="inner">Внутреннее исключение (если есть).</param>
    public AtmosphereCompositionException(
        AtmosphereErrorCode code,
        string message,
        string? field = null,
        Exception? inner = null)
        : base(message, inner!)
    {
        Code = code;
        Field = field;
    }

    /// <summary>Машиночитаемый код ошибки.</summary>
    public AtmosphereErrorCode Code { get; }

    /// <summary>Имя проблемного поля или <see langword="null"/>.</summary>
    public string? Field { get; }
}
