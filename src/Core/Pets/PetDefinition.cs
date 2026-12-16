using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Pets;

/// <summary>Процедурные параметры внешности питомца (без ассетов и типов движка).</summary>
/// <param name="BodyKind">Вид тела: <c>feline</c>, <c>dino</c>, <c>crocodile</c> и т.п.</param>
/// <param name="Pattern">Процедурный узор окраса: <c>striped</c>, <c>spotted</c>, <c>plain</c> и т.п.</param>
/// <param name="HeightMeters">Высота в метрах.</param>
/// <param name="LengthMeters">Длина в метрах.</param>
/// <param name="WidthMeters">Ширина в метрах.</param>
/// <param name="PrimaryHex">Основной цвет <c>#RRGGBB</c>.</param>
/// <param name="SecondaryHex">Дополнительный цвет <c>#RRGGBB</c>.</param>
/// <param name="AccentHex">Акцентный цвет <c>#RRGGBB</c>.</param>
/// <param name="EyeSize">Относительный размер глаз (0.2…4).</param>
/// <param name="LegCount">Число лап (0…12; 0 — слизень/бесполый силуэт).</param>
/// <param name="SpikeCount">Число шипов/гребней (0…32).</param>
/// <param name="HasTail">Есть ли хвост.</param>
/// <param name="HasWings">Есть ли крылья.</param>
/// <param name="SoundKey">Ключ процедурного звука: <c>meow</c>, <c>quack</c> и т.п.</param>
public sealed record PetAppearance(
    string BodyKind,
    string Pattern,
    double HeightMeters,
    double LengthMeters,
    double WidthMeters,
    string PrimaryHex,
    string SecondaryHex,
    string AccentHex,
    double EyeSize,
    int LegCount,
    int SpikeCount,
    bool HasTail,
    bool HasWings,
    string SoundKey)
{
    /// <summary>Проверяет, что строка является цветом вида <c>#RRGGBB</c>.</summary>
    /// <param name="value">Проверяемая строка (может быть <see langword="null"/>).</param>
    public static bool IsHexColor(string? value)
    {
        if (value is null || value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < value.Length; i++)
        {
            char c = value[i];
            bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Проверяет корректность параметров внешности.</summary>
    /// <exception cref="InvalidOperationException">Если параметр вне допустимого диапазона.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(BodyKind))
        {
            throw new InvalidOperationException("Не указан BodyKind внешности.");
        }

        if (string.IsNullOrWhiteSpace(Pattern))
        {
            throw new InvalidOperationException("Не указан Pattern внешности.");
        }

        if (string.IsNullOrWhiteSpace(SoundKey))
        {
            throw new InvalidOperationException("Не указан SoundKey внешности.");
        }

        if (!IsHexColor(PrimaryHex) || !IsHexColor(SecondaryHex) || !IsHexColor(AccentHex))
        {
            throw new InvalidOperationException("Цвета внешности должны быть в формате #RRGGBB.");
        }

        if (!double.IsFinite(HeightMeters) || HeightMeters <= 0 || HeightMeters > 10)
        {
            throw new InvalidOperationException("Некорректная высота внешности.");
        }

        if (!double.IsFinite(LengthMeters) || LengthMeters <= 0 || LengthMeters > 20)
        {
            throw new InvalidOperationException("Некорректная длина внешности.");
        }

        if (!double.IsFinite(WidthMeters) || WidthMeters <= 0 || WidthMeters > 10)
        {
            throw new InvalidOperationException("Некорректная ширина внешности.");
        }

        if (!double.IsFinite(EyeSize) || EyeSize < 0.2 || EyeSize > 4.0)
        {
            throw new InvalidOperationException("Некорректный размер глаз.");
        }

        if (LegCount < 0 || LegCount > 12)
        {
            throw new InvalidOperationException("Некорректное число лап.");
        }

        if (SpikeCount < 0 || SpikeCount > 32)
        {
            throw new InvalidOperationException("Некорректное число шипов.");
        }
    }
}

/// <summary>Базовые статы питомца.</summary>
/// <param name="MaxHealth">Максимальное здоровье на 1 уровне.</param>
/// <param name="Damage">Базовый урон базовой атаки.</param>
/// <param name="MoveSpeed">Скорость перемещения, м/с.</param>
/// <param name="AttackRange">Дальность базовой атаки, м.</param>
/// <param name="Armor">Доля снижения получаемого урона (0…0.85).</param>
/// <param name="AttackCooldownSeconds">Кулдаун базовой атаки, с.</param>
/// <param name="SpecialCooldownSeconds">Кулдаун особой способности, с (0 — способности нет).</param>
/// <param name="AggroRange">Базовый радиус агрессии/обнаружения врагов, м.</param>
public sealed record PetStats(
    double MaxHealth,
    double Damage,
    double MoveSpeed,
    double AttackRange,
    double Armor,
    double AttackCooldownSeconds,
    double SpecialCooldownSeconds,
    double AggroRange)
{
    /// <summary>Максимально допустимая доля брони.</summary>
    public const double MaxArmor = 0.85;

    /// <summary>Проверяет корректность статов.</summary>
    /// <exception cref="InvalidOperationException">Если стат вне допустимого диапазона.</exception>
    public void Validate()
    {
        if (!double.IsFinite(MaxHealth) || MaxHealth <= 0)
        {
            throw new InvalidOperationException("Максимальное здоровье должно быть положительным.");
        }

        if (!double.IsFinite(Damage) || Damage <= 0)
        {
            throw new InvalidOperationException("Урон должен быть положительным.");
        }

        if (!double.IsFinite(MoveSpeed) || MoveSpeed <= 0)
        {
            throw new InvalidOperationException("Скорость должна быть положительной.");
        }

        if (!double.IsFinite(AttackRange) || AttackRange <= 0)
        {
            throw new InvalidOperationException("Дальность атаки должна быть положительной.");
        }

        if (!double.IsFinite(Armor) || Armor < 0 || Armor > MaxArmor)
        {
            throw new InvalidOperationException("Броня должна быть в диапазоне 0…0.85.");
        }

        if (!double.IsFinite(AttackCooldownSeconds) || AttackCooldownSeconds <= 0)
        {
            throw new InvalidOperationException("Кулдаун базовой атаки должен быть положительным.");
        }

        if (!double.IsFinite(SpecialCooldownSeconds) || SpecialCooldownSeconds < 0)
        {
            throw new InvalidOperationException("Кулдаун особой способности не может быть отрицательным.");
        }

        if (!double.IsFinite(AggroRange) || AggroRange <= 0)
        {
            throw new InvalidOperationException("Радиус агрессии должен быть положительным.");
        }
    }
}

/// <summary>Один эффект способности питомца (данные, без привязки к боевому движку).</summary>
/// <param name="Kind">Вид эффекта.</param>
/// <param name="Target">Получатель эффекта.</param>
/// <param name="Amount">Сила эффекта (урон/лечение/щит или доля замедления/метки).</param>
/// <param name="Duration">Длительность эффекта в секундах (0 — мгновенный).</param>
public sealed record PetAbilityEffectDefinition(
    PetEffectKind Kind,
    PetEffectTarget Target,
    double Amount,
    double Duration)
{
    /// <summary>Проверяет корректность описания эффекта.</summary>
    /// <param name="context">Контекст для текста ошибки.</param>
    /// <exception cref="InvalidOperationException">Если эффект описан некорректно.</exception>
    public void Validate(string context)
    {
        if (!Enum.IsDefined(Kind))
        {
            throw new InvalidOperationException($"{context}: неизвестный вид эффекта.");
        }

        if (!Enum.IsDefined(Target))
        {
            throw new InvalidOperationException($"{context}: неизвестная цель эффекта.");
        }

        if (!double.IsFinite(Amount) || Amount < 0)
        {
            throw new InvalidOperationException($"{context}: сила эффекта не может быть отрицательной.");
        }

        if (!double.IsFinite(Duration) || Duration < 0)
        {
            throw new InvalidOperationException($"{context}: длительность эффекта не может быть отрицательной.");
        }

        switch (Kind)
        {
            case PetEffectKind.Damage:
                if (Amount <= 0)
                {
                    throw new InvalidOperationException($"{context}: урон должен быть положительным.");
                }

                break;
            case PetEffectKind.Shield:
            case PetEffectKind.Heal:
                if (Amount <= 0 || Duration < 0)
                {
                    throw new InvalidOperationException($"{context}: щит/лечение должны иметь положительную силу.");
                }

                break;
            case PetEffectKind.Slow:
                if (Amount <= 0 || Amount >= 1)
                {
                    throw new InvalidOperationException($"{context}: замедление задаётся долей (0;1).");
                }

                if (Duration <= 0)
                {
                    throw new InvalidOperationException($"{context}: замедление должно иметь длительность.");
                }

                break;
            case PetEffectKind.Fear:
                if (Duration <= 0)
                {
                    throw new InvalidOperationException($"{context}: страх должен иметь длительность.");
                }

                break;
            case PetEffectKind.Mark:
                if (Amount <= 0)
                {
                    throw new InvalidOperationException($"{context}: метка должна иметь положительный бонус.");
                }

                if (Duration <= 0)
                {
                    throw new InvalidOperationException($"{context}: метка должна иметь длительность.");
                }

                break;
            case PetEffectKind.Taunt:
                if (Duration <= 0)
                {
                    throw new InvalidOperationException($"{context}: отвлечение должно иметь длительность.");
                }

                break;
        }
    }
}

/// <summary>Описание способности питомца: базовая атака или особая способность.</summary>
public sealed class PetAbilityDefinition
{
    private readonly PetAbilityEffectDefinition[] _effects;
    private readonly IReadOnlyList<PetAbilityEffectDefinition> _readOnlyEffects;

    /// <summary>Стабильный ASCII-идентификатор способности (например, <c>decoy-phantom</c>).</summary>
    public string Id { get; }

    /// <summary>Название способности для интерфейса.</summary>
    public string Title { get; }

    /// <summary>Краткое описание действия способности.</summary>
    public string Description { get; }

    /// <summary>Максимальная дальность применения/цели, м.</summary>
    public double Range { get; }

    /// <summary>Радиус области вокруг питомца для эффектов <see cref="PetEffectTarget.AllHostiles"/>, м.</summary>
    public double Radius { get; }

    /// <summary>Эффекты способности в порядке применения.</summary>
    public IReadOnlyList<PetAbilityEffectDefinition> Effects => _readOnlyEffects;

    /// <summary>Создаёт описание способности.</summary>
    /// <param name="id">Стабильный идентификатор.</param>
    /// <param name="title">Название для интерфейса.</param>
    /// <param name="description">Описание.</param>
    /// <param name="range">Дальность, м.</param>
    /// <param name="radius">Радиус области, м.</param>
    /// <param name="effects">Эффекты способности (1…4).</param>
    public PetAbilityDefinition(
        string id,
        string title,
        string description,
        double range,
        double radius,
        params PetAbilityEffectDefinition[] effects)
    {
        Id = id ?? string.Empty;
        Title = title ?? string.Empty;
        Description = description ?? string.Empty;
        Range = range;
        Radius = radius;
        _effects = effects is null
            ? Array.Empty<PetAbilityEffectDefinition>()
            : (PetAbilityEffectDefinition[])effects.Clone();
        _readOnlyEffects = Array.AsReadOnly(_effects);
    }

    /// <summary>Есть ли в способности эффект с указанным получателем.</summary>
    /// <param name="target">Получатель эффекта.</param>
    public bool HasEffectOn(PetEffectTarget target)
    {
        foreach (PetAbilityEffectDefinition effect in _effects)
        {
            if (effect.Target == target)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет корректность описания способности.</summary>
    /// <param name="context">Контекст для текста ошибки.</param>
    /// <exception cref="InvalidOperationException">Если способность описана некорректно.</exception>
    public void Validate(string context)
    {
        if (string.IsNullOrWhiteSpace(Id))
        {
            throw new InvalidOperationException($"{context}: не указан Id способности.");
        }

        if (string.IsNullOrWhiteSpace(Title))
        {
            throw new InvalidOperationException($"{context}: не указано название способности.");
        }

        if (string.IsNullOrWhiteSpace(Description))
        {
            throw new InvalidOperationException($"{context}: не указано описание способности.");
        }

        if (!double.IsFinite(Range) || Range <= 0 || Range > 1000)
        {
            throw new InvalidOperationException($"{context}: некорректная дальность способности.");
        }

        if (!double.IsFinite(Radius) || Radius < 0 || Radius > 1000)
        {
            throw new InvalidOperationException($"{context}: некорректный радиус способности.");
        }

        if (_effects.Length == 0 || _effects.Length > 4)
        {
            throw new InvalidOperationException($"{context}: у способности должно быть 1…4 эффекта.");
        }

        foreach (PetAbilityEffectDefinition effect in _effects)
        {
            effect.Validate(context);
        }
    }
}

/// <summary>Полное описание вида питомца: роль, редкость, внешность, статы, способности, характер и эволюция.</summary>
/// <remarks>
/// Объект неизменяемый (коллекции копируются в конструкторе). Все экземпляры создаются каталогом
/// <see cref="PetCatalog"/>; <see cref="Validate"/> проверяет инварианты данных.
/// </remarks>
public sealed class PetDefinition
{
    private readonly PetTrait[] _traits;
    private readonly string[] _tags;
    private readonly string[] _reactions;
    private readonly IReadOnlyList<PetTrait> _readOnlyTraits;
    private readonly IReadOnlyList<string> _readOnlyTags;
    private readonly IReadOnlyList<string> _readOnlyReactions;

    /// <summary>Глобально уникальный стабильный ключ (латиница, цифры, дефис).</summary>
    public string Key { get; }

    /// <summary>Английское имя пресета (например, <c>Decoy Cat</c>).</summary>
    public string Name { get; }

    /// <summary>Русское название для интерфейса.</summary>
    public string Title { get; }

    /// <summary>Описание вида.</summary>
    public string Description { get; }

    /// <summary>Архетип/роль питомца.</summary>
    public PetArchetype Archetype { get; }

    /// <summary>Редкость.</summary>
    public PetRarity Rarity { get; }

    /// <summary>Размер.</summary>
    public PetSize Size { get; }

    /// <summary>Процедурные параметры внешности.</summary>
    public PetAppearance Appearance { get; }

    /// <summary>Базовые статы.</summary>
    public PetStats Stats { get; }

    /// <summary>Базовая атака (использует <see cref="PetStats.Damage"/> и <see cref="PetStats.AttackRange"/>).</summary>
    public PetAbilityDefinition BasicAbility { get; }

    /// <summary>Особая способность или <see langword="null"/> у обычного компаньона.</summary>
    public PetAbilityDefinition? SpecialAbility { get; }

    /// <summary>Черты характера (1…3, без дубликатов).</summary>
    public IReadOnlyList<PetTrait> Traits => _readOnlyTraits;

    /// <summary>Теги роли/поведения (например, <c>combat</c>, <c>companion</c>).</summary>
    public IReadOnlyList<string> Tags => _readOnlyTags;

    /// <summary>Короткая «фишка»/прикол питомца для карточки и журнала.</summary>
    public string Quirk { get; }

    /// <summary>Забавные реакции (2…4 реплики) для UI/журнала.</summary>
    public IReadOnlyList<string> Reactions => _readOnlyReactions;

    /// <summary>Ключ следующей формы эволюции или <see langword="null"/>.</summary>
    public string? EvolutionKey { get; }

    /// <summary>Уровень, с которого доступна эволюция (2…<see cref="PetProgression.MaxLevel"/>).</summary>
    public int EvolutionLevel { get; }

    /// <summary>Ключ предыдущей формы, если это эволюционная форма; иначе <see langword="null"/>.</summary>
    public string? EvolvesFrom { get; }

    /// <summary>Является ли вид эволюционной формой (не встречается в дикой природе/яйцах).</summary>
    public bool IsEvolutionForm => EvolvesFrom is not null;

    /// <summary>Есть ли у питомца боевая особая способность.</summary>
    public bool HasSpecial => SpecialAbility is not null;

    /// <summary>Создаёт описание вида питомца.</summary>
    /// <param name="key">Уникальный ASCII-ключ.</param>
    /// <param name="name">Английское имя.</param>
    /// <param name="title">Русское название.</param>
    /// <param name="description">Описание.</param>
    /// <param name="archetype">Архетип.</param>
    /// <param name="rarity">Редкость.</param>
    /// <param name="size">Размер.</param>
    /// <param name="appearance">Внешность.</param>
    /// <param name="stats">Статы.</param>
    /// <param name="basicAbility">Базовая атака.</param>
    /// <param name="specialAbility">Особая способность или <see langword="null"/>.</param>
    /// <param name="traits">Черты характера.</param>
    /// <param name="tags">Теги.</param>
    /// <param name="quirk">Фишка/прикол.</param>
    /// <param name="reactions">Забавные реакции.</param>
    /// <param name="evolutionKey">Ключ следующей формы или <see langword="null"/>.</param>
    /// <param name="evolutionLevel">Уровень эволюции.</param>
    /// <param name="evolvesFrom">Ключ предыдущей формы или <see langword="null"/>.</param>
    public PetDefinition(
        string key,
        string name,
        string title,
        string description,
        PetArchetype archetype,
        PetRarity rarity,
        PetSize size,
        PetAppearance appearance,
        PetStats stats,
        PetAbilityDefinition basicAbility,
        PetAbilityDefinition? specialAbility,
        IReadOnlyList<PetTrait> traits,
        IReadOnlyList<string> tags,
        string quirk,
        IReadOnlyList<string> reactions,
        string? evolutionKey = null,
        int evolutionLevel = 5,
        string? evolvesFrom = null)
    {
        Key = key ?? string.Empty;
        Name = name ?? string.Empty;
        Title = title ?? string.Empty;
        Description = description ?? string.Empty;
        Archetype = archetype;
        Rarity = rarity;
        Size = size;
        Appearance = appearance ?? throw new ArgumentNullException(nameof(appearance));
        Stats = stats ?? throw new ArgumentNullException(nameof(stats));
        BasicAbility = basicAbility ?? throw new ArgumentNullException(nameof(basicAbility));
        SpecialAbility = specialAbility;
        _traits = traits is null ? Array.Empty<PetTrait>() : ToArray(traits);
        _tags = tags is null ? Array.Empty<string>() : ToArray(tags);
        _reactions = reactions is null ? Array.Empty<string>() : ToArray(reactions);
        _readOnlyTraits = Array.AsReadOnly(_traits);
        _readOnlyTags = Array.AsReadOnly(_tags);
        _readOnlyReactions = Array.AsReadOnly(_reactions);
        Quirk = quirk ?? string.Empty;
        EvolutionKey = evolutionKey;
        EvolutionLevel = evolutionLevel;
        EvolvesFrom = evolvesFrom;
    }

    /// <summary>Проверяет инварианты описания вида.</summary>
    /// <exception cref="InvalidOperationException">Если данные вида некорректны.</exception>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Key) || !IsSlug(Key))
        {
            throw new InvalidOperationException("Ключ питомца должен быть непустым ASCII-слагом.");
        }

        string context = $"Питомец «{Key}»";
        if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Description))
        {
            throw new InvalidOperationException($"{context}: не заполнены имя/название/описание.");
        }

        if (!Enum.IsDefined(Archetype) || !Enum.IsDefined(Rarity) || !Enum.IsDefined(Size))
        {
            throw new InvalidOperationException($"{context}: неизвестный архетип/редкость/размер.");
        }

        Appearance.Validate();
        Stats.Validate();
        BasicAbility.Validate($"{context}, базовая атака");

        if (BasicAbility.HasEffectOn(PetEffectTarget.Owner) || BasicAbility.HasEffectOn(PetEffectTarget.Self))
        {
            throw new InvalidOperationException($"{context}: базовая атака должна бить по врагу.");
        }

        if (SpecialAbility is not null)
        {
            SpecialAbility.Validate($"{context}, особая способность");
            if (Stats.SpecialCooldownSeconds <= 0)
            {
                throw new InvalidOperationException($"{context}: у особой способности должен быть положительный кулдаун.");
            }
        }
        else if (Stats.SpecialCooldownSeconds != 0)
        {
            throw new InvalidOperationException($"{context}: без особой способности кулдаун должен быть 0.");
        }

        if (_traits.Length == 0 || _traits.Length > 3)
        {
            throw new InvalidOperationException($"{context}: должно быть 1…3 черты характера.");
        }

        for (int i = 0; i < _traits.Length; i++)
        {
            if (!Enum.IsDefined(_traits[i]))
            {
                throw new InvalidOperationException($"{context}: неизвестная черта характера.");
            }

            for (int j = i + 1; j < _traits.Length; j++)
            {
                if (_traits[i] == _traits[j])
                {
                    throw new InvalidOperationException($"{context}: черта характера указана дважды.");
                }
            }
        }

        if (_tags.Length == 0)
        {
            throw new InvalidOperationException($"{context}: не указаны теги.");
        }

        for (int i = 0; i < _tags.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(_tags[i]))
            {
                throw new InvalidOperationException($"{context}: пустой тег.");
            }

            for (int j = i + 1; j < _tags.Length; j++)
            {
                if (string.Equals(_tags[i], _tags[j], StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"{context}: тег указан дважды.");
                }
            }
        }

        if (string.IsNullOrWhiteSpace(Quirk))
        {
            throw new InvalidOperationException($"{context}: не указана фишка.");
        }

        if (_reactions.Length < 2 || _reactions.Length > 4)
        {
            throw new InvalidOperationException($"{context}: должно быть 2…4 реакции.");
        }

        foreach (string reaction in _reactions)
        {
            if (string.IsNullOrWhiteSpace(reaction))
            {
                throw new InvalidOperationException($"{context}: пустая реакция.");
            }
        }

        if (EvolutionKey is not null)
        {
            if (string.IsNullOrWhiteSpace(EvolutionKey) || !IsSlug(EvolutionKey) || EvolutionKey == Key)
            {
                throw new InvalidOperationException($"{context}: некорректный ключ эволюции.");
            }

            if (EvolutionLevel < 2 || EvolutionLevel > PetProgression.MaxLevel)
            {
                throw new InvalidOperationException($"{context}: некорректный уровень эволюции.");
            }
        }

        if (EvolvesFrom is not null)
        {
            if (string.IsNullOrWhiteSpace(EvolvesFrom) || !IsSlug(EvolvesFrom) || EvolvesFrom == Key)
            {
                throw new InvalidOperationException($"{context}: некорректный ключ предыдущей формы.");
            }

            if (EvolutionKey is not null)
            {
                throw new InvalidOperationException($"{context}: эволюционная форма не должна иметь следующую эволюцию в Phase 0.");
            }
        }
    }

    /// <summary>Есть ли у питомца указанная черта характера.</summary>
    /// <param name="trait">Проверяемая черта.</param>
    public bool HasTrait(PetTrait trait)
    {
        foreach (PetTrait item in _traits)
        {
            if (item == trait)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Есть ли у питомца указанный тег.</summary>
    /// <param name="tag">Проверяемый тег.</param>
    public bool HasTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        foreach (string item in _tags)
        {
            if (string.Equals(item, tag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Проверяет, что строка — непустой ASCII-слаг из строчных букв, цифр и дефиса.</summary>
    /// <param name="value">Проверяемая строка.</param>
    public static bool IsSlug(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 48)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool allowed = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-';
            if (!allowed)
            {
                return false;
            }
        }

        return value[0] != '-' && value[^1] != '-';
    }

    /// <summary>Безопасное форматирование чисел в инвариантной культуре (для сообщений).</summary>
    internal static string FormatNumber(double value)
        => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static T[] ToArray<T>(IReadOnlyList<T> source)
    {
        var result = new T[source.Count];
        for (int i = 0; i < source.Count; i++)
        {
            result[i] = source[i];
        }

        return result;
    }
}
