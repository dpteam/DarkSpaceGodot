using System;

namespace DarkSpace.Core.Biosphere;

/// <summary>Типизированные коды ошибок модуля биосферы (JSON/состояние).</summary>
public enum BiosphereErrorCode
{
    /// <summary>Ошибки нет.</summary>
    None = 0,

    /// <summary>Пустой JSON.</summary>
    EmptyJson = 1,

    /// <summary>Повреждённый или неполный JSON.</summary>
    CorruptedJson = 2,

    /// <summary>Неподдерживаемая версия схемы сохранения.</summary>
    UnsupportedVersion = 3,

    /// <summary>Неизвестный тип планеты.</summary>
    UnknownPlanetType = 4,

    /// <summary>Неизвестный биом атмосферы.</summary>
    UnknownBiome = 5,

    /// <summary>Неизвестный сезон.</summary>
    UnknownSeason = 6,

    /// <summary>Неизвестный тип патча/вид флоры.</summary>
    UnknownFloraValue = 7,

    /// <summary>Неизвестный тип оазиса/источник воды/функция/событие.</summary>
    UnknownOasisValue = 8,

    /// <summary>Неизвестная роль/поведение/миграция фауны.</summary>
    UnknownFaunaValue = 9,

    /// <summary>Неизвестный класс плотности/тир.</summary>
    UnknownLabel = 10,

    /// <summary>Нефинитное числовое значение.</summary>
    InvalidNumericValue = 11,

    /// <summary>Значение вне допустимого диапазона.</summary>
    InvalidRange = 12,

    /// <summary>Некорректный список (null, пустой элемент, битая строка).</summary>
    InvalidList = 13,

    /// <summary>Дублирующийся идентификатор.</summary>
    DuplicateId = 14,

    /// <summary>Несогласованное состояние (флаги/списки/планета).</summary>
    InconsistentState = 15,
}

/// <summary>
/// Типизированное исключение модуля биосферы с машиночитаемым кодом <see cref="Code"/>
/// и именем проблемного поля <see cref="Field"/>.
/// </summary>
public sealed class BiosphereException : Exception
{
    /// <summary>Создаёт типизированное исключение.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Человекочитаемое описание (русское).</param>
    /// <param name="field">Имя проблемного поля (если известно).</param>
    /// <param name="inner">Внутреннее исключение (если есть).</param>
    public BiosphereException(
        BiosphereErrorCode code,
        string message,
        string? field = null,
        Exception? inner = null)
        : base(message, inner)
    {
        Code = code;
        Field = field;
    }

    /// <summary>Машиночитаемый код ошибки.</summary>
    public BiosphereErrorCode Code { get; }

    /// <summary>Имя проблемного поля или <see langword="null"/>.</summary>
    public string? Field { get; }
}
