using System;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>
/// Устройство-независимый токен ввода секретных кодов: направление, кнопка геймпада
/// или буква для текстовых слов.
/// </summary>
/// <remarks>
/// Токены не привязаны ни к клавиатуре, ни к конкретному геймпаду: слой ввода (UI) переводит
/// клавиши, кнопки и оси в эти значения через <see cref="SecretInputMap"/> или напрямую.
/// Значения стабильны и не должны меняться при сериализации/развитии каталога.
/// </remarks>
public enum SecretInputToken
{
    /// <summary>Пустой/некорректный токен (ввод игнорируется).</summary>
    None = 0,

    /// <summary>Вверх (D-pad вверх / стрелка вверх).</summary>
    Up = 1,

    /// <summary>Вниз (D-pad вниз / стрелка вниз).</summary>
    Down = 2,

    /// <summary>Влево (D-pad влево / стрелка влево).</summary>
    Left = 3,

    /// <summary>Вправо (D-pad вправо / стрелка вправо).</summary>
    Right = 4,

    /// <summary>Подтверждение: A на геймпаде, Enter/Space на клавиатуре.</summary>
    Confirm = 10,

    /// <summary>Отмена: B на геймпаде, Backspace на клавиатуре.</summary>
    Cancel = 11,

    /// <summary>Кнопка X на геймпаде.</summary>
    ActionX = 12,

    /// <summary>Кнопка Y на геймпаде.</summary>
    ActionY = 13,

    /// <summary>Start / пауза.</summary>
    Start = 14,

    /// <summary>Select / View.</summary>
    Select = 15,

    /// <summary>Левый плечевой рычаг (L1/LB).</summary>
    ShoulderLeft = 16,

    /// <summary>Правый плечевой рычаг (R1/RB).</summary>
    ShoulderRight = 17,

    /// <summary>Буква A для текстовых кодов.</summary>
    LetterA = 100,

    /// <summary>Буква B для текстовых кодов.</summary>
    LetterB = 101,

    /// <summary>Буква C для текстовых кодов.</summary>
    LetterC = 102,

    /// <summary>Буква D для текстовых кодов.</summary>
    LetterD = 103,

    /// <summary>Буква E для текстовых кодов.</summary>
    LetterE = 104,

    /// <summary>Буква F для текстовых кодов.</summary>
    LetterF = 105,

    /// <summary>Буква G для текстовых кодов.</summary>
    LetterG = 106,

    /// <summary>Буква H для текстовых кодов.</summary>
    LetterH = 107,

    /// <summary>Буква I для текстовых кодов.</summary>
    LetterI = 108,

    /// <summary>Буква J для текстовых кодов.</summary>
    LetterJ = 109,

    /// <summary>Буква K для текстовых кодов.</summary>
    LetterK = 110,

    /// <summary>Буква L для текстовых кодов.</summary>
    LetterL = 111,

    /// <summary>Буква M для текстовых кодов.</summary>
    LetterM = 112,

    /// <summary>Буква N для текстовых кодов.</summary>
    LetterN = 113,

    /// <summary>Буква O для текстовых кодов.</summary>
    LetterO = 114,

    /// <summary>Буква P для текстовых кодов.</summary>
    LetterP = 115,

    /// <summary>Буква Q для текстовых кодов.</summary>
    LetterQ = 116,

    /// <summary>Буква R для текстовых кодов.</summary>
    LetterR = 117,

    /// <summary>Буква S для текстовых кодов.</summary>
    LetterS = 118,

    /// <summary>Буква T для текстовых кодов.</summary>
    LetterT = 119,

    /// <summary>Буква U для текстовых кодов.</summary>
    LetterU = 120,

    /// <summary>Буква V для текстовых кодов.</summary>
    LetterV = 121,

    /// <summary>Буква W для текстовых кодов.</summary>
    LetterW = 122,

    /// <summary>Буква X для текстовых кодов.</summary>
    LetterX = 123,

    /// <summary>Буква Y для текстовых кодов.</summary>
    LetterY = 124,

    /// <summary>Буква Z для текстовых кодов.</summary>
    LetterZ = 125,
}

