using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Pets;

/// <summary>Строка списка питомника: запись коллекции + живые потребности активного питомца.</summary>
/// <param name="InstanceSeed">Сид экземпляра.</param>
/// <param name="Name">Имя питомца.</param>
/// <param name="DefinitionKey">Ключ вида.</param>
/// <param name="Title">Русское название вида.</param>
/// <param name="Rarity">Редкость.</param>
/// <param name="Archetype">Боевая роль.</param>
/// <param name="Size">Размер.</param>
/// <param name="Level">Уровень.</param>
/// <param name="Experience">Суммарный опыт.</param>
/// <param name="Affection">Привязанность 0…100.</param>
/// <param name="Hunger">Голод 0…100.</param>
/// <param name="Mood">Настроение 0…100.</param>
/// <param name="Fatigue">Усталость 0…100.</param>
/// <param name="IsActive">Питомец сейчас активен (следует за хозяином).</param>
/// <param name="CanEvolve">Доступна ли эволюция сейчас.</param>
/// <param name="HasSpecial">Есть ли особая способность.</param>
/// <param name="Traits">Черты характера (русские подписи).</param>
public sealed record PetNurseryRow(
    ulong InstanceSeed,
    string Name,
    string DefinitionKey,
    string Title,
    PetRarity Rarity,
    PetArchetype Archetype,
    PetSize Size,
    int Level,
    int Experience,
    double Affection,
    double Hunger,
    double Mood,
    double Fatigue,
    bool IsActive,
    bool CanEvolve,
    bool HasSpecial,
    IReadOnlyList<string> Traits);

/// <summary>
/// Чистая модель панели питомника: список питомцев (1 активный + 8 в питомнике), выбор,
/// прокрутка и текстовые подписи статов/способностей. Тестируется без движка.
/// </summary>
/// <remarks>
/// Модель — снимок данных: она не мутирует коллекцию и не шлёт команды миру. Панель только
/// отображает строки и поднимает события-намерения (сделать активным, покормить, поиграть),
/// а применяет их <c>PetCompanionHost</c> через <see cref="PetRuntime"/>.
/// </remarks>
public sealed class PetNurseryModel
{
    private readonly List<PetNurseryRow> _rows;
    private int _selectedIndex;

    private PetNurseryModel(List<PetNurseryRow> rows, ulong activeInstanceSeed)
    {
        _rows = rows;
        ActiveInstanceSeed = activeInstanceSeed;
        _selectedIndex = FindActiveIndex();
    }

    /// <summary>Строки питомника: активный питомец первым, затем остальные в порядке коллекции.</summary>
    public IReadOnlyList<PetNurseryRow> Rows => _rows;

    /// <summary>Количество питомцев в списке.</summary>
    public int Count => _rows.Count;

    /// <summary>Сид активного питомца (0 — активный не выбран).</summary>
    public ulong ActiveInstanceSeed { get; }

    /// <summary>Индекс выбранной строки (всегда в диапазоне списка; при пустом списке 0).</summary>
    public int SelectedIndex => _selectedIndex;

    /// <summary>Выбранная строка или <see langword="null"/> при пустом питомнике.</summary>
    public PetNurseryRow? Selected => _rows.Count == 0 ? null : _rows[_selectedIndex];

    /// <summary>Сколько питомцев можно держать всего (1 активный + 8 в питомнике).</summary>
    public static int MaxRosterCount => PetCollectionState.MaxRosterCount;

