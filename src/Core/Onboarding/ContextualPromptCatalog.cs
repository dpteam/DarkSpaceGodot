using System;
using System.Collections.Generic;
using DarkSpace.Core.Input;

namespace DarkSpace.Core.Onboarding;

/// <summary>Контекст короткой подсказки «Нажми …, чтобы …».</summary>
public enum PromptContext
{
    /// <summary>Станция: идти.</summary>
    StationMove = 0,

    /// <summary>Станция: бег.</summary>
    StationSprint = 1,

    /// <summary>Станция: взаимодействовать с NPC/терминалом.</summary>
    StationInteract = 2,

    /// <summary>Станция: принять контракт на доске.</summary>
    StationAcceptContract = 3,

    /// <summary>Полёт: тяга вперёд/торможение.</summary>
    FlightThrust = 4,

    /// <summary>Полёт: выбор цели/карта.</summary>
    FlightTarget = 5,

    /// <summary>Полёт: стыковка со станцией в зоне захвата.</summary>
    FlightDock = 6,

    /// <summary>Полёт: авто-доводка к станции.</summary>
    FlightDockAssist = 7,

    /// <summary>Полёт: посадка на планету.</summary>
    FlightLand = 8,

    /// <summary>Полёт: автопилот.</summary>
    FlightAutopilot = 9,

    /// <summary>Поверхность: вернуться в корабль и взлететь.</summary>
    SurfaceReturn = 10,

    /// <summary>Поверхность: осмотреть/собрать находку.</summary>
    SurfaceCollect = 11,

    /// <summary>Поверхность: бег.</summary>
    SurfaceSprint = 12,

    /// <summary>Поверхность: прыжок.</summary>
    SurfaceJump = 13,

    /// <summary>Быстрое сохранение.</summary>
    SaveQuick = 14,

    /// <summary>Главное меню: выбрать пункт.</summary>
    MenuConfirm = 15,
}

/// <summary>Шаблон контекстной подсказки в каталоге.</summary>
public sealed record ContextualPrompt
{
    /// <summary>Стабильный идентификатор.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Контекст.</summary>
    public PromptContext Context { get; init; }

    /// <summary>Основное действие, к которому относится подсказка.</summary>
    public InputAction Action { get; init; } = InputAction.UiInteract;

    /// <summary>Шаблон с токенами <see cref="PromptFormatter"/>.</summary>
    public string Template { get; init; } = string.Empty;

    /// <summary>Приоритет: больше — важнее.</summary>
    public int Priority { get; init; }

    /// <summary>Id статьи путеводителя или пустая строка.</summary>
    public string GuideArticleId { get; init; } = string.Empty;
}

/// <summary>Готовая подсказка с подставленными глифами устройства.</summary>
/// <param name="Id">Стабильный идентификатор.</param>
/// <param name="Context">Контекст.</param>
/// <param name="Action">Основное действие.</param>
/// <param name="Text">Готовый текст «Нажми …, чтобы …».</param>
/// <param name="Priority">Приоритет.</param>
/// <param name="GuideArticleId">Id статьи путеводителя или пустая строка.</param>
public sealed record ResolvedPrompt(
    string Id,
    PromptContext Context,
    InputAction Action,
    string Text,
    int Priority,
    string GuideArticleId);