/// <summary>
/// Операции над устройство-независимыми токенами: буквы, подписи и разбор строковых имён.
/// </summary>
public static class SecretInputTokens
{
    /// <summary>Первый буквенный токен (<see cref="SecretInputToken.LetterA"/>).</summary>
    public const SecretInputToken FirstLetter = SecretInputToken.LetterA;

    /// <summary>Последний буквенный токен (<see cref="SecretInputToken.LetterZ"/>).</summary>
    public const SecretInputToken LastLetter = SecretInputToken.LetterZ;

    /// <summary>Проверяет, что токен — буква A..Z.</summary>
    /// <param name="token">Проверяемый токен.</param>
    /// <returns><see langword="true"/>, если токен буквенный.</returns>
    public static bool IsLetter(SecretInputToken token)
        => token >= FirstLetter && token <= LastLetter;

    /// <summary>Проверяет, что токен — кнопка/направление (не буква и не <see cref="SecretInputToken.None"/>).</summary>
    /// <param name="token">Проверяемый токен.</param>
    /// <returns><see langword="true"/>, если токен кнопочный.</returns>
    public static bool IsButton(SecretInputToken token)
        => token >= SecretInputToken.Up && token <= SecretInputToken.ShoulderRight;

    /// <summary>Проверяет, что токен определён и не равен <see cref="SecretInputToken.None"/>.</summary>
    /// <param name="token">Проверяемый токен.</param>
    /// <returns><see langword="true"/>, если токен допустим.</returns>
    public static bool IsDefined(SecretInputToken token)
        => IsButton(token) || IsLetter(token);

    /// <summary>Проверяет, что токен — направление.</summary>
    /// <param name="token">Проверяемый токен.</param>
    /// <returns><see langword="true"/> для Up/Down/Left/Right.</returns>
    public static bool IsDirection(SecretInputToken token)
        => token is SecretInputToken.Up or SecretInputToken.Down or SecretInputToken.Left or SecretInputToken.Right;

    /// <summary>Возвращает буквенный токен для ASCII-буквы без учёта регистра.</summary>
    /// <param name="letter">Буква латиницы A..Z или a..z.</param>
    /// <returns>Токен буквы либо <see cref="SecretInputToken.None"/> для остальных символов.</returns>
    public static SecretInputToken ForLetter(char letter)
    {
        if (letter >= 'a' && letter <= 'z')
        {
            letter = (char)(letter - ('a' - 'A'));
        }

        if (letter < 'A' || letter > 'Z')
        {
            return SecretInputToken.None;
        }

        return FirstLetter + (letter - 'A');
    }

    /// <summary>Возвращает ASCII-букву для буквенного токена.</summary>
    /// <param name="token">Токен.</param>
    /// <returns>Заглавная буква либо <c>'\0'</c> для небуквенного токена.</returns>
    public static char LetterChar(SecretInputToken token)
        => IsLetter(token) ? (char)('A' + (token - FirstLetter)) : '\0';

    /// <summary>Возвращает короткую подпись токена для интерфейса, подсказок и аудита.</summary>
    /// <param name="token">Токен.</param>
    /// <returns>Стрелка, имя кнопки или буква; для <see cref="SecretInputToken.None"/> — «·».</returns>
    public static string Describe(SecretInputToken token) => token switch
    {
        SecretInputToken.Up => "↑",
        SecretInputToken.Down => "↓",
        SecretInputToken.Left => "←",
        SecretInputToken.Right => "→",
        SecretInputToken.Confirm => "A",
        SecretInputToken.Cancel => "B",
        SecretInputToken.ActionX => "X",
        SecretInputToken.ActionY => "Y",
        SecretInputToken.Start => "START",
        SecretInputToken.Select => "SELECT",
        SecretInputToken.ShoulderLeft => "L",
        SecretInputToken.ShoulderRight => "R",
        SecretInputToken.None => "·",
        _ => IsLetter(token) ? LetterChar(token).ToString() : "·",
    };

