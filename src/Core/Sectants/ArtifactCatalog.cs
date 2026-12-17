using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Sectants;

/// <summary>Определение артефакта или инструмента изменения поверхности.</summary>
public sealed class ArtifactDefinition
{
    /// <summary>Уникальный идентификатор.</summary>
    public required string Id { get; init; }

    /// <summary>Название артефакта.</summary>
    public required string Name { get; init; }

    /// <summary>Тип артефакта.</summary>
    public ArtifactKind Kind { get; init; }

    /// <summary>Базовая цена в кредитах.</summary>
    public int BasePrice { get; init; }

    /// <summary>Оценка в permille по группам рас (индекс — <see cref="RaceValuationGroup"/>).</summary>
    public required int[] Valuations { get; init; }

    /// <summary>Инструмент изменения или окрашивания поверхности.</summary>
    public bool IsSurfaceTool => Kind is ArtifactKind.Terraformer or ArtifactKind.SurfacePainter;

    /// <summary>Лорное описание.</summary>
    public required string Description { get; init; }

    /// <summary>Возвращает оценку в permille для группы рас.</summary>
    /// <param name="group">Группа рас.</param>
    public int ValuationPermille(RaceValuationGroup group)
    {
        int index = (int)group;
        if (index < 0 || index >= Valuations.Length)
        {
            return 1000;
        }

        return Valuations[index];
    }
}

/// <summary>Каталог артефактов, инструментов и правил «жёлтых радиоволн».</summary>
public static class ArtifactCatalog
{
    /// <summary>Подпись сигнала радара над неисследованной планетой.</summary>
    public const string YellowWaveLabel = "Жёлтые радиоволны";

    /// <summary>Минимальный (по модулю) штраф отношений за кражу у чужой империи.</summary>
    public const int TheftRelationMin = -7;

    /// <summary>Максимальный (по модулю) штраф отношений за кражу у чужой империи.</summary>
    public const int TheftRelationMax = -3;

    /// <summary>Штраф отношений за кражу у Сектантов.</summary>
    public const int SectantTheftPenalty = -100;

    /// <summary>Порог permille для сигнала-артефакта.</summary>
    public const int ArtifactSignalPermille = 500;

    /// <summary>Порог permille для сигнала-инструмента.</summary>
    public const int ToolSignalPermille = 750;

    private static readonly ArtifactDefinition[] Definitions =
    {
        new()
        {
            Id = "artifact_science_folio",
            Name = "Фолианты науки",
            Kind = ArtifactKind.ScienceFolio,
            BasePrice = 1200,
            Valuations = new[] { 2000, 1000, 700, 1100, 1400, 600 },
            Description = "Записи исчезнувшей лаборатории; учёные платят вдвое.",
        },
        new()
        {
            Id = "artifact_terraformer",
            Name = "Терраформер",
            Kind = ArtifactKind.Terraformer,
            BasePrice = 4000,
            Valuations = new[] { 1600, 1200, 800, 1300, 1500, 1800 },
            Description = "Инструмент изменения климата и рельефа целой планеты.",
        },
        new()
        {
            Id = "artifact_surface_painter",
            Name = "Кисть окрашивания",
            Kind = ArtifactKind.SurfacePainter,
            BasePrice = 1800,
            Valuations = new[] { 1200, 1000, 600, 1400, 1600, 2000 },
            Description = "Меняет цвет коры и океанов; из планет делает шедевры.",
        },
        new()
        {
            Id = "artifact_ancient_relic",
            Name = "Реликвия Предтеч",
            Kind = ArtifactKind.Relic,
            BasePrice = 2500,
            Valuations = new[] { 1300, 1100, 900, 2000, 1700, 1000 },
            Description = "Символ забытого культа; мистики платят щедро.",
        },
        new()
        {
            Id = "artifact_weapon_fragment",
            Name = "Обломок оружия Архитектора",
            Kind = ArtifactKind.WeaponFragment,
            BasePrice = 1500,
            Valuations = new[] { 900, 800, 2000, 700, 1200, 900 },
            Description = "Кусок древнего орудия, который всё ещё гудит.",
        },
        new()
        {
            Id = "artifact_navigation_core",
            Name = "Навигационное ядро",
            Kind = ArtifactKind.NavigationCore,
            BasePrice = 3000,
            Valuations = new[] { 1400, 2000, 1100, 900, 1600, 1300 },
            Description = "Прокладывает маршруты сквозь нестабильные коридоры.",
        },
        new()
        {
            Id = "artifact_spice_seed",
            Name = "Семя пряности",
            Kind = ArtifactKind.SpiceSeed,
            BasePrice = 900,
            Valuations = new[] { 1200, 1500, 600, 800, 1300, 1700 },
            Description = "Живое семя редкой пряности; торговцы и Сектанты ценят его.",
        },
    };

    private static readonly Dictionary<string, ArtifactDefinition> ById = BuildIndex();

    /// <summary>Все артефакты каталога в детерминированном порядке.</summary>
    public static IReadOnlyList<ArtifactDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Число артефактов в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Находит артефакт по идентификатору; <see langword="null"/> — неизвестный.</summary>
    public static ArtifactDefinition? Find(string? id)
        => string.IsNullOrEmpty(id) ? null : ById.TryGetValue(id, out ArtifactDefinition? def) ? def : null;

    /// <summary>Возвращает артефакт по идентификатору или бросает исключение.</summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если артефакт не найден.</exception>
    public static ArtifactDefinition Get(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return Find(id) ?? throw new ArgumentOutOfRangeException(nameof(id), id, "Неизвестный артефакт.");
    }

    /// <summary>Возвращает цену продажи артефакта указанной группе рас.</summary>
    /// <param name="artifactId">Идентификатор артефакта.</param>
    /// <param name="group">Группа рас.</param>
    public static int GetSalePrice(string artifactId, RaceValuationGroup group)
    {
        ArtifactDefinition def = Get(artifactId);
        long price = (long)def.BasePrice * def.ValuationPermille(group) / 1000L;
        return (int)Math.Clamp(price, 1L, 1_000_000L);
    }

    /// <summary>Проверяет каталог на дубликаты и корректные оценки.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            ArtifactDefinition def = Definitions[i];
            if (string.IsNullOrWhiteSpace(def.Id) || !ids.Add(def.Id))
            {
                error = $"Пустой или повторный идентификатор артефакта: {def.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(def.Name) || string.IsNullOrWhiteSpace(def.Description))
            {
                error = $"Пустое название/описание артефакта: {def.Id}.";
                return false;
            }

            if (!Enum.IsDefined(def.Kind))
            {
                error = $"Неизвестный тип артефакта: {def.Id}.";
                return false;
            }

            if (def.BasePrice <= 0)
            {
                error = $"Неположительная базовая цена артефакта: {def.Id}.";
                return false;
            }

            if (def.Valuations.Length != 6)
            {
                error = $"Неверное число оценок артефакта: {def.Id}.";
                return false;
            }

            for (int v = 0; v < def.Valuations.Length; v++)
            {
                if (def.Valuations[v] <= 0 || def.Valuations[v] > 5000)
                {
                    error = $"Оценка вне диапазона у артефакта: {def.Id}.";
                    return false;
                }
            }
        }

        error = null;
        return true;
    }

    private static Dictionary<string, ArtifactDefinition> BuildIndex()
    {
        var index = new Dictionary<string, ArtifactDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Id] = Definitions[i];
        }

        return index;
    }
}