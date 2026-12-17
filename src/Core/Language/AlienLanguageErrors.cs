using System;

namespace DarkSpace.Core.Language;

/// <summary>
/// Типизированное исключение модуля инопланетных языков.
/// </summary>
/// <remarks>
/// Используется для ошибок валидации, битых данных сохранения и неподдерживаемого ввода.
/// Код ошибки (<see cref="Code"/>) стабилен и пригоден для UI/тестов; текст — русский,
/// не зависит от текущей культуры.
/// </remarks>
public sealed class AlienLanguageException : Exception
{
    /// <summary>Создаёт исключение с кодом и русским текстом.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Русский текст причины.</param>
    public AlienLanguageException(AlienErrorCode code, string message)
        : base(message)
    {
        Code = code;
    }

    /// <summary>Создаёт исключение с кодом, русским текстом и внутренней причиной.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Русский текст причины.</param>
    /// <param name="innerException">Внутренняя причина.</param>
    public AlienLanguageException(AlienErrorCode code, string message, Exception innerException)
        : base(message, innerException)
    {
        Code = code;
    }

    /// <summary>Код ошибки модуля.</summary>
    public AlienErrorCode Code { get; }
}

/// <summary>Русские тексты ошибок языкового модуля (без зависимости от культуры).</summary>
public static class AlienLanguageMessages
{
    /// <summary>Возвращает общий русский текст для кода ошибки.</summary>
    /// <param name="code">Код ошибки.</param>
    public static string For(AlienErrorCode code) => code switch
    {
        AlienErrorCode.None => string.Empty,
        AlienErrorCode.InvalidParameter => "Некорректный параметр языковой операции.",
        AlienErrorCode.InvalidPhonology => "Фонология языка задана некорректно.",
        AlienErrorCode.InvalidSyllable => "Слог не соответствует фонологии языка.",
        AlienErrorCode.InvalidWord => "Слово не соответствует фонологии языка.",
        AlienErrorCode.UnsupportedCharacter => "Символ не поддерживается письменностью.",
        AlienErrorCode.InvalidGlyph => "Глиф задан некорректно.",
        AlienErrorCode.InvalidPath => "Путь глифа содержит недопустимую команду.",
        AlienErrorCode.AtlasOverflow => "Атлас глифов не вмещает все начертания.",
        AlienErrorCode.InvalidSchema => "Версия схемы сохранения не поддерживается.",
        AlienErrorCode.CorruptData => "Данные сохранения повреждены.",
        AlienErrorCode.UnknownGlyph => "Глиф с таким ключом не найден.",
        AlienErrorCode.EmptyText => "Пустой текст нельзя транскрибировать или озвучить.",
        AlienErrorCode.NotSpeakable => "Текст не удаётся преобразовать в последовательность фонем.",
        AlienErrorCode.UnknownLanguage => "Язык не найден в состоянии.",
        _ => "Языковая операция отклонена.",
    };

    /// <summary>Создаёт исключение с общим текстом для кода.</summary>
    /// <param name="code">Код ошибки.</param>
    public static AlienLanguageException Exception(AlienErrorCode code)
        => new(code, For(code));

    /// <summary>Создаёт исключение с уточнённым русским текстом.</summary>
    /// <param name="code">Код ошибки.</param>
    /// <param name="message">Уточнённый текст причины.</param>
    public static AlienLanguageException Exception(AlienErrorCode code, string message)
        => new(code, message);
}