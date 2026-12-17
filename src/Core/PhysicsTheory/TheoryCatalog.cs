using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.PhysicsTheory;

/// <summary>
/// Детерминированный кодекс теорий струн, бранов и квантовой гравитации Phase 0.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — чистые неизменяемые данные без внешних ассетов, случайных значений и обращений
/// ко времени системы. Порядок записей стабилен и используется тестами и будущим
/// путеводителем.
/// </para>
/// <para>
/// Формулы и константы хранятся для чтения: модуль не исполняет выражения и не подставляет
/// их в физику мира. Уровни понимания идут подряд от 0; пререквизиты образуют ацикличный
/// граф (проверяется тестами).
/// </para>
/// </remarks>
public static partial class TheoryCatalog
{
    /// <summary>Идентификатор теории струн.</summary>
    public const string StringTheoryId = "string-theory";

    /// <summary>Идентификатор теории бозонных струн.</summary>
    public const string BosonicStringTheoryId = "bosonic-string-theory";

    /// <summary>Идентификатор теории суперструн.</summary>
    public const string SuperstringTheoryId = "superstring-theory";

    /// <summary>Идентификатор гетеротической струнной теории.</summary>
    public const string HeteroticStringTheoryId = "heterotic-string-theory";

    /// <summary>Идентификатор полевой теории струн.</summary>
    public const string StringFieldTheoryId = "string-field-theory";

    /// <summary>Идентификатор квантовой струнной теории.</summary>
    public const string QuantumStringTheoryId = "quantum-string-theory";

    /// <summary>Идентификатор М-теории.</summary>
    public const string MTheoryId = "m-theory";

    /// <summary>Идентификатор теории бран.</summary>
    public const string BraneTheoryId = "brane-theory";

    /// <summary>Идентификатор теории D-бран.</summary>
    public const string DBraneTheoryId = "d-brane-theory";

    /// <summary>Идентификатор голографического принципа.</summary>
    public const string HolographicPrincipleId = "holographic-principle";

    /// <summary>Идентификатор пространства Калаби—Яу.</summary>
    public const string CalabiYauSpaceId = "calabi-yau-space";

    /// <summary>Идентификатор алгебры Каца—Муди.</summary>
    public const string KacMoodyAlgebraId = "kac-moody-algebra";

    /// <summary>Идентификатор группы Ли E₈.</summary>
    public const string E8LieGroupId = "e8-lie-group";

    /// <summary>Идентификатор суперсимметрии.</summary>
    public const string SupersymmetryId = "supersymmetry";

    /// <summary>Идентификатор супергравитации.</summary>
    public const string SupergravityId = "supergravity";

    /// <summary>Идентификатор квантовой гравитации.</summary>
    public const string QuantumGravityId = "quantum-gravity";

    /// <summary>Идентификатор петлевой квантовой гравитации.</summary>
    public const string LoopQuantumGravityId = "loop-quantum-gravity";

    /// <summary>Идентификатор теории всего.</summary>
    public const string TheoryOfEverythingId = "theory-of-everything";

    private static readonly TheoryDefinition[] Entries = BuildAll();
    private static readonly ReadOnlyDictionary<string, TheoryDefinition> Index = BuildIndex();

    /// <summary>Все теории каталога в стабильном порядке.</summary>
    public static IReadOnlyList<TheoryDefinition> All => Entries;

    /// <summary>Индекс теорий по идентификатору (ordinal, только чтение).</summary>
    public static IReadOnlyDictionary<string, TheoryDefinition> ById => Index;

    /// <summary>Число теорий в каталоге.</summary>
    public static int Count => Entries.Length;

    /// <summary>Находит теорию по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор теории.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static TheoryDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Index.TryGetValue(id, out TheoryDefinition? definition) ? definition : null;
    }

    /// <summary>Пытается найти теорию по идентификатору.</summary>
    /// <param name="id">Идентификатор теории.</param>
    /// <param name="definition">Найденная теория или <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static bool TryGet(string id, out TheoryDefinition? definition)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Index.TryGetValue(id, out definition);
    }

    /// <summary>Возвращает теорию по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор теории.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если идентификатор отсутствует в каталоге.</exception>
    public static TheoryDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!Index.TryGetValue(id, out TheoryDefinition? definition) || definition is null)
        {
            throw new KeyNotFoundException($"Теория '{id}' отсутствует в кодексе.");
        }

        return definition;
    }

    /// <summary>Возвращает теории указанной ветки в порядке каталога.</summary>
    /// <param name="branch">Ветка древа исследований.</param>
    /// <returns>Неизменяемый список теорий ветки.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если ветка не определена.</exception>
    public static IReadOnlyList<TheoryDefinition> InBranch(TheoryBranch branch)
    {
        if (!Enum.IsDefined(typeof(TheoryBranch), branch))
        {
            throw new ArgumentOutOfRangeException(nameof(branch), branch, "Неизвестная ветка теорий.");
        }

        var result = new List<TheoryDefinition>();
        foreach (TheoryDefinition definition in Entries)
        {
            if (definition.Branch == branch)
            {
                result.Add(definition);
            }
        }

        return result;
    }

    /// <summary>Базовые уровни понимания для большинства теорий.</summary>
    /// <param name="maxLevel">Максимальный уровень (3..5).</param>
    /// <param name="practitionerTitle">Название уровня 3 для конкретной теории.</param>
    /// <param name="practitionerText">Что персонаж умеет на уровне 3.</param>
    internal static TheoryUnderstandingLevel[] Levels(
        int maxLevel,
        string practitionerTitle,
        string practitionerText)
    {
        var levels = new List<TheoryUnderstandingLevel>
        {
            new(0, "Не знаком", "Слышал название, но не может объяснить даже идею."),
            new(1, "Слышал звон", "Узнаёт термины, путает струны с бранами, а гравитон с фотоном."),
            new(2, "Понимает идею", "Объясняет суть по-простому, без формул и подгонки."),
            new(3, practitionerTitle, practitionerText),
        };

        if (maxLevel >= 4)
        {
            levels.Add(new TheoryUnderstandingLevel(
                4,
                "Исследователь",
                "Самостоятельно ставит задачи и проверяет предсказания модели."));
        }

        if (maxLevel >= 5)
        {
            levels.Add(new TheoryUnderstandingLevel(
                5,
                "Архитектор",
                "Видит теорию целиком и знает, где именно она ломается."));
        }

        return levels.ToArray();
    }

    private static TheoryDefinition[] BuildAll()
    {
        var result = new List<TheoryDefinition>(18);
        result.AddRange(StringsTheories());
        result.AddRange(MTheoryTheories());
        result.AddRange(MathPhysicsTheories());
        return result.ToArray();
    }

    private static ReadOnlyDictionary<string, TheoryDefinition> BuildIndex()
    {
        var map = new Dictionary<string, TheoryDefinition>(StringComparer.Ordinal);
        foreach (TheoryDefinition definition in Entries)
        {
            if (!map.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дублирующийся идентификатор теории: {definition.Id}.");
            }
        }

        return new ReadOnlyDictionary<string, TheoryDefinition>(map);
    }

    private static partial TheoryDefinition[] StringsTheories();
    private static partial TheoryDefinition[] MTheoryTheories();
    private static partial TheoryDefinition[] MathPhysicsTheories();
}