    /// <summary>
    /// Разбирает строковое имя токена (каноническое или псевдоним): «Up», «↑», «Confirm»,
    /// «Enter», «A», «Backspace», «F1», «M» и т.п.
    /// </summary>
    /// <param name="name">Строковое имя токена (может быть <see langword="null"/>).</param>
    /// <param name="token">Найденный токен либо <see cref="SecretInputToken.None"/>.</param>
    /// <returns><see langword="true"/>, если имя распознано.</returns>
    public static bool TryParse(string? name, out SecretInputToken token)
    {
        token = SecretInputToken.None;
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string value = name.Trim();

        // Одиночные латинские буквы — всегда буквы: «a»/«x» не должны превращаться в кнопки.
        if (value.Length == 1)
        {
            SecretInputToken single = ForLetter(value[0]);
            if (single != SecretInputToken.None)
            {
                token = single;
                return true;
            }
        }

        switch (value.ToLowerInvariant())
        {
            case "up":
            case "arrowup":
            case "↑":
                token = SecretInputToken.Up;
                return true;
            case "down":
            case "arrowdown":
            case "↓":
                token = SecretInputToken.Down;
                return true;
            case "left":
            case "arrowleft":
            case "←":
                token = SecretInputToken.Left;
                return true;
            case "right":
            case "arrowright":
            case "→":
                token = SecretInputToken.Right;
                return true;
            case "confirm":
            case "enter":
            case "return":
            case "kpenter":
            case "space":
                token = SecretInputToken.Confirm;
                return true;
            case "cancel":
            case "backspace":
            case "escape":
                token = SecretInputToken.Cancel;
                return true;
            case "actionx":
            case "f3":
                token = SecretInputToken.ActionX;
                return true;
            case "actiony":
            case "f4":
                token = SecretInputToken.ActionY;
                return true;
            case "start":
            case "tab":
            case "f2":
                token = SecretInputToken.Start;
                return true;
            case "select":
            case "f1":
                token = SecretInputToken.Select;
                return true;
            case "shoulderleft":
            case "lb":
            case "pageup":
                token = SecretInputToken.ShoulderLeft;
                return true;
            case "shoulderright":
            case "rb":
            case "pagedown":
                token = SecretInputToken.ShoulderRight;
                return true;
        }

        return false;
    }

    /// <summary>Возвращает копию последовательности шагов кода.</summary>
    /// <param name="steps">Исходная последовательность (не <see langword="null"/>).</param>
    /// <returns>Новый массив токенов.</returns>
    public static SecretInputToken[] CopySteps(System.Collections.Generic.IReadOnlyList<SecretInputToken> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var copy = new SecretInputToken[steps.Count];
        for (int i = 0; i < copy.Length; i++)
        {
            copy[i] = steps[i];
        }

        return copy;
    }
}

/// <summary>
/// Перевод человекочитаемых имён клавиш/кнопок в устройство-независимые токены.
/// </summary>
/// <remarks>
/// Слой представления (например, UI-оверлей) сам переводит коды клавиш движка в эти имена
/// или вызывает <see cref="TryTokenForKeyName"/> напрямую. Ядро не знает про движок и устройства.
/// Буквы A..Z намеренно не назначены направлениям/кнопкам: они всегда означают ввод буквы.
/// </remarks>
public static class SecretInputMap
{
    /// <summary>Переводит символ текста в буквенный токен (регистр не важен).</summary>
    /// <param name="character">Введённый символ.</param>
    /// <returns>Буквенный токен либо <see cref="SecretInputToken.None"/>.</returns>
    public static SecretInputToken TokenForCharacter(char character) => SecretInputTokens.ForLetter(character);

    /// <summary>Переводит имя клавиши или кнопки в токен.</summary>
    /// <param name="keyName">Каноническое имя («Up», «Enter», «F1», «Space», «A»…) или псевдоним.</param>
    /// <param name="token">Найденный токен либо <see cref="SecretInputToken.None"/>.</param>
    /// <returns><see langword="true"/>, если имя распознано.</returns>
    public static bool TryTokenForKeyName(string? keyName, out SecretInputToken token)
        => SecretInputTokens.TryParse(keyName, out token);

    /// <summary>Канонические имена направлений и кнопок в порядке перечисления.</summary>
    public static System.Collections.Generic.IReadOnlyList<string> CanonicalButtonNames { get; } = new[]
    {
        "Up", "Down", "Left", "Right", "Confirm", "Cancel", "ActionX", "ActionY",
        "Start", "Select", "ShoulderLeft", "ShoulderRight",
    };
}
