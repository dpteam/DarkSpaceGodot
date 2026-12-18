using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты переключателя панелей: первое нажатие открывает, второе закрывает, а нажатия во
/// время закрывающего перехода не открывают панель заново (H/F1 в путеводителе не должен
/// сбрасывать прокрутку и фокус вместо закрытия).
/// </summary>
public sealed class PanelToggleModelTests
{
    private const double Guard = PanelToggleModel.DefaultCloseGuardSeconds;

    [Fact]
    public void NewModel_StartsClosed_AndFirstPressOpens()
    {
        var model = new PanelToggleModel();

        Assert.Equal(PanelTogglePhase.Closed, model.Phase);
        Assert.True(model.IsClosed);
        Assert.False(model.IsOpen);
        Assert.Equal(PanelToggleRequest.Open, model.Decide(0.0));
    }

    [Fact]
    public void SecondPress_Closes()
    {
        var model = new PanelToggleModel();
        model.MarkOpened();

        Assert.True(model.IsOpen);
        Assert.Equal(PanelToggleRequest.Close, model.Decide(5.0));
    }

    [Fact]
    public void PressDuringClosing_IsIgnored_AndDoesNotReopen()
    {
        var model = new PanelToggleModel();
        model.MarkOpened();
        model.MarkClosing(1.0);

        Assert.True(model.IsClosing);
        Assert.Equal(PanelToggleRequest.None, model.Decide(1.0 + (Guard * 0.25)));
        Assert.Equal(PanelToggleRequest.None, model.Decide(1.0 + (Guard * 0.99)));
        // Модель не мутирует состояние на игнорируемом нажатии: панель остаётся в закрытии.
        Assert.Equal(PanelTogglePhase.Closing, model.Phase);
    }

    [Fact]
    public void AfterCloseGuard_PressOpensAgain()
    {
        var model = new PanelToggleModel();
        model.MarkOpened();
        model.MarkClosing(1.0);

        Assert.Equal(PanelToggleRequest.Open, model.Decide(1.0 + Guard));
        Assert.Equal(PanelTogglePhase.Closed, model.PhaseAt(1.0 + Guard));
    }

    [Fact]
    public void DoubleTap_WhileClosingNeverReopensPanel()
    {
        var model = new PanelToggleModel();
        double now = 10.0;

        // Первое нажатие: панель открывается.
        Assert.Equal(PanelToggleRequest.Open, model.Decide(now));
        model.MarkOpened();

        // Второе нажатие: панель закрывается (а не «переоткрывается» со сбросом навигации).
        now += 0.15;
        Assert.Equal(PanelToggleRequest.Close, model.Decide(now));
        model.MarkClosing(now);

        // Третий тап попадает в портальный переход закрытия — панель не должна воскреснуть.
        now += 0.10;
        Assert.Equal(PanelToggleRequest.None, model.Decide(now));
        now += 0.10;
        Assert.Equal(PanelToggleRequest.None, model.Decide(now));
        Assert.Equal(PanelTogglePhase.Closing, model.Phase);

        // После завершения перехода клавиша снова работает штатно.
        now += Guard;
        Assert.Equal(PanelToggleRequest.Open, model.Decide(now));
    }

    [Fact]
    public void Decide_DoesNotFlipPhase_WhenRequestIsNotApplied()
    {
        // Одно физическое нажатие H/F1 взводит и FlightGuide, и GuideToggle: хост обязан принять
        // одно решение на кадр, но даже повторный Decide не должен «переключить» панель сам.
        var model = new PanelToggleModel();

        Assert.Equal(PanelToggleRequest.Open, model.Decide(0.0));
        Assert.Equal(PanelToggleRequest.Open, model.Decide(0.0));
        Assert.Equal(PanelTogglePhase.Closed, model.Phase);

        model.MarkOpened();
        Assert.Equal(PanelToggleRequest.Close, model.Decide(0.0));
        Assert.Equal(PanelToggleRequest.Close, model.Decide(0.0));
        Assert.Equal(PanelTogglePhase.Open, model.Phase);
    }

    [Fact]
    public void HostClose_FromEsc_AlsoArmsCloseGuard()
    {
        // Esc закрывает панель в обход клавиши путеводителя: модель узнаёт об этом через MarkClosing.
        var model = new PanelToggleModel();
        model.MarkOpened();
        model.MarkClosing(2.0);

        Assert.Equal(PanelToggleRequest.None, model.Decide(2.0 + (Guard * 0.5)));
        Assert.Equal(PanelToggleRequest.Open, model.Decide(2.0 + Guard));
    }

    [Fact]
    public void PanelOpenedOutsideToggleKey_ClosesOnFirstPress()
    {
        // Панель открыта из палитры команд (PaletteCommand.Guide) — первое нажатие H/F1 её закрывает.
        var model = new PanelToggleModel();
        model.MarkOpened();

        Assert.Equal(PanelToggleRequest.Close, model.Decide(7.5));
    }

