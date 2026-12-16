using System;
using System.Collections.Generic;
using DarkSpace.Core.Shipyard;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Прикладные операции редактора кораблей для вкладки «Собрать»: перебор совместимых модулей
/// по кругу, смена корпуса с автоматической заменой несовместимых узлов, палитра/цвета/эмблема
/// и слоты навески. Все операции транзакционны и опираются на <see cref="ShipyardSystem"/>.
/// </summary>
public static class ShipMarketBuildHelper
{
    private const string DefaultBuildName = "Моя сборка";

    /// <summary>Создаёт пустую (эталонную) сборку для вкладки «Собрать».</summary>
    public static ShipBuild CreateScratchBuild()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        ShipyardSystem.Rename(build, DefaultBuildName);
        return build;
    }

    /// <summary>Совместимые с корпусом кабины.</summary>
    /// <param name="hull">Корпус.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="hull"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<CabinModule> CompatibleCabins(HullModule hull)
        => FilterCompatible(ShipyardCatalog.Cabins, hull);

    /// <summary>Совместимые с корпусом двигатели.</summary>
    /// <param name="hull">Корпус.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="hull"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<EngineModule> CompatibleEngines(HullModule hull)
        => FilterCompatible(ShipyardCatalog.Engines, hull);

    /// <summary>Совместимые с корпусом крылья.</summary>
    /// <param name="hull">Корпус.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="hull"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<WingsModule> CompatibleWings(HullModule hull)
        => FilterCompatible(ShipyardCatalog.Wings, hull);

    /// <summary>Совместимая с корпусом навеска (разрешённая маской корпуса).</summary>
    /// <param name="hull">Корпус.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="hull"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<UtilityModule> CompatibleUtilities(HullModule hull)
        => FilterCompatible(ShipyardCatalog.Utilities, hull);

    /// <summary>
    /// Меняет корпус сборки; несовместимые кабина/двигатель/крылья заменяются первыми подходящими,
    /// несовместимая навеска снимается, лишняя по бюджетам — отбрасывается с конца.
    /// </summary>
    /// <param name="build">Сборка.</param>
    /// <param name="hullId">Идентификатор нового корпуса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TrySetHull(ShipBuild build, string? hullId)
    {
        ArgumentNullException.ThrowIfNull(build);
        HullModule? hull = ShipyardCatalog.FindHull(hullId);
        if (hull is null)
        {
            // Отдаём каноническую ошибку редактора кораблей.
            return ShipyardSystem.SetHull(build, hullId);
        }

        ShipBuild candidate = build.Clone();
        candidate.HullId = hull.Id;
        if (ShipyardCatalog.FindCabin(candidate.CabinId) is not { } cabin || !ShipyardCatalog.IsCompatibleWithHull(cabin, hull))
        {
            candidate.CabinId = CompatibleCabins(hull)[0].Id;
        }

        if (ShipyardCatalog.FindEngine(candidate.EngineId) is not { } engine || !ShipyardCatalog.IsCompatibleWithHull(engine, hull))
        {
            candidate.EngineId = CompatibleEngines(hull)[0].Id;
        }

        if (ShipyardCatalog.FindWings(candidate.WingsId) is not { } wings || !ShipyardCatalog.IsCompatibleWithHull(wings, hull))
        {
            candidate.WingsId = CompatibleWings(hull)[0].Id;
        }

        TrimUtilities(candidate, hull);

        if (!ShipyardSystem.Validate(candidate).IsValid)
        {
            // Текущая связка кабина/двигатель/крылья может не влезть в бюджет нового корпуса:
            // подбираем первый валидный вариант, начиная с уже выбранных модулей.
            ShipBuild? fixedBuild = FindValidCoreCombination(candidate, hull);
            if (fixedBuild is not null)
            {
                candidate = fixedBuild;
            }
        }

        ShipyardValidationResult validation = ShipyardSystem.Validate(candidate);
        if (!validation.IsValid)
        {
            return ShipyardOperationResult.Fail(validation.Errors[0].Code, validation.Errors[0].Message);
        }

        build.CopyFrom(candidate);
        return ShipyardOperationResult.Ok($"Установлен корпус: «{hull.Name}».", validation.Warnings);
    }

    /// <summary>Перебирает корпуса по кругу (вперёд/назад).</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCycleHull(ShipBuild build, int direction)
    {
        ArgumentNullException.ThrowIfNull(build);
        IReadOnlyList<HullModule> hulls = ShipyardCatalog.Hulls;
        int index = IndexOfId(hulls, build.HullId);
        int next = Wrap(index + Math.Sign(direction), hulls.Count);
        return TrySetHull(build, hulls[next].Id);
    }

    /// <summary>Перебирает совместимые кабины по кругу.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCycleCabin(ShipBuild build, int direction)
        => CycleCoreModule(build, direction, ShipModuleCategory.Cabin);

    /// <summary>Перебирает совместимые двигатели по кругу.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCycleEngine(ShipBuild build, int direction)
        => CycleCoreModule(build, direction, ShipModuleCategory.Engine);

    /// <summary>Перебирает совместимые крылья по кругу.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCycleWings(ShipBuild build, int direction)
        => CycleCoreModule(build, direction, ShipModuleCategory.Wings);

    /// <summary>Перебирает палитру по кругу; индексы цветов сбрасываются на 0/1/2 в пределах палитры.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCyclePalette(ShipBuild build, int direction)
    {
        ArgumentNullException.ThrowIfNull(build);
        IReadOnlyList<PaintPalette> palettes = ShipyardCatalog.Palettes;
        int index = IndexOfId(palettes, build.Paint.PaletteId);
        PaintPalette palette = palettes[Wrap(index + Math.Sign(direction), palettes.Count)];
        int max = Math.Max(0, palette.Colors.Count - 1);
        return ShipyardSystem.SetPaint(
            build,
            palette.Id,
            Math.Min(0, max),
            Math.Min(1, max),
            Math.Min(2, max),
            build.Paint.EmblemId);
    }

    /// <summary>Перебирает цвет выбранного слота окраски (0 — основной, 1 — вторичный, 2 — акцент).</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="slot">Слот цвета: 0, 1 или 2.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCycleColor(ShipBuild build, int slot, int direction)
    {
        ArgumentNullException.ThrowIfNull(build);
        PaintPalette? palette = ShipyardCatalog.FindPalette(build.Paint.PaletteId);
        int count = palette?.Colors.Count ?? 0;
        if (count <= 0)
        {
            return ShipyardOperationResult.Fail(ShipyardIssueCode.UnknownPalette, "Палитра окраски не найдена.");
        }

        PaintScheme paint = build.Paint;
        int primary = paint.PrimaryColorIndex;
        int secondary = paint.SecondaryColorIndex;
        int accent = paint.AccentColorIndex;
        switch (slot)
        {
            case 0:
                primary = Wrap(primary + Math.Sign(direction), count);
                break;
            case 1:
                secondary = Wrap(secondary + Math.Sign(direction), count);
                break;
            case 2:
                accent = Wrap(accent + Math.Sign(direction), count);
                break;
            default:
                return ShipyardOperationResult.Fail(ShipyardIssueCode.InvalidArgument, "Неизвестный слот цвета.");
        }

        return ShipyardSystem.SetPaint(build, paint.PaletteId, primary, secondary, accent, paint.EmblemId);
    }

    /// <summary>Перебирает эмблему-глиф по кругу.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCycleEmblem(ShipBuild build, int direction)
    {
        ArgumentNullException.ThrowIfNull(build);
        IReadOnlyList<EmblemGlyph> emblems = ShipyardCatalog.Emblems;
        int index = IndexOfId(emblems, build.Paint.EmblemId);
        EmblemGlyph emblem = emblems[Wrap(index + Math.Sign(direction), emblems.Count)];
        PaintScheme paint = build.Paint;
        return ShipyardSystem.SetPaint(
            build,
            paint.PaletteId,
            paint.PrimaryColorIndex,
            paint.SecondaryColorIndex,
            paint.AccentColorIndex,
            emblem.Id);
    }

    /// <summary>
    /// Перебирает навеску в слоте: занятый слот меняет модуль на следующий совместимый,
    /// пустой слот (индекс равен <see cref="ShipBuild.UtilityCount"/>) устанавливает первый совместимый.
    /// </summary>
    /// <param name="build">Сборка.</param>
    /// <param name="slot">Индекс слота 0..<see cref="ShipBuild.UtilityCount"/>.</param>
    /// <param name="direction">Направление: +1 вперёд, −1 назад.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryCycleUtility(ShipBuild build, int slot, int direction)
    {
        ArgumentNullException.ThrowIfNull(build);
        HullModule? hull = ShipyardCatalog.FindHull(build.HullId);
        if (hull is null)
        {
            return ShipyardOperationResult.Fail(ShipyardIssueCode.UnknownModule, "Корпус сборки не найден.");
        }

        IReadOnlyList<UtilityModule> options = CompatibleUtilities(hull);
        if (options.Count == 0)
        {
            return ShipyardOperationResult.Fail(ShipyardIssueCode.UtilityNotAllowed, "Для корпуса нет совместимой навески.");
        }

        if (slot < 0 || slot > build.UtilityCount)
        {
            return ShipyardOperationResult.Fail(ShipyardIssueCode.InvalidUtilityIndex, "Слот навески вне диапазона.");
        }

        if (slot == build.UtilityCount)
        {
            int pick = direction < 0 ? options.Count - 1 : 0;
            if (slot >= hull.UtilitySlots)
            {
                return ShipyardOperationResult.Fail(
                    ShipyardIssueCode.UtilitySlotLimitExceeded,
                    $"Все слоты корпуса заняты ({hull.UtilitySlots}).");
            }

            return ShipyardSystem.InstallUtility(build, options[pick].Id);
        }

        int current = IndexOfId(options, build.UtilityModuleIds[slot]);
        UtilityModule next = options[Wrap(current + Math.Sign(direction), options.Count)];
        return ShipyardSystem.ReplaceUtility(build, slot, next.Id);
    }

    /// <summary>Снимает навеску из указанного слота.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="slot">Индекс слота.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardOperationResult TryRemoveUtility(ShipBuild build, int slot)
    {
        ArgumentNullException.ThrowIfNull(build);
        return ShipyardSystem.RemoveUtility(build, slot);
    }

    private static ShipyardOperationResult CycleCoreModule(ShipBuild build, int direction, ShipModuleCategory category)
    {
        HullModule? hull = ShipyardCatalog.FindHull(build.HullId);
        if (hull is null)
        {
            return ShipyardOperationResult.Fail(ShipyardIssueCode.UnknownModule, "Корпус сборки не найден.");
        }

        switch (category)
        {
            case ShipModuleCategory.Cabin:
            {
                IReadOnlyList<CabinModule> options = CompatibleCabins(hull);
                return ShipyardSystem.SetCabin(build, options[CycleIndex(options, build.CabinId, direction)].Id);
            }
            case ShipModuleCategory.Engine:
            {
                IReadOnlyList<EngineModule> options = CompatibleEngines(hull);
                return ShipyardSystem.SetEngine(build, options[CycleIndex(options, build.EngineId, direction)].Id);
            }
            case ShipModuleCategory.Wings:
            {
                IReadOnlyList<WingsModule> options = CompatibleWings(hull);
                return ShipyardSystem.SetWings(build, options[CycleIndex(options, build.WingsId, direction)].Id);
            }
            default:
            {
                HullModule? current = ShipyardCatalog.FindHull(build.HullId);
                return current is null
                    ? ShipyardOperationResult.Fail(ShipyardIssueCode.UnknownModule, "Корпус сборки не найден.")
                    : TrySetHull(build, current.Id);
            }
        }
    }

    private static void TrimUtilities(ShipBuild build, HullModule hull)
    {
        for (int i = build.UtilityCount - 1; i >= 0; i--)
        {
            UtilityModule? utility = ShipyardCatalog.FindUtility(build.UtilityModuleIds[i]);
            if (utility is null || !ShipyardCatalog.IsCompatibleWithHull(utility, hull))
            {
                build.UtilsMutable.RemoveAt(i);
            }
        }

        while (build.UtilityCount > 0 && !ShipyardSystem.Validate(build).IsValid)
        {
            build.UtilsMutable.RemoveAt(build.UtilityCount - 1);
        }
    }

    private static ShipBuild? FindValidCoreCombination(ShipBuild preferred, HullModule hull)
    {
        IReadOnlyList<CabinModule> cabins = OrderPreferred(CompatibleCabins(hull), preferred.CabinId);
        IReadOnlyList<EngineModule> engines = OrderPreferred(CompatibleEngines(hull), preferred.EngineId);
        IReadOnlyList<WingsModule> wingsOptions = OrderPreferred(CompatibleWings(hull), preferred.WingsId);
        for (int c = 0; c < cabins.Count; c++)
        {
            for (int e = 0; e < engines.Count; e++)
            {
                for (int w = 0; w < wingsOptions.Count; w++)
                {
                    ShipBuild candidate = preferred.Clone();
                    candidate.CabinId = cabins[c].Id;
                    candidate.EngineId = engines[e].Id;
                    candidate.WingsId = wingsOptions[w].Id;
                    TrimUtilities(candidate, hull);
                    if (ShipyardSystem.Validate(candidate).IsValid)
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }

    private static List<TModule> OrderPreferred<TModule>(IReadOnlyList<TModule> modules, string? preferredId)
        where TModule : ShipModule
    {
        var ordered = new List<TModule>(modules.Count);
        TModule? preferred = null;
        for (int i = 0; i < modules.Count; i++)
        {
            if (string.Equals(modules[i].Id, preferredId, StringComparison.Ordinal))
            {
                preferred = modules[i];
                break;
            }
        }

        if (preferred is not null)
        {
            ordered.Add(preferred);
        }

        for (int i = 0; i < modules.Count; i++)
        {
            if (!ReferenceEquals(modules[i], preferred))
            {
                ordered.Add(modules[i]);
            }
        }

        return ordered;
    }

    private static int CycleIndex<TModule>(IReadOnlyList<TModule> options, string currentId, int direction)
        where TModule : ShipModule
        => Wrap(IndexOfId(options, currentId) + Math.Sign(direction), options.Count);

    private static List<TModule> FilterCompatible<TModule>(IReadOnlyList<TModule> modules, HullModule hull)
        where TModule : ShipModule
    {
        ArgumentNullException.ThrowIfNull(hull);
        var result = new List<TModule>();
        for (int i = 0; i < modules.Count; i++)
        {
            if (ShipyardCatalog.IsCompatibleWithHull(modules[i], hull))
            {
                result.Add(modules[i]);
            }
        }

        return result;
    }

    private static int IndexOfId<TModule>(IReadOnlyList<TModule> modules, string? id)
        where TModule : ShipModule
    {
        for (int i = 0; i < modules.Count; i++)
        {
            if (string.Equals(modules[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static int IndexOfId(IReadOnlyList<PaintPalette> palettes, string? id)
    {
        for (int i = 0; i < palettes.Count; i++)
        {
            if (string.Equals(palettes[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static int IndexOfId(IReadOnlyList<EmblemGlyph> emblems, string? id)
    {
        for (int i = 0; i < emblems.Count; i++)
        {
            if (string.Equals(emblems[i].Id, id, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    private static int Wrap(int index, int count)
    {
        if (count <= 0)
        {
            return 0;
        }

        return ((index % count) + count) % count;
    }
}
