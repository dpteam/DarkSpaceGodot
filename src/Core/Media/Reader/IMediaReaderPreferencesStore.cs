using System;

namespace DarkSpace.Core.Media.Reader;

/// <summary>
/// Хранилище настроек панели чтения СМИ (закладки и режимы показа).
/// </summary>
/// <remarks>
/// Интерфейс отделяет чистую логику сессии от файловой системы и Godot: тесты используют
/// хранилище в памяти, а UI — тонкий адаптер над <c>user://</c>. Хранилище работает только с
/// готовой детерминированной JSON-строкой и не разбирает её само.
/// </remarks>
public interface IMediaReaderPreferencesStore
{
    /// <summary>Читает JSON настроек или <see langword="null"/>, если данных ещё нет.</summary>
    string? Read();

    /// <summary>Записывает JSON настроек.</summary>
    /// <param name="json">Детерминированная JSON-строка.</param>
    /// <returns><see langword="true"/>, если запись удалась.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    bool Write(string json);
}