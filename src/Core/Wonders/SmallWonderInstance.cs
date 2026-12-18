using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Экземпляр маленького чуда на конкретной площадке: описание, позиция и производный сид.
/// </summary>
/// <remarks>
/// Позиция задана в единицах площадки: а.е. для космоса, метры для станции и поверхности.
/// Для наблюдений (<see cref="SmallWonderDefinition.HasPosition"/> равно <see langword="false"/>)
/// позиция равна нулю и не используется.
/// </remarks>
public sealed class SmallWonderInstance
{
    /// <summary>Создаёт экземпляр чуда.</summary>
    /// <param name="id">Стабильный идентификатор экземпляра.</param>
    /// <param name="definition">Описание чуда.</param>
    /// <param name="position">Позиция в единицах площадки.</param>
    /// <param name="seed">Производный сид экземпляра.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если позиция содержит нечисловые компоненты.</exception>
    public SmallWonderInstance(ulong id, SmallWonderDefinition definition, Vector3D position, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!double.IsFinite(position.X) || !double.IsFinite(position.Y) || !double.IsFinite(position.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(position), position, "Позиция чуда должна быть конечной.");
        }

        Id = id;
        Definition = definition;
        Position = position;
        Seed = seed;
    }

    /// <summary>Стабильный идентификатор экземпляра в пределах площадки.</summary>
    public ulong Id { get; }

    /// <summary>Описание чуда.</summary>
    public SmallWonderDefinition Definition { get; }

    /// <summary>Позиция в единицах площадки (а.е. для космоса, метры для станции и поверхности).</summary>
    public Vector3D Position { get; }

    /// <summary>Производный сид экземпляра.</summary>
    public ulong Seed { get; }

    /// <summary>Радиус срабатывания в единицах площадки.</summary>
    public double TriggerRadius => Definition.TriggerRadius;

    /// <summary>Выдержка в радиусе, секунды.</summary>
    public double DwellSeconds => Definition.DwellSeconds;

    /// <summary>Использует ли экземпляр позицию на площадке.</summary>
    public bool HasPosition => Definition.HasPosition;

    /// <summary>Расстояние от точки до чуда в единицах площадки.</summary>
    /// <param name="position">Точка в тех же единицах.</param>
    /// <returns>Неотрицательное расстояние; для наблюдений — ноль.</returns>
    public double DistanceTo(Vector3D position) => HasPosition ? (Position - position).Length : 0.0;
}

/// <summary>
/// Сгенерированная площадка маленьких чудес: адрес, сид и упорядоченный список экземпляров.
/// </summary>
/// <remarks>
/// Площадка — это не сцена и не загрузочный экран: это набор данных для уже существующего
/// бесшовного пространства (система, станция, тело). Хост сам решает, как показать точки
/// интереса и когда сообщить о наблюдении.
/// </remarks>
public sealed class SmallWonderSite
{
    private readonly SmallWonderInstance[] _wonders;

    /// <summary>Создаёт площадку с копией списка чудес.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="realm">Пространство площадки.</param>
    /// <param name="siteIndex">Индекс площадки.</param>
    /// <param name="seed">Сид площадки.</param>
    /// <param name="wonders">Экземпляры чудес.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если адрес площадки некорректен.</exception>
    /// <exception cref="ArgumentNullException">Если <paramref name="wonders"/> равен <see langword="null"/>.</exception>
    public SmallWonderSite(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        SmallWonderRealm realm,
        int siteIndex,
        ulong seed,
        IReadOnlyList<SmallWonderInstance> wonders)
    {
        if (galaxyIndex < 0 || galaxyIndex > 255)
        {
            throw new ArgumentOutOfRangeException(nameof(galaxyIndex), galaxyIndex, "Индекс галактики должен быть 0–255.");
        }

        if (systemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(systemIndex), systemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (siteIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(siteIndex), siteIndex, "Индекс площадки не может быть отрицательным.");
        }

        if (!Enum.IsDefined(typeof(SmallWonderRealm), realm))
        {
            throw new ArgumentOutOfRangeException(nameof(realm), realm, "Неизвестное пространство маленького чуда.");
        }

        ArgumentNullException.ThrowIfNull(wonders);
        if (wonders.Count > SmallWonderGenerationConfig.MaxWondersPerSite)
        {
            throw new ArgumentOutOfRangeException(
                nameof(wonders),
                wonders.Count,
                $"На площадке может быть не больше {SmallWonderGenerationConfig.MaxWondersPerSite} чудес.");
        }

        _wonders = new SmallWonderInstance[wonders.Count];
        for (int i = 0; i < wonders.Count; i++)
        {
            _wonders[i] = wonders[i] ?? throw new ArgumentException("Список чудес не может содержать null.", nameof(wonders));
        }

        WorldSeed = worldSeed;
        GalaxyIndex = galaxyIndex;
        SystemIndex = systemIndex;
        Realm = realm;
        SiteIndex = siteIndex;
        Seed = seed;
    }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; }

    /// <summary>Пространство площадки.</summary>
    public SmallWonderRealm Realm { get; }

    /// <summary>Индекс площадки (станция, тело, зона).</summary>
    public int SiteIndex { get; }

    /// <summary>Сид площадки.</summary>
    public ulong Seed { get; }

    /// <summary>Чудеса площадки в порядке выбора.</summary>
    public IReadOnlyList<SmallWonderInstance> Wonders => _wonders;

    /// <summary>Число чудес на площадке.</summary>
    public int Count => _wonders.Length;

    /// <summary>Находит экземпляр по идентификатору чуда.</summary>
    /// <param name="wonderId">Идентификатор чуда из каталога.</param>
    /// <returns>Экземпляр или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="wonderId"/> равен <see langword="null"/>.</exception>
    public SmallWonderInstance? Find(string wonderId)
    {
        ArgumentNullException.ThrowIfNull(wonderId);
        for (int i = 0; i < _wonders.Length; i++)
        {
            if (string.Equals(_wonders[i].Definition.Id, wonderId, StringComparison.Ordinal))
            {
                return _wonders[i];
            }
        }

        return null;
    }
}
