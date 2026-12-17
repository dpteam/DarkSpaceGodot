namespace DarkSpace.Core.Localization;

/// <summary>
/// Запись о запросе отсутствующего ключа: язык интерфейса, ключ и вид запроса.
/// </summary>
/// <param name="Language">Язык, для которого запрашивалась строка.</param>
/// <param name="Key">Запрошенный ключ.</param>
/// <param name="IsPlural">Запрос был через плюральную форму (<see cref="LocalizationService.GetPlural"/>).</param>
public readonly record struct MissingKeyRecord(GameLanguage Language, string Key, bool IsPlural);
