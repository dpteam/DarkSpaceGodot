using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Language;

/// <summary>
/// Состояние изучения языков в мире: прогресс по каждому сиду языка.
/// </summary>
/// <remarks>
/// Не входит в <c>WorldSimulation</c> и не сериализуется автоматически; для сохранения
/// используйте <see cref="AlienLearningSaveState"/>. Экземпляр не потокобезопасен.
/// </remarks>
public sealed class AlienLanguageLearningState
{
    private readonly Dictionary<ulong, AlienLanguageLearning> _bySeed = new();
    private readonly List<AlienLanguageLearning> _order = new();

    /// <summary>Создаёт состояние для мирового сида.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public AlienLanguageLearningState(ulong worldSeed)
    {
        WorldSeed = worldSeed;
    }

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Число языков, для которых есть прогресс.</summary>
    public int Count => _order.Count;

    /// <summary>Прогресс по языкам в порядке первого обращения.</summary>
    public IReadOnlyList<AlienLanguageLearning> Entries => _order.AsReadOnly();

    /// <summary>Возвращает прогресс языка, создавая его при первом обращении.</summary>
    /// <param name="language">Язык (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="language"/> равен <see langword="null"/>.</exception>
    public AlienLanguageLearning GetOrCreate(AlienLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (_bySeed.TryGetValue(language.Seed, out AlienLanguageLearning? cached))
        {
            return cached;
        }

        var created = new AlienLanguageLearning(language);
        _bySeed[language.Seed] = created;
        _order.Add(created);
        return created;
    }

    /// <summary>Возвращает прогресс языка, создавая его с заданным классом переводчика.</summary>
    /// <param name="language">Язык.</param>
    /// <param name="tier">Начальный класс переводчика.</param>
    public AlienLanguageLearning GetOrCreate(AlienLanguage language, AlienTranslatorTier tier)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (_bySeed.TryGetValue(language.Seed, out AlienLanguageLearning? cached))
        {
            return cached;
        }

        var created = new AlienLanguageLearning(language, tier);
        _bySeed[language.Seed] = created;
        _order.Add(created);
        return created;
    }

    /// <summary>Пытается получить прогресс языка из кэша без создания.</summary>
    /// <param name="languageSeed">Сид языка.</param>
    /// <param name="learning">Найденный прогресс или <see langword="null"/>.</param>
    public bool TryGet(ulong languageSeed, out AlienLanguageLearning? learning)
        => _bySeed.TryGetValue(languageSeed, out learning);

    /// <summary>Очищает состояние.</summary>
    public void Clear()
    {
        _bySeed.Clear();
        _order.Clear();
    }

    /// <summary>Создаёт снимок состояния для JSON-сохранения (schema 1).</summary>
    public AlienLearningSaveState Capture() => AlienLearningSaveState.Capture(this);

    /// <summary>Добавляет восстановленный из сохранения прогресс (используется загрузчиком).</summary>
    /// <param name="learning">Прогресс языка.</param>
    internal void AddRestored(AlienLanguageLearning learning)
    {
        ArgumentNullException.ThrowIfNull(learning);
        if (_bySeed.ContainsKey(learning.LanguageSeed))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                $"Дублирующийся язык в сохранении: {learning.LanguageSeed}.");
        }

        _bySeed[learning.LanguageSeed] = learning;
        _order.Add(learning);
    }
}
