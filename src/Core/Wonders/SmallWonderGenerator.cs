using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Детерминированный генератор площадок маленьких чудес.
/// </summary>
/// <remarks>
/// <para>
/// Результат зависит только от <c>(worldSeed, galaxyIndex, systemIndex, realm, siteIndex)</c>,
/// списка израсходованных одноразовых чудес и <see cref="SmallWonderGenerationConfig"/>. Системный
/// ГПСЧ и часы не используются: выбор идёт взвешенным розыгрышем на производных хешах
/// <see cref="SmallWonderSeeds"/>, позиции — на <see cref="DeterministicRandom"/> с производным сидом.
/// </para>
/// <para>
/// Порядок вывода — порядок взвешенного выбора (обычно от частых к редким). Повторный вызов с теми
/// же аргументами возвращает идентичный список экземпляров.
/// </para>
/// </remarks>
public static class SmallWonderGenerator
{
    /// <summary>Генерирует площадку чудес для пространства.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="realm">Пространство площадки.</param>
    /// <param name="siteIndex">Индекс площадки внутри пространства (станция, тело, зона).</param>
    /// <param name="excludedIds">Идентификаторы израсходованных одноразовых чудес; <see langword="null"/> — нет исключений.</param>
    /// <param name="config">Настройки; <see langword="null"/> — <see cref="SmallWonderGenerationConfig.Default"/>.</param>
    /// <returns>Площадка с копией выбранных экземпляров.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если адрес площадки или конфигурация некорректны.</exception>
    public static SmallWonderSite GenerateSite(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        SmallWonderRealm realm,
        int siteIndex,
        IReadOnlyCollection<string>? excludedIds = null,
        SmallWonderGenerationConfig? config = null)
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

        SmallWonderGenerationConfig effective = config ?? SmallWonderGenerationConfig.Default;
        effective.Validate();

        var excluded = new HashSet<string>(StringComparer.Ordinal);
        if (excludedIds is not null)
        {
            foreach (string id in excludedIds)
            {
                if (!string.IsNullOrEmpty(id))
                {
                    excluded.Add(id);
                }
            }
        }

        IReadOnlyList<SmallWonderDefinition> realmCatalog = SmallWonderCatalog.ByRealm(realm);
        var remaining = new List<SmallWonderDefinition>(realmCatalog.Count);
        for (int i = 0; i < realmCatalog.Count; i++)
        {
            SmallWonderDefinition definition = realmCatalog[i];
            if (!excluded.Contains(definition.Id))
            {
                remaining.Add(definition);
            }
        }

        int target = Math.Min(effective.WondersPerSite, remaining.Count);
        ulong root = SmallWonderSeeds.Root(worldSeed);
        ulong siteKey = SmallWonderSeeds.PackSite(galaxyIndex, systemIndex, realm, siteIndex);
        ulong siteSeed = SmallWonderSeeds.For(root, realm, siteKey, SmallWonderSeeds.PurposeSiteSeed, 0);
        var chosen = new List<SmallWonderInstance>(target);
        for (int slot = 0; slot < target; slot++)
        {
            SmallWonderDefinition? picked = PickWeighted(
                root,
                realm,
                siteKey,
                slot,
                remaining);
            if (picked is null)
            {
                break;
            }

            remaining.Remove(picked);
            ulong instanceSeed = SmallWonderSeeds.For(
                root,
                realm,
                siteKey,
                SmallWonderSeeds.PurposeInstanceSeed,
                slot);
            ulong identity = SmallWonderSeeds.For(
                root,
                realm,
                siteKey,
                SmallWonderSeeds.PurposeIdentity,
                slot);
            Vector3D position = BuildPosition(picked, realm, instanceSeed, effective);
            chosen.Add(new SmallWonderInstance(identity, picked, position, instanceSeed));
        }

        return new SmallWonderSite(worldSeed, galaxyIndex, systemIndex, realm, siteIndex, siteSeed, chosen);
    }

    private static SmallWonderDefinition? PickWeighted(
        ulong root,
        SmallWonderRealm realm,
        ulong siteKey,
        int slot,
        IReadOnlyList<SmallWonderDefinition> remaining)
    {
        if (remaining.Count == 0)
        {
            return null;
        }

        int totalWeight = 0;
        for (int i = 0; i < remaining.Count; i++)
        {
            totalWeight += SmallWonderCatalog.WeightOf(remaining[i].Rarity);
        }

        ulong rollHash = SmallWonderSeeds.For(root, realm, siteKey, SmallWonderSeeds.PurposePick, slot);
        int roll = (int)(rollHash % (ulong)totalWeight);
        for (int i = 0; i < remaining.Count; i++)
        {
            roll -= SmallWonderCatalog.WeightOf(remaining[i].Rarity);
            if (roll < 0)
            {
                return remaining[i];
            }
        }

        // Недостижимо при положительных весах; оставлено как защита от будущих правок таблицы.
        return remaining[remaining.Count - 1];
    }

    private static Vector3D BuildPosition(
        SmallWonderDefinition definition,
        SmallWonderRealm realm,
        ulong seed,
        SmallWonderGenerationConfig config)
    {
        if (!definition.HasPosition)
        {
            return Vector3D.Zero;
        }

        double radius = config.RadiusFor(realm);
        var random = new DeterministicRandom(seed);
        double angle = random.NextDouble(0.0, Math.Tau);
        double distance = Math.Sqrt(random.NextDouble()) * radius * 0.85;
        double x = Math.Round(Math.Cos(angle) * distance, 4);
        double z = Math.Round(Math.Sin(angle) * distance, 4);

        // Космос размещаем в плоскости орбиты, станцию и поверхность — в локальной плоскости XZ.
        return realm == SmallWonderRealm.Space
            ? new Vector3D(x, z, 0.0)
            : new Vector3D(x, 0.0, z);
    }
}
