using System;
using DarkSpace.Core.Input;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты модального контекста путеводителя: первое нажатие H/F1 открывает панель и кладёт
/// модальный контекст, второе — снимает его, а повторные тапы внутри портального перехода
/// закрытия ничего не ломают.
/// </summary>
public sealed class ModalContextModelTests
{
    private const double Guard = PanelToggleModel.DefaultCloseGuardSeconds;

    [Fact]
    public void NewModel_StartsClosedWithoutContext()
    {
        var model = new ModalContextModel();

        Assert.False(model.IsOpen);
        Assert.False(model.IsClosing);
        Assert.False(model.HasContext);
        Assert.Equal(PanelTogglePhase.Closed, model.Phase);
    }

    [Fact]
    public void FirstTogglePushes_SecondTogglePops()
    {
        var model = new ModalContextModel();

        Assert.Equal(ModalContextRequest.Push, model.Toggle(1.0, panelOpen: false));
        Assert.True(model.IsOpen);
        Assert.True(model.HasContext);

        Assert.Equal(ModalContextRequest.Pop, model.Toggle(2.0, panelOpen: true));
        Assert.False(model.IsOpen);
        Assert.False(model.HasContext);
    }

    [Fact]
    public void ToggleInsideCloseGuard_IsIgnoredAndDoesNotReopen()
    {
        var model = new ModalContextModel();
        model.Toggle(1.0, panelOpen: false);
        model.Toggle(1.1, panelOpen: true);

        Assert.Equal(ModalContextRequest.None, model.Toggle(1.1 + (Guard * 0.5), panelOpen: false));
        Assert.False(model.HasContext);

        // Как только портальный переход закрытия перекрыт паузой, клавиша снова работает.
        Assert.Equal(ModalContextRequest.Push, model.Toggle(1.1 + Guard, panelOpen: false));
    }

    [Fact]
    public void Close_WhenPanelAlreadyClosed_ArmsGuardWithoutSecondPop()
    {
        var model = new ModalContextModel();
        model.Toggle(3.0, panelOpen: false);
        Assert.Equal(ModalContextRequest.Pop, model.Close(3.2, panelOpen: true));

        // Повторное закрытие (Esc + та же клавиша в одном кадре) не должно «попать» дважды.
        Assert.Equal(ModalContextRequest.None, model.Close(3.25, panelOpen: false));
        Assert.False(model.HasContext);
        Assert.True(model.IsClosing);
    }

    [Fact]
    public void ForcedOpen_FromPaletteIgnoresCloseGuard()
    {
        var model = new ModalContextModel();
        model.Toggle(1.0, panelOpen: false);
        model.Close(1.1, panelOpen: true);

        // Палитра команд/пункт меню открывают панель осознанно — защитная пауза не мешает.
        Assert.Equal(ModalContextRequest.Push, model.Open(panelOpen: false));
        Assert.True(model.HasContext);

        // Повторный Open при уже открытой панели контекст не дублирует.
        Assert.Equal(ModalContextRequest.None, model.Open(panelOpen: true));
    }

    [Fact]
    public void Sync_HealsStaleContext_WithoutDoublePush()
    {
        var model = new ModalContextModel();
        model.Toggle(1.0, panelOpen: false);

        Assert.Equal(ModalContextRequest.None, model.Sync(panelOpen: true));
        Assert.True(model.HasContext);

        // Панель закрылась в обход модели (сигнал/ошибка) — Sync обязан снять контекст один раз.
        Assert.Equal(ModalContextRequest.Pop, model.Sync(panelOpen: false));
        Assert.False(model.HasContext);
        Assert.Equal(ModalContextRequest.None, model.Sync(panelOpen: false));
    }

    [Fact]
    public void Sync_PushesMissingContext_WhenPanelOpenedOutsideHost()
    {
        var model = new ModalContextModel();

        Assert.Equal(ModalContextRequest.Push, model.Sync(panelOpen: true));
        Assert.True(model.IsOpen);
        Assert.Equal(ModalContextRequest.None, model.Sync(panelOpen: true));
    }

    [Fact]
    public void Reset_ForNewRun_ForgetsContextAndGuard()
    {
        var model = new ModalContextModel();
        model.Toggle(1.0, panelOpen: false);
        model.Close(1.1, panelOpen: true);

        model.Reset();

        Assert.False(model.IsOpen);
        Assert.False(model.HasContext);
        Assert.Equal(ModalContextRequest.Push, model.Toggle(1.15, panelOpen: false));
    }

    [Fact]
    public void InvalidClock_DoesNotThrowAndStillBalancesContext()
    {
        var model = new ModalContextModel();

        Assert.Equal(ModalContextRequest.Push, model.Toggle(double.NaN, panelOpen: false));
        Assert.Equal(ModalContextRequest.Pop, model.Close(double.PositiveInfinity, panelOpen: true));
        Assert.False(model.HasContext);
    }
}

/// <summary>
/// Повторные циклы «открыть/закрыть» во всех хостах путеводителя (полёт, пауза поверх полёта,
/// хаб станции, главное меню): стек контекстов ввода обязан вернуться к исходному, иначе Esc
/// «съедается» застрявшим контекстом.
/// </summary>
public sealed class GuideContextCycleTests
{
    private const double Guard = PanelToggleModel.DefaultCloseGuardSeconds;
    private const int Cycles = 25;

