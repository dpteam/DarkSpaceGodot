using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Неизменяемый каталог жидкостей: настройки по идентификатору и парные взаимодействия.
/// </summary>
/// <remarks>
/// <para>
/// Аналог таблицы настроек прототипа <c>FlowingLiquidAgent</c>: игра конфигурирует жидкости
/// данными, а не кодом. Каталог не зависит от времени/сида, поэтому одинаковый набор настроек
/// всегда даёт одинаковую симуляцию; порядок обхода (<see cref="All"/>) — по возрастанию
/// идентификатора, чтобы ничего не зависело от порядка регистрации.
/// </para>
/// <para>
/// Профили течения (<see cref="ResolveFlow"/>) вычисляются один раз при создании каталога и
/// учитывают <see cref="LiquidSettings.FlowsAs"/>: кислота может течь как вода, оставаясь кислотой
/// для испарения, блоков и реакций.
/// </para>
/// </remarks>
public sealed class LiquidCatalog
{
    /// <summary>Максимальная длина цепочки <see cref="LiquidSettings.FlowsAs"/> (защита от циклов).</summary>
    private const int MaxFlowsAsDepth = 4;

    private readonly Dictionary<LiquidId, LiquidSettings> _settings;
    private readonly Dictionary<LiquidId, LiquidSettings> _flowProfiles;
    private readonly Dictionary<(LiquidId Low, LiquidId High), LiquidInteraction> _interactions;
    private readonly LiquidSettings[] _ordered;
    private readonly LiquidInteraction[] _orderedInteractions;

    /// <summary>Создаёт каталог из настроек и (необязательно) взаимодействий.</summary>
    /// <param name="settings">Настройки жидкостей; идентификаторы должны быть уникальны.</param>
    /// <param name="interactions">Парные взаимодействия (порядок в паре не важен).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="settings"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если настройки противоречивы или дублируются.</exception>
    public LiquidCatalog(IEnumerable<LiquidSettings> settings, IEnumerable<LiquidInteraction>? interactions = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = new Dictionary<LiquidId, LiquidSettings>();
        foreach (LiquidSettings item in settings)
        {
            ArgumentNullException.ThrowIfNull(item);
            LiquidSettings clamped = item.Clamped();
            clamped.Validate();
            if (!_settings.TryAdd(clamped.Id, clamped))
            {
                throw new ArgumentException($"Жидкость {clamped.Id} уже зарегистрирована.", nameof(settings));
            }
        }

        var ordered = new List<LiquidSettings>(_settings.Values);
        ordered.Sort(static (a, b) => a.Id.CompareTo(b.Id));
        _ordered = ordered.ToArray();

        _interactions = new Dictionary<(LiquidId Low, LiquidId High), LiquidInteraction>();
        if (interactions is not null)
        {
            foreach (LiquidInteraction interaction in interactions)
            {
                ArgumentNullException.ThrowIfNull(interaction);
                interaction.Validate();
                (LiquidId low, LiquidId high) = interaction.Key();
                if (!_interactions.TryAdd((low, high), interaction))
                {
                    throw new ArgumentException($"Взаимодействие {low} + {high} уже задано.", nameof(interactions));
                }
            }
        }

        var orderedInteractions = new List<LiquidInteraction>(_interactions.Values);
        orderedInteractions.Sort(static (a, b) =>
        {
            (LiquidId aLow, LiquidId aHigh) = a.Key();
            (LiquidId bLow, LiquidId bHigh) = b.Key();
            int byLow = aLow.CompareTo(bLow);
            return byLow != 0 ? byLow : aHigh.CompareTo(bHigh);
        });
        _orderedInteractions = orderedInteractions.ToArray();

        _flowProfiles = BuildFlowProfiles();
    }

    /// <summary>Каталог по умолчанию: вода, лава, кислота и их реакции.</summary>
    public static LiquidCatalog Default { get; } = CreateDefault();

    /// <summary>Число зарегистрированных жидкостей.</summary>
    public int Count => _ordered.Length;

    /// <summary>Жидкости в детерминированном порядке (по возрастанию идентификатора).</summary>
    public IReadOnlyList<LiquidSettings> All => _ordered;

    /// <summary>Взаимодействия в детерминированном порядке.</summary>
    public IReadOnlyList<LiquidInteraction> Interactions => _orderedInteractions;

    /// <summary>Возвращает каталог с добавленной или заменённой жидкостью.</summary>
    /// <param name="settings">Настройки жидкости.</param>
    public LiquidCatalog With(LiquidSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var list = new List<LiquidSettings>(_ordered.Length + 1);
        foreach (LiquidSettings existing in _ordered)
        {
            if (existing.Id != settings.Id)
            {
                list.Add(existing);
            }
        }

        list.Add(settings);
        return new LiquidCatalog(list, _orderedInteractions);
    }

    /// <summary>Возвращает каталог с добавленным взаимодействием.</summary>
    /// <param name="interaction">Взаимодействие жидкостей.</param>
    /// <exception cref="ArgumentException">Если пара жидкостей уже описана — замену делайте новым каталогом осознанно.</exception>
    public LiquidCatalog WithInteraction(LiquidInteraction interaction)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        (LiquidId low, LiquidId high) = interaction.Key();
        foreach (LiquidInteraction existing in _orderedInteractions)
        {
            (LiquidId existingLow, LiquidId existingHigh) = existing.Key();
            if (existingLow == low && existingHigh == high)
            {
                throw new ArgumentException(
                    $"Взаимодействие {low} + {high} уже задано в каталоге.",
                    nameof(interaction));
            }
        }