/// <summary>
/// Каталог коротких контекстных подсказок простым языком: «Нажми [E], чтобы …».
/// Один источник формулировок для карточки онбординга и вспомогательных виджетов.
/// </summary>
public static class ContextualPromptCatalog
{
    private static readonly ContextualPrompt[] Prompts =
    {
        new()
        {
            Id = "station.move",
            Context = PromptContext.StationMove,
            Action = InputAction.MoveForward,
            Template = "Идите: {move_forward}{move_left}{move_back}{move_right} · мышь — смотреть",
            Priority = 40,
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "station.sprint",
            Context = PromptContext.StationSprint,
            Action = InputAction.Sprint,
            Template = "Зажмите {sprint}, чтобы бежать",
            Priority = 50,
        },
        new()
        {
            Id = "station.interact",
            Context = PromptContext.StationInteract,
            Action = InputAction.UiInteract,
            Template = "Нажмите {interact}, чтобы поговорить или открыть терминал",
            Priority = 60,
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "station.accept_contract",
            Context = PromptContext.StationAcceptContract,
            Action = InputAction.UiConfirm,
            Template = "Нажмите {confirm}, чтобы принять контракт",
            Priority = 80,
            GuideArticleId = "mission-board-l",
        },
        new()
        {
            Id = "flight.thrust",
            Context = PromptContext.FlightThrust,
            Action = InputAction.FlightThrustForward,
            Template = "Нажмите {thrust_forward}, чтобы лететь вперёд, {thrust_back} — чтобы тормозить",
            Priority = 60,
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "flight.target",
            Context = PromptContext.FlightTarget,
            Action = InputAction.FlightTargetNext,
            Template = "Нажмите {target_next}, чтобы выбрать цель, или {map} — чтобы открыть карту",
            Priority = 70,
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "flight.dock",
            Context = PromptContext.FlightDock,
            Action = InputAction.FlightDock,
            Template = "Станция рядом — нажмите {dock}, чтобы пристыковаться",
            Priority = 90,
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "flight.dock_assist",
            Context = PromptContext.FlightDockAssist,
            Action = InputAction.FlightDock,
            Template = "Нажмите {dock}, чтобы корабль сам подошёл к доку",
            Priority = 85,
            GuideArticleId = "station-free-roam",
        },
        new()
        {
            Id = "flight.land",
            Context = PromptContext.FlightLand,
            Action = InputAction.FlightLand,
            Template = "Планета в зоне посадки — нажмите {land}, чтобы сесть",
            Priority = 90,
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "flight.autopilot",
            Context = PromptContext.FlightAutopilot,
            Action = InputAction.FlightAutonav,
            Template = "Нажмите {autonav}, чтобы автопилот довёл корабль к цели",
            Priority = 65,
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "surface.return",
            Context = PromptContext.SurfaceReturn,
            Action = InputAction.UiInteract,
            Template = "У люка нажмите {interact}, чтобы сесть в корабль, затем {land} — чтобы взлететь",
            Priority = 80,
            GuideArticleId = "flight-controls",
        },
        new()
        {
            Id = "surface.collect",
            Context = PromptContext.SurfaceCollect,
            Action = InputAction.UiInteract,
            Template = "Нажмите {interact}, чтобы осмотреть или собрать находку",
            Priority = 70,
        },
        new()
        {
            Id = "surface.sprint",
            Context = PromptContext.SurfaceSprint,
            Action = InputAction.Sprint,
            Template = "Зажмите {sprint}, чтобы бежать",
            Priority = 55,
        },
        new()
        {
            Id = "surface.jump",
            Context = PromptContext.SurfaceJump,
            Action = InputAction.Jump,
            Template = "Нажмите {jump}, чтобы прыгнуть",
            Priority = 45,
        },
        new()
        {
            Id = "save.quick",
            Context = PromptContext.SaveQuick,
            Action = InputAction.QuickSave,
            Template = "Нажмите {save}, чтобы сохраниться, или {pause} → «Сохранить»",
            Priority = 50,
        },
        new()
        {
            Id = "menu.confirm",
            Context = PromptContext.MenuConfirm,
            Action = InputAction.UiConfirm,
            Template = "Нажмите {confirm}, чтобы выбрать пункт меню",
            Priority = 40,
        },
    };

    /// <summary>Все шаблоны подсказок.</summary>
    public static IReadOnlyList<ContextualPrompt> All => Prompts;

    /// <summary>Находит шаблон по контексту.</summary>
    /// <param name="context">Контекст.</param>
    /// <returns>Шаблон или <see langword="null"/>.</returns>
    public static ContextualPrompt? Find(PromptContext context)
    {
        for (int i = 0; i < Prompts.Length; i++)
        {
            if (Prompts[i].Context == context)
            {
                return Prompts[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает готовую подсказку под устройство ввода.</summary>
    /// <param name="context">Контекст.</param>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">ASCII-глифы для PlayStation.</param>
    /// <returns>Подсказка или <see langword="null"/>, если контекст неизвестен.</returns>
    public static ResolvedPrompt? Resolve(PromptContext context, InputDeviceKind device, bool asciiOnly = false)
    {
        ContextualPrompt? template = Find(context);
        if (template is null)
        {
            return null;
        }

        string text = PromptFormatter.Format(template.Template, device, asciiOnly);
        return new ResolvedPrompt(template.Id, template.Context, template.Action, text, template.Priority, template.GuideArticleId);
    }

    /// <summary>Все готовые подсказки под устройство, отсортированные по приоритету (выше — раньше).</summary>
    /// <param name="device">Устройство ввода.</param>
    /// <param name="asciiOnly">ASCII-глифы для PlayStation.</param>
    /// <returns>Список готовых подсказок.</returns>
    public static IReadOnlyList<ResolvedPrompt> ResolveAll(InputDeviceKind device, bool asciiOnly = false)
    {
        var result = new List<ResolvedPrompt>(Prompts.Length);
        for (int i = 0; i < Prompts.Length; i++)
        {
            result.Add(Resolve(Prompts[i].Context, device, asciiOnly)!);
        }

        result.Sort((left, right) =>
        {
            int priority = right.Priority.CompareTo(left.Priority);
            return priority != 0 ? priority : string.CompareOrdinal(left.Id, right.Id);
        });
        return result;
    }
}