    /// <summary>
    /// Строит модель по коллекции. Для активного питомца подставляются живые потребности из
    /// <paramref name="activeState"/>, если сид совпадает; иначе берутся значения записи.
    /// </summary>
    /// <param name="collection">Коллекция питомцев.</param>
    /// <param name="activeState">Текущее runtime-состояние активного питомца (может быть <see langword="null"/>).</param>
    /// <returns>Снимок списка и выбранной строки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="collection"/> равен <see langword="null"/>.</exception>
    public static PetNurseryModel For(PetCollectionState collection, PetState? activeState = null)
    {
        ArgumentNullException.ThrowIfNull(collection);
        var rows = new List<PetNurseryRow>(collection.Count);
        bool activeStateMatches = activeState is not null
            && activeState.InstanceSeed != 0UL
            && collection.Find(activeState.InstanceSeed) is not null;

        foreach (OwnedPet pet in collection.Pets)
        {
            PetDefinition? definition = pet.Definition;
            if (definition is null)
            {
                continue;
            }

            bool isActive = collection.ActiveInstanceSeed == pet.InstanceSeed;
            bool live = isActive && activeStateMatches && activeState!.InstanceSeed == pet.InstanceSeed;
            double affection = live ? activeState!.Affection : pet.Affection;
            double hunger = live ? activeState!.Hunger : pet.Hunger;
            double mood = live ? activeState!.Mood : pet.Mood;
            double fatigue = live ? activeState!.Fatigue : PetRules.DefaultFatigue;
            var traits = new List<string>(definition.Traits.Count);
            foreach (PetTrait trait in definition.Traits)
            {
                traits.Add(PetNaming.TraitLabel(trait));
            }

            rows.Add(new PetNurseryRow(
                pet.InstanceSeed,
                pet.Name,
                definition.Key,
                definition.Title,
                definition.Rarity,
                definition.Archetype,
                definition.Size,
                pet.Level,
                pet.Experience,
                affection,
                hunger,
                mood,
                fatigue,
                isActive,
                pet.CanEvolve,
                definition.HasSpecial,
                traits.AsReadOnly()));
        }

        // Активный питомец — первым, остальные сохраняют порядок коллекции (детерминированно).
        int activeIndex = rows.FindIndex(row => row.IsActive);
        if (activeIndex > 0)
        {
            PetNurseryRow activeRow = rows[activeIndex];
            rows.RemoveAt(activeIndex);
            rows.Insert(0, activeRow);
        }

        return new PetNurseryModel(rows, collection.ActiveInstanceSeed);
    }

    /// <summary>Переводит выбор на следующую строку по кругу.</summary>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectNext()
    {
        if (_rows.Count == 0)
        {
            return false;
        }

        int next = (_selectedIndex + 1) % _rows.Count;
        return SetIndex(next);
    }

    /// <summary>Переводит выбор на предыдущую строку по кругу.</summary>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectPrevious()
    {
        if (_rows.Count == 0)
        {
            return false;
        }

        int next = (_selectedIndex - 1 + _rows.Count) % _rows.Count;
        return SetIndex(next);
    }

    /// <summary>Сдвигает выбор на <paramref name="delta"/> строк с клампом по краям (PgUp/PgDn).</summary>
    /// <param name="delta">Сдвиг (положительный — вниз).</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool MoveSelection(int delta)
    {
        if (_rows.Count == 0)
        {
            return false;
        }

        int next = Math.Clamp(_selectedIndex + delta, 0, _rows.Count - 1);
        return SetIndex(next);
    }

    /// <summary>Выбирает строку по индексу; некорректный индекс игнорируется.</summary>
    /// <param name="index">Индекс строки.</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool Select(int index) => SetIndex(index);