    [Fact]
    public void FlightGuide_RepeatedCycles_LeaveFlightContextOnTop()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.Flight);
        var guide = new ModalContextModel();
        double now = 1.0;

        for (int i = 0; i < Cycles; i++)
        {
            Assert.Equal(ModalContextRequest.Push, guide.Toggle(now, panelOpen: false));
            resolver.Push(InputContext.GuideModal);
            Assert.Equal(InputContext.GuideModal, resolver.Top);

            now += 0.7;
            Assert.Equal(ModalContextRequest.Pop, guide.Toggle(now, panelOpen: true));
            resolver.Pop(InputContext.GuideModal);

            Assert.Equal(InputContext.Flight, resolver.Top);
            Assert.Single(resolver.Snapshot());
            Assert.True(ContextResolver.IsActionAllowed(resolver.Top, InputAction.UiPause));

            now += Guard + 0.1;
        }
    }

    [Fact]
    public void PauseGuide_RepeatedCycles_KeepFlightAndPauseUnderGuide()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.Flight);
        resolver.Push(InputContext.Pause);
        var guide = new ModalContextModel();
        double now = 5.0;

        for (int i = 0; i < Cycles; i++)
        {
            // Путеводитель открывается прямо из паузы пунктом меню или клавишей H/F1.
            Assert.Equal(ModalContextRequest.Push, guide.Toggle(now, panelOpen: false));
            resolver.Push(InputContext.GuideModal);
            Assert.Equal(InputContext.GuideModal, resolver.Top);

            // Esc закрывает только верхний слой — путеводитель, а не паузу.
            now += 0.6;
            Assert.Equal(ModalContextRequest.Pop, guide.Toggle(now, panelOpen: true));
            resolver.Pop(InputContext.GuideModal);

            Assert.Equal(InputContext.Pause, resolver.Top);
            Assert.Equal(2, resolver.Count);
            Assert.True(ContextResolver.IsActionAllowed(resolver.Top, InputAction.UiPause));
            Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.UiBack));

            now += Guard + 0.1;
        }

        resolver.Pop(InputContext.Pause);
        Assert.Equal(InputContext.Flight, resolver.Top);
        Assert.Single(resolver.Snapshot());
    }

    [Fact]
    public void HubGuide_RepeatedCycles_LeaveStationRoamOnTop()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.StationRoam);
        var guide = new ModalContextModel();
        double now = 2.0;

        for (int i = 0; i < Cycles; i++)
        {
            Assert.Equal(ModalContextRequest.Push, guide.Toggle(now, panelOpen: false));
            resolver.Push(InputContext.GuideModal);
            now += 0.6;
            Assert.Equal(ModalContextRequest.Pop, guide.Toggle(now, panelOpen: true));
            resolver.Pop(InputContext.GuideModal);

            Assert.Equal(InputContext.StationRoam, resolver.Top);
            Assert.Single(resolver.Snapshot());
            now += Guard + 0.1;
        }
    }

    [Fact]
    public void MenuGuide_RepeatedCycles_LeaveMenuContextOnTop()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.Menu);
        var guide = new ModalContextModel();
        double now = 8.0;

        for (int i = 0; i < Cycles; i++)
        {
            Assert.Equal(ModalContextRequest.Push, guide.Toggle(now, panelOpen: false));
            resolver.Push(InputContext.MenuModal);
            now += 0.6;
            Assert.Equal(ModalContextRequest.Pop, guide.Toggle(now, panelOpen: true));
            resolver.Pop(InputContext.MenuModal);

            Assert.Equal(InputContext.Menu, resolver.Top);
            Assert.Single(resolver.Snapshot());
            now += Guard + 0.1;
        }
    }

    [Fact]
    public void DoubleTapDuringClosingPortal_NeverDuplicatesContext()
    {
        var resolver = new ContextResolver();
        resolver.Reset(InputContext.Flight);
        var guide = new ModalContextModel();

        for (int i = 0; i < Cycles; i++)
        {
            double now = i * 10.0;
            guide.Toggle(now, panelOpen: false);
            resolver.Push(InputContext.GuideModal);

            // Закрытие и «дребезг» в переходе: Push не должен появиться снова.
            guide.Toggle(now + 0.1, panelOpen: true);
            resolver.Pop(InputContext.GuideModal);
            Assert.Equal(ModalContextRequest.None, guide.Toggle(now + 0.15, panelOpen: false));
            Assert.Equal(ModalContextRequest.None, guide.Toggle(now + 0.2, panelOpen: false));

            Assert.Equal(InputContext.Flight, resolver.Top);
            Assert.Single(resolver.Snapshot());
        }
    }

    [Fact]
    public void GuideModal_AndPause_AllowTheGuideKeyToCloseTheTopLayer()
    {
        // Клавиша путеводителя должна проходить и в модалке, и в паузе: иначе закрыть
        // или открыть путеводитель из паузы нельзя без мыши.
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.GuideToggle));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.FlightGuide));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Pause, InputAction.GuideToggle));

        // Фон под модалкой не получает полётных действий — путеводитель действительно модальный.
        Assert.False(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.FlightThrustForward));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.GuideModal, InputAction.MapToggle));
    }
}