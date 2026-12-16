using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Combat;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Shipyard;

/// <summary>
/// Детерминированное ядро редактора кораблей Phase 0: сборка, покраска, валидация и расчёт ТТХ.
/// </summary>
/// <remarks>
/// <para>
/// Модуль автономен: не меняет <c>WorldSimulation</c>, <c>SimulationSnapshot</c>, golden-сценарий,
/// UI и сеть. Все формулы воспроизводимы (без обращения к системным часам и недетерминированной
/// случайности), числа в сообщениях форматируются в инвариантной культуре.
/// </para>
/// <para>
/// Дефолтная сборка (<see cref="CreateDefault"/>) даёт эталонные характеристики
/// <see cref="ShipPhysicsProfile.Default"/>: сухая масса 50, топливо 50, тяга 0.45, v_e 0.54,
/// MaxSpeed 0.02, a₀ = 0.0045, угловые параметры 5 / 1.8 / 3 / 14 и полномочия осей 1.0 / 0.35 / 0.9.
/// </para>
/// </remarks>
public static partial class ShipyardSystem
{
    private static readonly IReadOnlyList<ShipyardValidationIssue> NoIssues =
        Array.Empty<ShipyardValidationIssue>();

    /// <summary>Создаёт дефолтную (эталонную) сборку корабля.</summary>
    public static ShipBuild CreateDefault() => CreatePreset(ShipyardPresets.ReferenceId);

    /// <summary>Создаёт сборку из предустановки каталога.</summary>
    /// <param name="presetId">Идентификатор предустановки.</param>
    /// <exception cref="ArgumentException">Если предустановка не найдена.</exception>
    /// <exception cref="InvalidOperationException">Если предустановка каталога не проходит валидацию.</exception>
    public static ShipBuild CreatePreset(string presetId)
    {
        if (string.IsNullOrWhiteSpace(presetId))
        {
            throw new ArgumentException("Не указан идентификатор предустановки.", nameof(presetId));
        }

        ShipPresetDefinition preset = ShipyardPresets.Find(presetId)
            ?? throw new ArgumentException($"Неизвестная предустановка корабля: «{presetId}».", nameof(presetId));
        var build = new ShipBuild
        {
            Name = preset.Name,
            HullId = preset.HullId,
            CabinId = preset.CabinId,
            EngineId = preset.EngineId,
            WingsId = preset.WingsId,
            Paint = new PaintScheme
            {
                PaletteId = preset.PaletteId,
                PrimaryColorIndex = preset.PrimaryColorIndex,
                SecondaryColorIndex = preset.SecondaryColorIndex,
                AccentColorIndex = preset.AccentColorIndex,
                EmblemId = preset.EmblemId,
            },
            HullConditionPercent = preset.HullConditionPercent,
        };
        for (int i = 0; i < preset.UtilityIds.Count; i++)
        {
            build.UtilsMutable.Add(preset.UtilityIds[i]);
        }

        ShipyardValidationResult validation = Validate(build);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Предустановка «{presetId}» невалидна: {validation.Errors[0].Message}");
        }

