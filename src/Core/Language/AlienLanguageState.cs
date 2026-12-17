using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Language;

/// <summary>
/// Состояние языкового модуля: кэш сгенерированных языков по сиду мира.
/// </summary>
/// <remarks>
/// Не является частью <c>WorldSimulation</c> и не сериализуется автоматически;
/// для сохранения используйте <see cref="AlienLanguageSaveState"/>. Экземпляр не потокобезопасен.
/// </remarks>
public sealed class AlienLanguageState
{
    private readonly Dictionary<ulong, AlienLanguage> _languages = new();
    private readonly List<AlienLanguage> _order = new();

    /// <summary>Создаёт состояние для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public AlienLanguageState(ulong worldSeed)
    {
        WorldSeed = worldSeed;
    }

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Число сгенерированных языков в кэше.</summary>
    public int Count => _order.Count;

    /// <summary>Языки в порядке первого обращения.</summary>
    public IReadOnlyList<AlienLanguage> Languages => _order.AsReadOnly();

    /// <summary>Возвращает язык по финальному сиду (генерирует при первом обращении).</summary>
    /// <param name="languageSeed">Финальный сид языка.</param>
    public AlienLanguage Get(ulong languageSeed)
    {
        if (_languages.TryGetValue(languageSeed, out AlienLanguage? cached))
        {
            return cached;
        }

        AlienLanguage language = AlienLanguage.Generate(WorldSeed, languageSeed);
        _languages[languageSeed] = language;
        _order.Add(language);
        return language;
    }

    /// <summary>Возвращает язык по сиду, архетипу и индексу расы (генерирует при первом обращении).</summary>
    /// <param name="languageSeed">Финальный сид языка.</param>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="raceIndex">Индекс расы в галактике.</param>
    public AlienLanguage Get(ulong languageSeed, RaceArchetype archetype, int raceIndex)
    {
        if (_languages.TryGetValue(languageSeed, out AlienLanguage? cached))
        {
            return cached;
        }

        AlienLanguage language = AlienLanguage.Generate(WorldSeed, languageSeed, archetype, raceIndex);
        _languages[languageSeed] = language;
        _order.Add(language);
        return language;
    }

    /// <summary>Возвращает язык расы (генерирует при первом обращении).</summary>
    /// <param name="archetype">Архетип расы.</param>
    /// <param name="raceIndex">Индекс расы в галактике.</param>
    public AlienLanguage ForRace(RaceArchetype archetype, int raceIndex)
    {
        ulong seed = AlienLanguage.SeedFor(WorldSeed, archetype, raceIndex);
        return Get(seed, archetype, raceIndex);
    }

    /// <summary>Пытается получить язык из кэша без генерации.</summary>
    /// <param name="languageSeed">Финальный сид языка.</param>
    /// <param name="language">Найденный язык или <see langword="null"/>.</param>
    public bool TryGet(ulong languageSeed, out AlienLanguage? language)
        => _languages.TryGetValue(languageSeed, out language);

    /// <summary>Очищает кэш.</summary>
    public void Clear()
    {
        _languages.Clear();
        _order.Clear();
    }

    /// <summary>Создаёт снимок состояния для JSON-сохранения.</summary>
    public AlienLanguageSaveState Capture() => AlienLanguageSaveState.Capture(this);
}