        var list = new List<LiquidInteraction>(_orderedInteractions.Length + 1);
        list.AddRange(_orderedInteractions);
        list.Add(interaction);
        return new LiquidCatalog(_ordered, list);
    }

    /// <summary>Пытается получить настройки жидкости.</summary>
    /// <param name="id">Идентификатор жидкости.</param>
    /// <param name="settings">Настройки, если жидкость зарегистрирована.</param>
    public bool TryGet(LiquidId id, out LiquidSettings settings) => _settings.TryGetValue(id, out settings!);

    /// <summary>Возвращает настройки жидкости.</summary>
    /// <param name="id">Идентификатор жидкости.</param>
    /// <exception cref="KeyNotFoundException">Если жидкость не зарегистрирована.</exception>
    public LiquidSettings Get(LiquidId id)
    {
        if (!_settings.TryGetValue(id, out LiquidSettings? settings))
        {
            throw new KeyNotFoundException($"Жидкость {id} не зарегистрирована в каталоге.");
        }

        return settings;
    }

    /// <summary>
    /// Профиль течения жидкости с учётом <see cref="LiquidSettings.FlowsAs"/>: скорости и пороги
    /// могут быть взяты у «родителя», остальные свойства остаются своими.
    /// </summary>
    /// <param name="id">Идентификатор жидкости.</param>
    /// <exception cref="KeyNotFoundException">Если жидкость не зарегистрирована.</exception>
    public LiquidSettings ResolveFlow(LiquidId id)
    {
        if (_flowProfiles.TryGetValue(id, out LiquidSettings? profile))
        {
            return profile;
        }

        throw new KeyNotFoundException($"Жидкость {id} не зарегистрирована в каталоге.");
    }

    /// <summary>Пытается найти взаимодействие двух жидкостей (порядок не важен).</summary>
    /// <param name="first">Первая жидкость.</param>
    /// <param name="second">Вторая жидкость.</param>
    /// <param name="interaction">Найденное взаимодействие.</param>
    public bool TryGetInteraction(LiquidId first, LiquidId second, out LiquidInteraction interaction)
    {
        if (first.IsNone || second.IsNone || first.Value == second.Value)
        {
            interaction = null!;
            return false;
        }

        (LiquidId low, LiquidId high) = first.Value <= second.Value ? (first, second) : (second, first);
        return _interactions.TryGetValue((low, high), out interaction!);
    }

    /// <summary>Создаёт каталог по умолчанию: вода, лава, кислота, лава+вода → камень, кислота+вода → вода.</summary>
    public static LiquidCatalog CreateDefault()
    {
        var settings = new[]
        {
            new LiquidSettings
            {
                Id = LiquidId.Water,
                Title = "вода",
                DownSpeed = 1.0,
                SideSpeed = 0.6,
                UpSpeed = 0.5,
                Full = 8,
                OverflowFull = 10,
                Max = 12,
                PressurePerLevel = 0.5,
            },
            new LiquidSettings
            {
                Id = LiquidId.Lava,
                Title = "лава",
                DownSpeed = 0.5,
                SideSpeed = 0.25,
                UpSpeed = 0.25,
                Full = 8,
                OverflowFull = 10,
                Max = 12,
                PressurePerLevel = 0.25,
                BlockGenerationChance = 0.02,
                MinBlockLevel = 1,
                BlockMaterialId = LiquidBlockMaterials.Basalt,
            },
            new LiquidSettings
            {
                Id = LiquidId.Acid,
                Title = "кислота",
                FlowsAs = LiquidId.Water,
                EvaporationChance = 0.01,
            },
        };

        var interactions = new[]
        {
            new LiquidInteraction
            {
                First = LiquidId.Lava,
                Second = LiquidId.Water,
                ProducesSolid = true,
                BlockMaterialId = LiquidBlockMaterials.Stone,
            },
            new LiquidInteraction
            {
                First = LiquidId.Acid,
                Second = LiquidId.Water,
                ProducesSolid = false,
                ResultLiquid = LiquidId.Water,
            },
        };

        return new LiquidCatalog(settings, interactions);
    }

    /// <summary>Строит профили течения с учётом цепочек <see cref="LiquidSettings.FlowsAs"/>.</summary>
    private Dictionary<LiquidId, LiquidSettings> BuildFlowProfiles()
    {
        var profiles = new Dictionary<LiquidId, LiquidSettings>(_ordered.Length);
        foreach (LiquidSettings settings in _ordered)
        {
            LiquidId current = settings.Id;
            LiquidSettings source = settings;
            for (int depth = 0; depth < MaxFlowsAsDepth; depth++)
            {
                LiquidId next = source.FlowsAs;
                if (next.IsNone || next.Value == current.Value || !_settings.TryGetValue(next, out LiquidSettings? parent))
                {
                    break;
                }

                current = next;
                source = parent;
            }

            profiles[settings.Id] = source.Id == settings.Id
                ? settings
                : settings with
                {
                    DownSpeed = source.DownSpeed,
                    SideSpeed = source.SideSpeed,
                    UpSpeed = source.UpSpeed,
                    Trivial = source.Trivial,
                    Full = source.Full,
                    OverflowFull = source.OverflowFull,
                    Max = source.Max,
                    PressurePerLevel = source.PressurePerLevel,
                };
        }

        return profiles;
    }
}