        return build;
    }

    /// <summary>Пытается создать сборку из предустановки без исключения.</summary>
    /// <param name="presetId">Идентификатор предустановки.</param>
    /// <param name="build">Созданная сборка или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если предустановка найдена и валидна.</returns>
    public static bool TryCreatePreset(string? presetId, out ShipBuild? build)
    {
        build = null;
        if (string.IsNullOrWhiteSpace(presetId) || ShipyardPresets.Find(presetId) is null)
        {
            return false;
        }

        try
        {
            build = CreatePreset(presetId);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Меняет корпус сборки; при отказе сборка не изменяется.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="moduleId">Идентификатор корпуса.</param>
    public static ShipyardOperationResult SetHull(ShipBuild build, string? moduleId)
        => SetCoreModule(build, ShipModuleCategory.Hull, moduleId, "корпус");

    /// <summary>Меняет кабину сборки; при отказе сборка не изменяется.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="moduleId">Идентификатор кабины.</param>
    public static ShipyardOperationResult SetCabin(ShipBuild build, string? moduleId)
        => SetCoreModule(build, ShipModuleCategory.Cabin, moduleId, "кабина");

    /// <summary>Меняет двигатель сборки; при отказе сборка не изменяется.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="moduleId">Идентификатор двигателя.</param>
    public static ShipyardOperationResult SetEngine(ShipBuild build, string? moduleId)
        => SetCoreModule(build, ShipModuleCategory.Engine, moduleId, "двигатель");

    /// <summary>Меняет крылья сборки; при отказе сборка не изменяется.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="moduleId">Идентификатор крыльев.</param>
    public static ShipyardOperationResult SetWings(ShipBuild build, string? moduleId)
        => SetCoreModule(build, ShipModuleCategory.Wings, moduleId, "крылья");

    /// <summary>Устанавливает навесной модуль в следующий свободный слот.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="moduleId">Идентификатор навесного модуля.</param>
    public static ShipyardOperationResult InstallUtility(ShipBuild build, string? moduleId)
    {
        ArgumentNullException.ThrowIfNull(build);
        ShipyardOperationResult? early = ValidateUtilityArgument(moduleId, out UtilityModule? utility);
        if (early is not null || utility is null)
        {
            return early ?? ShipyardOperationResult.Fail(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный навесной модуль: «{moduleId}».");
        }

        ShipBuild candidate = build.Clone();
        if (candidate.UtilsMutable.Count >= ShipyardRules.MaxUtilityModules)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.UtilitySlotLimitExceeded,
                $"Слотов навесного оборудования слишком много (лимит {ShipyardRules.MaxUtilityModules}).");
        }

        candidate.UtilsMutable.Add(utility.Id);
        return CommitCandidate(build, candidate, $"Установлен навесной модуль: «{utility.Name}».");
    }

    /// <summary>Заменяет навесной модуль в указанном слоте.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="index">Индекс слота (0..UtilityCount−1).</param>
    /// <param name="moduleId">Идентификатор нового навесного модуля.</param>
    public static ShipyardOperationResult ReplaceUtility(ShipBuild build, int index, string? moduleId)
    {
        ArgumentNullException.ThrowIfNull(build);
        if (index < 0 || index >= build.UtilsMutable.Count)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.InvalidUtilityIndex,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Нет навесного модуля с индексом {index} (занято {build.UtilsMutable.Count})."));
        }

        ShipyardOperationResult? early = ValidateUtilityArgument(moduleId, out UtilityModule? utility);
        if (early is not null || utility is null)
        {
            return early ?? ShipyardOperationResult.Fail(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный навесной модуль: «{moduleId}».");
        }

        ShipBuild candidate = build.Clone();
        candidate.UtilsMutable[index] = utility.Id;
        return CommitCandidate(build, candidate, $"Навесной модуль заменён: «{utility.Name}».");
    }

    /// <summary>Снимает навесной модуль из указанного слота.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="index">Индекс слота (0..UtilityCount−1).</param>
    public static ShipyardOperationResult RemoveUtility(ShipBuild build, int index)
    {
        ArgumentNullException.ThrowIfNull(build);
        if (index < 0 || index >= build.UtilsMutable.Count)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.InvalidUtilityIndex,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Нет навесного модуля с индексом {index} (занято {build.UtilsMutable.Count})."));
        }

        string removedId = build.UtilsMutable[index];
        string removedName = ShipyardCatalog.FindUtility(removedId)?.Name ?? removedId;
        ShipBuild candidate = build.Clone();
        candidate.UtilsMutable.RemoveAt(index);
        return CommitCandidate(build, candidate, $"Навесной модуль снят: «{removedName}».");
    }

    /// <summary>Задаёт окраску и эмблему сборки.</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="paletteId">Идентификатор палитры.</param>
    /// <param name="primaryColorIndex">Индекс основного цвета.</param>
    /// <param name="secondaryColorIndex">Индекс вторичного цвета.</param>
    /// <param name="accentColorIndex">Индекс акцентного цвета.</param>
    /// <param name="emblemId">Идентификатор эмблемы-глифа.</param>
    public static ShipyardOperationResult SetPaint(
        ShipBuild build,
        string? paletteId,
        int primaryColorIndex,
        int secondaryColorIndex,
        int accentColorIndex,
        string? emblemId)
    {
        ArgumentNullException.ThrowIfNull(build);
        ShipBuild candidate = build.Clone();
        candidate.Paint = new PaintScheme
        {
            PaletteId = paletteId ?? string.Empty,
            PrimaryColorIndex = primaryColorIndex,
            SecondaryColorIndex = secondaryColorIndex,
            AccentColorIndex = accentColorIndex,
            EmblemId = emblemId ?? string.Empty,
        };
        string paletteName = ShipyardCatalog.FindPalette(paletteId)?.Name ?? paletteId ?? string.Empty;
        return CommitCandidate(build, candidate, $"Окраска применена: палитра «{paletteName}».");
    }

    /// <summary>Устанавливает прочность корпуса (клампится в 0..100).</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="conditionPercent">Новая прочность, проценты.</param>
    public static ShipyardOperationResult SetCondition(ShipBuild build, double conditionPercent)
    {
        ArgumentNullException.ThrowIfNull(build);
        if (!double.IsFinite(conditionPercent))
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.InvalidArgument,
                "Прочность корпуса должна быть конечным числом.");
        }

        double clamped = Math.Clamp(conditionPercent, 0.0, 100.0);
        ShipBuild candidate = build.Clone();
        candidate.HullConditionPercent = clamped;
        return CommitCandidate(
            build,
            candidate,
            string.Create(CultureInfo.InvariantCulture, $"Прочность корпуса установлена: {clamped:0.##} %."));
    }

    /// <summary>Переименовывает сборку (обрезка пробелов, длина до <see cref="ShipyardRules.MaxNameLength"/>).</summary>
    /// <param name="build">Сборка.</param>
    /// <param name="name">Новое название.</param>
    public static ShipyardOperationResult Rename(ShipBuild build, string? name)
    {
        ArgumentNullException.ThrowIfNull(build);
        string trimmed = (name ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.InvalidArgument,
                "Название сборки не может быть пустым.");
        }

        if (trimmed.Length > ShipyardRules.MaxNameLength)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.InvalidArgument,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Название сборки длиннее {ShipyardRules.MaxNameLength} символов."));
        }

        ShipBuild candidate = build.Clone();
        candidate.Name = trimmed;
        return CommitCandidate(build, candidate, $"Сборка переименована: «{trimmed}».");
    }

    /// <summary>Валидирует сборку: слоты, совместимость, бюджеты массы/стоимости, окраску и прочность.</summary>
    /// <param name="build">Сборка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardValidationResult Validate(ShipBuild build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var errors = new List<ShipyardValidationIssue>();
        HullModule? hull = ValidateHull(build, errors);
        if (hull is null)
        {
            return new ShipyardValidationResult(errors, NoIssues);
        }

        CabinModule? cabin = ValidateCabin(build, hull, errors);
        EngineModule? engine = ValidateEngine(build, hull, errors);
        WingsModule? wings = ValidateWings(build, hull, errors);
        List<UtilityModule> validUtilities = ValidateUtilities(build, hull, errors);

        if (cabin is not null && engine is not null && wings is not null)
        {
            double dryMass = hull.DryMass + cabin.DryMass + engine.DryMass + wings.DryMass;
            double totalCost = hull.Cost + cabin.Cost + engine.Cost + wings.Cost;
            for (int i = 0; i < validUtilities.Count; i++)
            {
                dryMass += validUtilities[i].DryMass;
                totalCost += validUtilities[i].Cost;
            }

            if (dryMass > hull.MaxDryMass + ShipyardRules.BudgetEpsilon)
            {
                errors.Add(new ShipyardValidationIssue(
                    ShipyardIssueCode.DryMassBudgetExceeded,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Перевес: сухая масса {dryMass:0.##} превышает бюджет корпуса {hull.MaxDryMass:0.##}."),
                    hull.Id));
            }

            if (totalCost > hull.MaxCost + ShipyardRules.BudgetEpsilon)
            {
                errors.Add(new ShipyardValidationIssue(
                    ShipyardIssueCode.CostBudgetExceeded,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Стоимость {totalCost:0.##} кр. превышает бюджет корпуса {hull.MaxCost:0.##} кр."),
                    hull.Id));
            }
        }

        ValidatePaint(build, errors);
        ValidateCondition(build, errors);

        IReadOnlyList<ShipyardValidationIssue> warnings = NoIssues;
        if (errors.Count == 0)
        {
            ShipDerivedStats stats = ComputeStatsUnchecked(build);
            warnings = ComputeWarnings(build, stats);
        }

        return new ShipyardValidationResult(errors, warnings);
    }

    /// <summary>Полная оценка сборки: валидация и производные ТТХ без исключений.</summary>
    /// <param name="build">Сборка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    public static ShipyardEvaluation Evaluate(ShipBuild build)
    {
        ShipyardValidationResult validation = Validate(build);
        if (!validation.IsValid)
        {
            return new ShipyardEvaluation(validation, null);
        }

        return new ShipyardEvaluation(validation, ComputeStatsUnchecked(build));
    }

    /// <summary>Считает производные ТТХ валидной сборки.</summary>
    /// <param name="build">Сборка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="build"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если сборка не проходит валидацию.</exception>
    public static ShipDerivedStats ComputeStats(ShipBuild build)
    {
        ShipyardEvaluation evaluation = Evaluate(build);
        if (evaluation.Stats is null)
        {
            string reason = evaluation.Validation.Errors.Count > 0
                ? evaluation.Validation.Errors[0].Message
                : "Сборка невалидна.";
            throw new InvalidOperationException($"Невозможно рассчитать ТТХ: {reason}");
        }

        return evaluation.Stats;
    }

    /// <summary>
    /// Собирает боевой профиль <see cref="ShipCombatProfile"/> из базового профиля корпуса
    /// и добавок установленных модулей (совместимость с <c>DarkSpace.Core.Combat</c>).
    /// </summary>
    /// <param name="build">Валидная сборка.</param>
    /// <param name="profileId">Идентификатор профиля (по умолчанию — Id корпуса).</param>
    /// <param name="name">Название (по умолчанию — название сборки или корпуса).</param>
    /// <param name="faction">Фракция (по умолчанию — из базового профиля корпуса).</param>
    /// <param name="description">Описание (по умолчанию — пустое).</param>
    /// <exception cref="InvalidOperationException">Если сборка невалидна или профиль не проходит проверку.</exception>
    public static ShipCombatProfile ToCombatProfile(
        ShipBuild build,
        string? profileId = null,
        string? name = null,
        CombatFaction? faction = null,
        string? description = null)
    {
        ShipyardEvaluation evaluation = Evaluate(build);
        if (evaluation.Stats is null)
        {
            string reason = evaluation.Validation.Errors.Count > 0
                ? evaluation.Validation.Errors[0].Message
                : "Сборка невалидна.";
            throw new InvalidOperationException($"Невозможно собрать боевой профиль: {reason}");
        }

        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        string resolvedId = string.IsNullOrWhiteSpace(profileId) ? hull.Id : profileId!;
        string fallbackName = string.IsNullOrWhiteSpace(build.Name) ? hull.Name : build.Name;
        string resolvedName = string.IsNullOrWhiteSpace(name) ? fallbackName : name!;
        ShipyardResolvedModules resolved = ResolveModulesUnchecked(build, hull);
        return BuildCombatProfile(
            resolved,
            resolvedId,
            resolvedName,
            faction,
            description ?? string.Empty,
            validate: true);
    }

    private static ShipyardOperationResult SetCoreModule(
        ShipBuild build,
        ShipModuleCategory category,
        string? moduleId,
        string slotLabel)
    {
        ArgumentNullException.ThrowIfNull(build);
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.MissingModule,
                $"Не выбран модуль слота «{slotLabel}».");
        }

        ShipModule? module = ShipyardCatalog.FindModule(moduleId);
        if (module is null)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный модуль: «{moduleId}».");
        }

        if (module.Category != category)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.WrongModuleCategory,
                $"Модуль «{module.Name}» не является категорией «{slotLabel}».");
        }

        ShipBuild candidate = build.Clone();
        switch (category)
        {
            case ShipModuleCategory.Hull:
                candidate.HullId = module.Id;
                break;
            case ShipModuleCategory.Cabin:
                candidate.CabinId = module.Id;
                break;
            case ShipModuleCategory.Engine:
                candidate.EngineId = module.Id;
                break;
            case ShipModuleCategory.Wings:
                candidate.WingsId = module.Id;
                break;
            default:
                return ShipyardOperationResult.Fail(
                    ShipyardIssueCode.WrongModuleCategory,
                    $"Слот «{slotLabel}» не поддерживает эту категорию.");
        }

        return CommitCandidate(build, candidate, $"Установлен модуль: «{module.Name}».");
    }

    private static ShipyardOperationResult? ValidateUtilityArgument(
        string? moduleId,
        out UtilityModule? utility)
    {
        utility = null;
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.MissingModule,
                "Не выбран навесной модуль.");
        }

        ShipModule? module = ShipyardCatalog.FindModule(moduleId);
        if (module is null)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный навесной модуль: «{moduleId}».");
        }

        if (module is not UtilityModule resolved)
        {
            return ShipyardOperationResult.Fail(
                ShipyardIssueCode.WrongModuleCategory,
                $"Модуль «{module.Name}» не является навесным оборудованием.");
        }

        utility = resolved;
        return null;
    }

    private static ShipyardOperationResult CommitCandidate(
        ShipBuild target,
        ShipBuild candidate,
        string successMessage)
    {
        ShipyardValidationResult validation = Validate(candidate);
        if (!validation.IsValid)
        {
            ShipyardValidationIssue first = validation.Errors[0];
            return ShipyardOperationResult.Fail(first.Code, first.Message);
        }

        target.CopyFrom(candidate);
        return ShipyardOperationResult.Ok(successMessage, validation.Warnings);
    }

    private static HullModule? ValidateHull(ShipBuild build, List<ShipyardValidationIssue> errors)
    {
        if (string.IsNullOrWhiteSpace(build.HullId))
        {
            errors.Add(new ShipyardValidationIssue(ShipyardIssueCode.MissingModule, "Не выбран корпус."));
            return null;
        }

        ShipModule? module = ShipyardCatalog.FindModule(build.HullId);
        if (module is null)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный модуль корпуса: «{build.HullId}».",
                build.HullId));
            return null;
        }

        if (module is not HullModule hull)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.WrongModuleCategory,
                $"Модуль «{module.Name}» не является корпусом.",
                module.Id));
            return null;
        }

        return hull;
    }

    private static CabinModule? ValidateCabin(
        ShipBuild build,
        HullModule hull,
        List<ShipyardValidationIssue> errors)
    {
        if (string.IsNullOrWhiteSpace(build.CabinId))
        {
            errors.Add(new ShipyardValidationIssue(ShipyardIssueCode.MissingModule, "Не выбрана кабина."));
            return null;
        }

        ShipModule? module = ShipyardCatalog.FindModule(build.CabinId);
        if (module is null)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный модуль кабины: «{build.CabinId}».",
                build.CabinId));
            return null;
        }

        if (module is not CabinModule cabin)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.WrongModuleCategory,
                $"Модуль «{module.Name}» не является кабиной.",
                module.Id));
            return null;
        }

        if (!ShipyardCatalog.IsCompatibleWithHull(cabin, hull))
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.IncompatibleWithHull,
                $"Кабина «{cabin.Name}» несовместима с корпусом «{hull.Name}».",
                cabin.Id));
            return null;
        }

        return cabin;
    }

    private static EngineModule? ValidateEngine(
        ShipBuild build,
        HullModule hull,
        List<ShipyardValidationIssue> errors)
    {
        if (string.IsNullOrWhiteSpace(build.EngineId))
        {
            errors.Add(new ShipyardValidationIssue(ShipyardIssueCode.MissingModule, "Не выбран двигатель."));
            return null;
        }

        ShipModule? module = ShipyardCatalog.FindModule(build.EngineId);
        if (module is null)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный модуль двигателя: «{build.EngineId}».",
                build.EngineId));
            return null;
        }

        if (module is not EngineModule engine)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.WrongModuleCategory,
                $"Модуль «{module.Name}» не является двигателем.",
                module.Id));
            return null;
        }

        if (!ShipyardCatalog.IsCompatibleWithHull(engine, hull))
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.IncompatibleWithHull,
                $"Двигатель «{engine.Name}» несовместим с корпусом «{hull.Name}».",
                engine.Id));
            return null;
        }

        return engine;
    }

    private static WingsModule? ValidateWings(
        ShipBuild build,
        HullModule hull,
        List<ShipyardValidationIssue> errors)
    {
        if (string.IsNullOrWhiteSpace(build.WingsId))
        {
            errors.Add(new ShipyardValidationIssue(ShipyardIssueCode.MissingModule, "Не выбраны крылья."));
            return null;
        }

        ShipModule? module = ShipyardCatalog.FindModule(build.WingsId);
        if (module is null)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.UnknownModule,
                $"Неизвестный модуль крыльев: «{build.WingsId}».",
                build.WingsId));
            return null;
        }

        if (module is not WingsModule wings)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.WrongModuleCategory,
                $"Модуль «{module.Name}» не является крыльями.",
                module.Id));
            return null;
        }

        if (!ShipyardCatalog.IsCompatibleWithHull(wings, hull))
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.IncompatibleWithHull,
                $"Крылья «{wings.Name}» несовместимы с корпусом «{hull.Name}».",
                wings.Id));
            return null;
        }

        return wings;
    }

    private static List<UtilityModule> ValidateUtilities(
        ShipBuild build,
        HullModule hull,
        List<ShipyardValidationIssue> errors)
    {
        var valid = new List<UtilityModule>(build.UtilityModuleIds.Count);
        for (int i = 0; i < build.UtilityModuleIds.Count; i++)
        {
            string id = build.UtilityModuleIds[i];
            if (string.IsNullOrWhiteSpace(id))
            {
                errors.Add(new ShipyardValidationIssue(
                    ShipyardIssueCode.UnknownModule,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Пустой идентификатор навесного модуля в слоте {i}.")));
                continue;
            }

            ShipModule? module = ShipyardCatalog.FindModule(id);
            if (module is null)
            {
                errors.Add(new ShipyardValidationIssue(
                    ShipyardIssueCode.UnknownModule,
                    $"Неизвестный навесной модуль: «{id}».",
                    id));
                continue;
            }

            if (module is not UtilityModule utility)
            {
                errors.Add(new ShipyardValidationIssue(
                    ShipyardIssueCode.WrongModuleCategory,
                    $"Модуль «{module.Name}» не является навесным оборудованием.",
                    module.Id));
                continue;
            }

            if (!ShipyardCatalog.IsCompatibleWithHull(utility, hull))
            {
                errors.Add(new ShipyardValidationIssue(
                    ShipyardIssueCode.UtilityNotAllowed,
                    $"Тип навесного оборудования «{utility.Name}» не разрешён для корпуса «{hull.Name}».",
                    utility.Id));
                continue;
            }

            valid.Add(utility);
        }

        if (build.UtilityModuleIds.Count > hull.UtilitySlots)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.UtilitySlotLimitExceeded,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Слотов навесного оборудования недостаточно: занято {build.UtilityModuleIds.Count} из {hull.UtilitySlots}."),
                hull.Id));
        }

        return valid;
    }

    private static void ValidatePaint(ShipBuild build, List<ShipyardValidationIssue> errors)
    {
        PaintScheme? paint = build.Paint;
        if (paint is null)
        {
            errors.Add(new ShipyardValidationIssue(ShipyardIssueCode.InvalidArgument, "Окраска не задана."));
            return;
        }

        PaintPalette? palette = ShipyardCatalog.FindPalette(paint.PaletteId);
        if (palette is null)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.UnknownPalette,
                $"Неизвестная палитра окраски: «{paint.PaletteId}»."));
        }
        else if (!IsColorIndexValid(palette, paint.PrimaryColorIndex)
            || !IsColorIndexValid(palette, paint.SecondaryColorIndex)
            || !IsColorIndexValid(palette, paint.AccentColorIndex))
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.PaletteIndexOutOfRange,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Индекс цвета вне диапазона палитры «{palette.Name}» (0..{palette.Colors.Count - 1}).")));
        }

        if (ShipyardCatalog.FindEmblem(paint.EmblemId) is null)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.UnknownEmblem,
                $"Неизвестная эмблема: «{paint.EmblemId}»."));
        }
    }

    private static bool IsColorIndexValid(PaintPalette palette, int index)
        => index >= 0 && index < palette.Colors.Count;

    private static void ValidateCondition(ShipBuild build, List<ShipyardValidationIssue> errors)
    {
        double condition = build.HullConditionPercent;
        if (!double.IsFinite(condition) || condition < 0.0 || condition > 100.0)
        {
            errors.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.InvalidCondition,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Прочность корпуса должна быть в диапазоне 0..100 (сейчас {condition:0.##}).")));
        }
    }

    private sealed record ShipyardResolvedModules(
        HullModule Hull,
        CabinModule Cabin,
        EngineModule Engine,
        WingsModule Wings,
        IReadOnlyList<UtilityModule> Utilities);

    private static ShipyardResolvedModules ResolveModulesUnchecked(ShipBuild build, HullModule hull)
    {
        var utilities = new List<UtilityModule>(build.UtilityModuleIds.Count);
        for (int i = 0; i < build.UtilityModuleIds.Count; i++)
        {
            if (ShipyardCatalog.FindUtility(build.UtilityModuleIds[i]) is UtilityModule utility)
            {
                utilities.Add(utility);
            }
        }

        return new ShipyardResolvedModules(
            hull,
            ShipyardCatalog.FindCabin(build.CabinId)!,
            ShipyardCatalog.FindEngine(build.EngineId)!,
            ShipyardCatalog.FindWings(build.WingsId)!,
            utilities);
    }

    private static ShipDerivedStats ComputeStatsUnchecked(ShipBuild build)
    {
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        ShipyardResolvedModules resolved = ResolveModulesUnchecked(build, hull);
        CabinModule cabin = resolved.Cabin;
        EngineModule engine = resolved.Engine;
        WingsModule wings = resolved.Wings;
        IReadOnlyList<UtilityModule> utilities = resolved.Utilities;

        double dryMass = hull.DryMass + cabin.DryMass + engine.DryMass + wings.DryMass;
        double fuelMass = hull.BaseFuelCapacity;
        double totalCost = hull.Cost + cabin.Cost + engine.Cost + wings.Cost;
        int cargoCapacity = hull.BaseCargoCapacity;
        int balance = 0;
        bool hasTug = false;
        bool hasDrill = false;
        for (int i = 0; i < utilities.Count; i++)
        {
            UtilityModule utility = utilities[i];
            dryMass += utility.DryMass;
            fuelMass += utility.FuelBonus;
            totalCost += utility.Cost;
            cargoCapacity += utility.CargoBonus;
            balance += utility.BalanceOffset;
            if (utility.Kind == UtilityKind.Tug)
            {
                hasTug = true;
            }
            else if (utility.Kind == UtilityKind.Drill)
            {
                hasDrill = true;
            }
        }

        double loadedMass = dryMass + fuelMass;
        double thrust = engine.Thrust;
        double exhaustVelocity = engine.ExhaustVelocity;
        double deltaV = Astro.RocketDeltaV(exhaustVelocity, loadedMass, dryMass);
        double massFlowRate = Astro.MassFlowRate(thrust, exhaustVelocity);
        double burnTime = massFlowRate > 0.0 ? fuelMass / massFlowRate : 0.0;
        double initialAcceleration = loadedMass > 0.0 ? thrust / loadedMass : 0.0;
        double maxSpeed = engine.MaxSpeed * hull.SpeedMultiplier * wings.SpeedMultiplier;
        double massFactor = Math.Pow(
            ShipyardRules.ReferenceDryMass / dryMass,
            ShipyardRules.MassManeuverExponent);
        double turnFactor = hull.ManeuverMultiplier * wings.TurnMultiplier * massFactor;
        double maxAngularRate = ShipyardRules.ReferenceMaxAngularRate * turnFactor;
        double angularAcceleration = ShipyardRules.ReferenceAngularAcceleration * turnFactor;
        double angularDamping = ShipyardRules.ReferenceAngularDamping
            * hull.StabilityMultiplier
            * wings.StabilityMultiplier;
        double turnResponsiveness = ShipyardRules.ReferenceTurnResponsiveness * turnFactor;
        double condition = Math.Clamp(build.HullConditionPercent, 0.0, 100.0);
        double repairCost = ComputeRepairCost(totalCost, condition);

        ShipCombatProfile combat = BuildCombatProfile(
            resolved,
            hull.CombatProfileId,
            hull.Name,
            faction: null,
            description: hull.Description,
            validate: false);

        return new ShipDerivedStats
        {
            DryMass = dryMass,
            FuelMass = fuelMass,
            LoadedMass = loadedMass,
            CargoCapacity = cargoCapacity,
            Thrust = thrust,
            ExhaustVelocity = exhaustVelocity,
            DeltaV = deltaV,
            MassFlowRate = massFlowRate,
            BurnTimeSeconds = burnTime,
            InitialAcceleration = initialAcceleration,
            SpeedAcceleration = initialAcceleration,
            MaxSpeed = maxSpeed,
            AngularAcceleration = angularAcceleration,
            MaxAngularRate = maxAngularRate,
            AngularDamping = angularDamping,
            TurnResponsiveness = turnResponsiveness,
            PitchAuthority = ShipyardRules.ReferencePitchAuthority,
            YawAuthority = ShipyardRules.ReferenceYawAuthority,
            RollAuthority = ShipyardRules.ReferenceRollAuthority,
            LateralThrustFactor = ShipyardRules.LateralThrustFactor,
            ReverseThrustFactor = ShipyardRules.ReverseThrustFactor,
            UtilitySlots = hull.UtilitySlots,
            UsedUtilitySlots = utilities.Count,
            LayoutBalance = balance,
            TotalCost = totalCost,
            RepairCost = repairCost,
            HullConditionPercent = condition,
            MaxHull = combat.MaxHull,
            ArmorMitigation = combat.ArmorMitigation,
            ShieldArcCount = combat.ShieldArcCount,
            ShieldCapacityPerArc = combat.ShieldCapacityPerArc,
            ShieldRegenPerSecond = combat.ShieldRegenPerSecond,
            WepCapacity = combat.WepCapacity,
            WepRechargePerSecond = combat.WepRechargePerSecond,
            SysCapacity = combat.SysCapacity,
            SysRechargePerSecond = combat.SysRechargePerSecond,
            EngCapacity = combat.EngCapacity,
            EngRechargePerSecond = combat.EngRechargePerSecond,
            MaxHeat = combat.MaxHeat,
            OverheatThreshold = combat.OverheatThreshold,
            CoolingPerSecond = combat.CoolingPerSecond,
            EngineHeatPerSecond = combat.EngineHeatPerSecond,
            EngineDrainPerSecond = combat.EngineDrainPerSecond,
            BaseEvasion = combat.BaseEvasion,
            LockRatePerSecond = combat.LockRatePerSecond,
            LockMaxRange = combat.LockMaxRange,
            EcmChargesMax = combat.EcmChargesMax,
            HasTug = hasTug,
            HasDrill = hasDrill,
        };
    }

    private static ShipCombatProfile BuildCombatProfile(
        ShipyardResolvedModules resolved,
        string profileId,
        string name,
        CombatFaction? faction,
        string description,
        bool validate)
    {
        HullModule hull = resolved.Hull;
        CabinModule cabin = resolved.Cabin;
        ShipCombatProfile template = ShipCombatCatalog.Get(hull.CombatProfileId);
        double shieldCapacity = template.ShieldCapacityPerArc;
        double shieldRegen = template.ShieldRegenPerSecond;
        double lockRange = template.LockMaxRange + cabin.LockRangeBonus;
        double lockRate = template.LockRatePerSecond + cabin.LockRateBonus;
        var weapons = new List<WeaponBlueprint>(template.Weapons.Count + resolved.Utilities.Count);
        for (int i = 0; i < template.Weapons.Count; i++)
        {
            weapons.Add(template.Weapons[i]);
        }

        for (int i = 0; i < resolved.Utilities.Count; i++)
        {
            UtilityModule utility = resolved.Utilities[i];
            shieldCapacity += utility.ShieldCapacityBonus;
            shieldRegen += utility.ShieldRegenBonus;
            lockRange += utility.LockRangeBonus;
            lockRate += utility.LockRateBonus;
            if (utility.Weapon is not null)
            {
                string weaponId = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{utility.Id}-{i}");
                weapons.Add(utility.Weapon with { Id = weaponId });
            }
        }

        double armor = Math.Clamp(
            template.ArmorMitigation + cabin.ArmorBonus,
            0.0,
            ShipyardRules.MaxArmorMitigation);
        double evasion = Math.Clamp(
            template.BaseEvasion + cabin.EvasionBonus,
            0.0,
            ShipyardRules.MaxEvasion);
        var profile = template with
        {
            Id = profileId,
            Name = name,
            Description = description,
            ShipClass = hull.ShipClass,
            Faction = faction ?? template.Faction,
            MaxHull = template.MaxHull + cabin.MaxHullBonus,
            ArmorMitigation = armor,
            ShieldCapacityPerArc = shieldCapacity,
            ShieldRegenPerSecond = shieldRegen,
            BaseEvasion = evasion,
            LockRatePerSecond = lockRate,
            LockMaxRange = lockRange,
            Weapons = weapons,
        };
        if (validate)
        {
            profile.Validate();
        }

        return profile;
    }

    private static IReadOnlyList<ShipyardValidationIssue> ComputeWarnings(
        ShipBuild build,
        ShipDerivedStats stats)
    {
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        var warnings = new List<ShipyardValidationIssue>();
        double overweightThreshold = hull.MaxDryMass * ShipyardRules.OverweightWarningFraction;
        if (stats.DryMass > overweightThreshold + ShipyardRules.BudgetEpsilon)
        {
            warnings.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.Overweight,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Перевес: сухая масса {stats.DryMass:0.##} близка к пределу корпуса {hull.MaxDryMass:0.##} (порог {overweightThreshold:0.##})."),
                hull.Id));
        }

        double recommendedAcceleration = ShipyardRules.ReferenceSpeedAcceleration
            * ShipyardRules.MinRecommendedAccelerationFraction;
        if (stats.InitialAcceleration < recommendedAcceleration - ShipyardRules.BudgetEpsilon)
        {
            warnings.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.ThrustDeficit,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Недостаток тяги: стартовое ускорение {stats.InitialAcceleration:0.####} ниже рекомендуемого {recommendedAcceleration:0.####} AU/с².")));
        }

        double recommendedManeuver = ShipyardRules.ReferenceMaxAngularRate
            * ShipyardRules.MinRecommendedManeuverFraction;
        if (stats.MaxAngularRate < recommendedManeuver - ShipyardRules.BudgetEpsilon)
        {
            warnings.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.ManeuverDeficit,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Дисбаланс манёвренности: угловая скорость {stats.MaxAngularRate:0.##} рад/с ниже рекомендуемой {recommendedManeuver:0.##} рад/с.")));
        }

        if (Math.Abs(stats.LayoutBalance) >= ShipyardRules.BalanceWarningThreshold)
        {
            string side = stats.LayoutBalance > 0 ? "носа" : "кормы";
            warnings.Add(new ShipyardValidationIssue(
                ShipyardIssueCode.LayoutImbalance,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Дисбаланс компоновки: смещение {stats.LayoutBalance} (перегруз {side}).")));
        }

        return warnings.Count == 0 ? NoIssues : warnings.AsReadOnly();
    }

    private static double ComputeRepairCost(double totalCost, double conditionPercent)
    {
        double missing = 1.0 - (conditionPercent / 100.0);
        if (missing <= 0.0 || totalCost <= 0.0)
        {
            return 0.0;
        }

        return Math.Ceiling((totalCost * missing * ShipyardRules.RepairCostFraction) - ShipyardRules.BudgetEpsilon);
    }
}