    [Fact]
    public void Reset_ForNextRun_AllowsImmediateOpenWithoutGuard()
    {
        var model = new PanelToggleModel();
        model.MarkOpened();
        model.MarkClosing(3.0);

        model.Reset();

        Assert.Equal(PanelTogglePhase.Closed, model.Phase);
        Assert.Equal(PanelToggleRequest.Open, model.Decide(3.0));
    }

    [Fact]
    public void CloseGuard_IsNotShorterThanPortalTransition()
    {
        Assert.True(
            Guard >= UiPortalDurations.Normal.TotalSeconds,
            "защитная пауза закрытия должна перекрывать обычный портальный переход");
        Assert.True(Guard >= UiPortalDurations.LowSpec.TotalSeconds);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-1.0)]
    public void InvalidCloseGuard_FallsBackToDefault(double requested)
    {
        var model = new PanelToggleModel(requested);

        Assert.Equal(PanelToggleModel.DefaultCloseGuardSeconds, model.CloseGuardSeconds, 6);
    }

    [Fact]
    public void CloseGuard_IsClampedToSafeRange()
    {
        Assert.Equal(PanelToggleModel.MaxCloseGuardSeconds, new PanelToggleModel(50.0).CloseGuardSeconds, 6);
        Assert.Equal(PanelToggleModel.MinCloseGuardSeconds, new PanelToggleModel(0.0).CloseGuardSeconds, 6);
    }

    [Fact]
    public void ZeroCloseGuard_AllowsImmediateReopen()
    {
        var model = new PanelToggleModel(0.0);
        model.MarkOpened();
        model.MarkClosing(1.0);

        Assert.Equal(PanelToggleRequest.Open, model.Decide(1.0));
    }

    [Fact]
    public void NonFiniteClock_IsTreatedAsZeroAndDoesNotThrow()
    {
        var model = new PanelToggleModel();
        model.MarkOpened();
        model.MarkClosing(double.NaN);

        // Нечисловое время начала закрытия считается нулём: пауза ещё идёт.
        Assert.Equal(PanelToggleRequest.None, model.Decide(double.PositiveInfinity));
        Assert.Equal(PanelToggleRequest.Open, model.Decide(Guard));

        model.MarkOpened();
        Assert.Equal(PanelToggleRequest.Close, model.Decide(double.NegativeInfinity));
    }

    [Fact]
    public void PhaseAt_ResolvesExpiredCloseAsClosed()
    {
        var model = new PanelToggleModel();
        model.MarkOpened();
        model.MarkClosing(4.0);

        Assert.Equal(PanelTogglePhase.Closing, model.PhaseAt(4.0 + (Guard * 0.5)));
        Assert.Equal(PanelTogglePhase.Closed, model.PhaseAt(4.0 + Guard));
    }
}

/// <summary>
/// Проверки маршрутизации клавиши путеводителя: одно нажатие H/F1 — одно решение, а модальный
/// контекст путеводителя не выпускает клавиши в полёт и разрешает закрытие по Esc.
/// </summary>
public sealed class GuideToggleRoutingTests
{
    [Fact]
    public void GuideKeys_ShareTheSamePhysicalKeys()
    {
        // FlightGuide (открыть в полёте) и GuideToggle (закрыть/открыть в меню) висят на одних
        // и тех же H/F1: физическое нажатие даёт два фронта, поэтому хост обязан принять одно
        // решение за кадр (см. PanelToggleModel.Decide).
        AssertPhysicalKey(InputAction.FlightGuide, KeyId.H, KeyId.F1);
        AssertPhysicalKey(InputAction.GuideToggle, KeyId.H, KeyId.F1);
    }

    [Fact]
    public void GuideKeys_AreAllowedInFlightAndInGuideModal()
    {
        // Открытие из полёта.
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.FlightGuide));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.GuideToggle));

        // Закрытие, пока панель открыта: клавиша не должна «теряться» в модальном контексте.
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.FlightGuide));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.GuideToggle));
    }

    [Fact]
    public void GuideModal_AllowsBackAndConfirm_ButBlocksFlightControls()
    {
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.UiBack));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.GuideBackToList));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.UiConfirm));

        // Пока путеводитель открыт, полётные оси не проходят: панель действительно модальная.
        Assert.False(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.FlightThrustForward));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.FlightCascade));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.MapToggle));
    }

    [Fact]
    public void GuideModal_UsesVisiblePointer()
    {
        Assert.Equal(PointerMode.Visible, ContextResolver.MouseModeFor(InputContext.GuideModal));
        Assert.True(InputContext.GuideModal.IsModal());
    }

    private static void AssertPhysicalKey(InputAction action, params KeyId[] keys)
    {
        IReadOnlyList<Binding> bindings = BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, action);
        foreach (KeyId key in keys)
        {
            Assert.True(
                bindings.Any(b => b.Device == BindingDevice.Keyboard && b.Code == (int)key && b.IsPhysical && !b.Shift),
                $"{action} must have physical key {key}");
        }
    }
}