    /// <summary>Выбирает строку по сиду экземпляра; неизвестный сид игнорируется.</summary>
    /// <param name="instanceSeed">Сид экземпляра.</param>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectSeed(ulong instanceSeed)
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].InstanceSeed == instanceSeed)
            {
                return SetIndex(i);
            }
        }

        return false;
    }

    /// <summary>Выбирает активного питомца (если он есть в списке).</summary>
    /// <returns><see langword="true"/>, если выбор изменился.</returns>
    public bool SelectActive() => ActiveInstanceSeed != 0UL && SelectSeed(ActiveInstanceSeed);

    /// <summary>Возвращает верхнюю позицию окна списка, при которой выбранная строка видна.</summary>
    /// <param name="scrollTop">Текущая верхняя позиция.</param>
    /// <param name="visibleRows">Число видимых строк (&gt; 0).</param>
    /// <returns>Скорректированная верхняя позиция.</returns>
    public int EnsureVisible(int scrollTop, int visibleRows)
    {
        int rows = Math.Max(1, visibleRows);
        int maxTop = Math.Max(0, _rows.Count - rows);
        int top = Math.Clamp(scrollTop, 0, maxTop);
        if (_selectedIndex < top)
        {
            top = _selectedIndex;
        }
        else if (_selectedIndex >= top + rows)
        {
            top = _selectedIndex - rows + 1;
        }

        return Math.Clamp(top, 0, maxTop);
    }

    /// <summary>Доля прогресса до следующего уровня 0…1 (на максимуме — 1).</summary>
    /// <param name="row">Строка питомца.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="row"/> равен <see langword="null"/>.</exception>
    public static double LevelProgress(PetNurseryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Level >= PetProgression.MaxLevel)
        {
            return 1.0;
        }

        int current = PetProgression.ExperienceForLevel(row.Level);
        int next = PetProgression.ExperienceForLevel(row.Level + 1);
        int span = next - current;
        return span <= 0 ? 1.0 : Math.Clamp((double)(row.Experience - current) / span, 0.0, 1.0);
    }

    /// <summary>Строка опыта вида «опыт 350 / 600 (ур. 3)».</summary>
    /// <param name="row">Строка питомца.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="row"/> равен <see langword="null"/>.</exception>
    public static string ExperienceLabel(PetNurseryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Level >= PetProgression.MaxLevel)
        {
            return string.Create(
                CultureInfo.InvariantCulture,
                $"опыт {row.Experience} · максимум");
        }

        int next = PetProgression.ExperienceForLevel(row.Level + 1);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"опыт {row.Experience} / {next} (ур. {row.Level + 1} через {Math.Max(0, next - row.Experience)})");
    }

    /// <summary>Строка характеристик вида на уровне: здоровье, урон, скорость, броня, радиусы.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="level">Уровень.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string StatsLabel(PetDefinition definition, int level)
    {
        ArgumentNullException.ThrowIfNull(definition);
        double maxHealth = PetProgression.MaxHealth(definition, level);
        double damage = definition.Stats.Damage * PetProgression.PowerScale(level);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"HP {maxHealth:0} · урон {damage:0.0} · скор. {definition.Stats.MoveSpeed:0.0} м/с · броня {definition.Stats.Armor * 100.0:0}%");
    }

    /// <summary>Строка дальностей: атака, агрессия, защита.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string RangeLabel(PetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"атака {definition.Stats.AttackRange:0.0} м · агрессия {PetRules.AggroRange(definition):0.0} м · защита {PetRules.DefendRadius(definition):0.0} м");
    }

    /// <summary>Строка черт характера («ленивый · игривый») или «без черт».</summary>
    /// <param name="traits">Подписи черт.</param>
    public static string TraitsLabel(IReadOnlyList<string> traits)
    {
        if (traits.Count == 0)
        {
            return "без черт";
        }

        var builder = new StringBuilder();
        for (int i = 0; i < traits.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(" · ");
            }

            builder.Append(traits[i]);
        }

        return builder.ToString();
    }

    /// <summary>Строка особой способности: название и описание или «нет особой способности».</summary>
    /// <param name="definition">Описание вида.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string AbilityLabel(PetDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.SpecialAbility is not { } ability)
        {
            return "нет особой способности";
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{ability.Title}: {ability.Description} (кд {definition.Stats.SpecialCooldownSeconds:0} с)");
    }

    /// <summary>Подсказка об эволюции: готово, нужен уровень или её нет.</summary>
    /// <param name="definition">Описание вида.</param>
    /// <param name="level">Текущий уровень.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static string EvolutionLabel(PetDefinition definition, int level)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.EvolutionKey is null)
        {
            return "финальная форма";
        }

        return PetProgression.CanEvolve(definition, level)
            ? "эволюция доступна"
            : string.Create(CultureInfo.InvariantCulture, $"эволюция с ур. {definition.EvolutionLevel}");
    }

    /// <summary>Подпись потребности: «голод 42%», «усталость 10%» и т.п.</summary>
    /// <param name="label">Название потребности.</param>
    /// <param name="value">Значение 0…100.</param>
    public static string NeedLabel(string label, double value)
    {
        double safe = double.IsFinite(value) ? Math.Clamp(value, 0.0, PetRules.MaxNeed) : 0.0;
        return string.Create(CultureInfo.InvariantCulture, $"{label} {safe:0}%");
    }

    private int FindActiveIndex()
    {
        if (ActiveInstanceSeed == 0UL)
        {
            return 0;
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i].InstanceSeed == ActiveInstanceSeed)
            {
                return i;
            }
        }

        return 0;
    }

    private bool SetIndex(int index)
    {
        if (_rows.Count == 0 || index < 0 || index >= _rows.Count)
        {
            return false;
        }

        if (index == _selectedIndex)
        {
            return false;
        }

        _selectedIndex = index;
        return true;
    }
}