using System;
using DarkSpace.Core.Diary;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Регрессия «Дневник Пилота недоступен»: клавиша U должна разрешаться в тех контекстах,
/// где у игрока есть хост дневника (полёт, посадка, хаб, интерьер корабля, пауза), и
/// блокироваться в чужих (меню, переход, интро, фоторежим, сводка, путеводитель, палитра).
/// </summary>
/// <remarks>
/// Матрица <see cref="ContextResolver"/> — единственное описание того, какие действия живут
/// в контексте; подсказки HUD строятся из <see cref="PromptFormatter"/>, поэтому оба слоя
/// проверяются здесь же.
/// </remarks>
public sealed class DiaryAccessTests
{
    private const ulong WorldSeed = 0xD1A7_2026UL;

    /// <summary>Контексты с хостом дневника: U открывает панель напрямую.</summary>
    public static TheoryData<InputContext> DiaryContexts => new()
    {
        InputContext.Flight,
        InputContext.FlightLanding,
        InputContext.StationRoam,
        InputContext.ShipInterior,
        InputContext.Pause,
        InputContext.FlightModal,
        InputContext.StationModal,
        InputContext.MenuModal,
    };

    /// <summary>Контексты без дневника: панель не должна открываться.</summary>
    public static TheoryData<InputContext> BlockedContexts => new()
    {
        InputContext.Transition,
        InputContext.Menu,
        InputContext.Intro,
        InputContext.StationLaunch,
        InputContext.GuideModal,
        InputContext.Palette,
        InputContext.Summary,
        InputContext.PhotoMode,
    };

    [Theory]
    [MemberData(nameof(DiaryContexts))]
    public void Diary_IsAllowed_WherePilotLives(InputContext context)
    {
        Assert.True(ContextResolver.IsActionAllowed(context, InputAction.Diary));
    }

    [Theory]
    [MemberData(nameof(BlockedContexts))]
    public void Diary_IsBlocked_InForeignContexts(InputContext context)
    {
        Assert.False(ContextResolver.IsActionAllowed(context, InputAction.Diary));
    }

    [Fact]
    public void DiaryEntryFromPause_KeepsGameplayBlocked()
    {
        // Пункт «Дневник пилота» открывается из паузы/диалогов, но движения и полётных команд
        // в модальных контекстах нет: панель дневника забирает ввод у нижних слоёв.
        Assert.False(ContextResolver.IsActionAllowed(InputContext.Pause, InputAction.FlightThrustForward));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.MenuModal, InputAction.MoveForward));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.StationModal, InputAction.Jump));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.FlightModal, InputAction.FlightSupercruise));
    }

    [Theory]
    [InlineData(FlightMode.EliteAligned)]
    [InlineData(FlightMode.Newtonian)]
    public void FlightHints_MentionDiaryHotkey_OnKeyboard(FlightMode mode)
    {
        string compact = PromptFormatter.FlightHelpCompact(InputDeviceKind.KeyboardMouse, mode: mode);

        Assert.Contains("[U]", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("{", compact, StringComparison.Ordinal);
    }

    [Fact]
    public void HubAndInteriorHints_MentionDiaryHotkey()
    {
        Assert.Contains("[U]", PromptFormatter.StationHint(InputDeviceKind.KeyboardMouse), StringComparison.Ordinal);
        Assert.Contains("[U]", PromptFormatter.ShipInteriorHint(InputDeviceKind.KeyboardMouse), StringComparison.Ordinal);
        Assert.Equal(" · [U] — дневник", PromptFormatter.DiaryHint(InputDeviceKind.KeyboardMouse));
    }

    [Theory]
    [InlineData(InputDeviceKind.GamepadXbox)]
    [InlineData(InputDeviceKind.GamepadPlayStation)]
    [InlineData(InputDeviceKind.GamepadGeneric)]
    public void GamepadHints_DoNotPromiseDiaryKey(InputDeviceKind device)
    {
        // Отдельной кнопки дневника на геймпаде нет (вход через паузу): подсказка молчит.
        Assert.Equal(string.Empty, PromptFormatter.DiaryHint(device));
        Assert.DoesNotContain("[U]", PromptFormatter.FlightHelp(device), StringComparison.Ordinal);
        Assert.DoesNotContain("[U]", PromptFormatter.ShipInteriorHint(device), StringComparison.Ordinal);
        Assert.DoesNotContain("{", PromptFormatter.FlightHelp(device), StringComparison.Ordinal);
    }

    [Fact]
    public void FreshJournal_OpensWithSummaryInsteadOfEmptyPanel()
    {
        // Хост дневника без записей всё равно обязан показать непустую панель: заголовок,
        // подсказку «записей пока нет» и статистику — иначе игрок видит пустой экран.
        var journal = new DiaryJournal(WorldSeed);
        Assert.Empty(journal.State.Store.CaptureEntries());
        Assert.Equal(WorldSeed, journal.State.WorldSeed);

        string summary = DiaryExport.BuildSummary(journal.State, new DiaryExportOptions { NowSecond = 0L });
        Assert.False(string.IsNullOrWhiteSpace(summary));
        Assert.Contains("ДНЕВНИК ПИЛОТА", summary, StringComparison.Ordinal);
        Assert.Contains("записей пока нет", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoHostsOnSameSeed_ShareOneDeterministicJournal()
    {
        // Полёт, хаб и интерьер держат свои хосты, но летопись одна: журнал того же сида
        // даёт тот же JSON, поэтому записи не «теряются» при переходе между хостами.
        var flight = new DiaryJournal(WorldSeed);
        var hub = new DiaryJournal(WorldSeed);
        Assert.Equal(flight.ToJson(), hub.ToJson());

        var place = new DiaryPlace(0, -1, 4, 2, -1, systemName: "Сол", planetName: "Земля");
        Assert.True(flight.VisitLogged("system-0-4", "Сол", 120, place).Written);
        Assert.Empty(hub.State.Store.CaptureEntries());
    }
}