using System;
using DarkSpace.Core.Input;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Очередь отложенных отпусканий тач-оверлея. Регрессия: скрытие оверлея (открылась модалка
/// тем же тапом, потеря фокуса) раньше выбрасывало очередь вместе с нажатием — действие
/// оставалось зажатым в <c>Input</c>, а release-гейт <c>Controls</c> уже не снимался.
/// </summary>
public sealed class TouchActionReleasesTests
{
    [Fact]
    public void Enqueue_OnlyButtons_AndDeduplicates()
    {
        var releases = new TouchActionReleases();

        Assert.False(releases.Enqueue(TouchWidgetId.StickPrimary));
        Assert.False(releases.Enqueue(TouchWidgetId.StickSecondary));
        Assert.Equal(0, releases.Count);

        Assert.True(releases.Enqueue(TouchWidgetId.ButtonPause));
        Assert.False(releases.Enqueue(TouchWidgetId.ButtonPause));
        Assert.Equal(1, releases.Count);

        Assert.True(releases.Enqueue(TouchWidgetId.ButtonMap));
        Assert.Equal(2, releases.Count);
    }

    [Fact]
    public void TakeAll_ReturnsActionsInOrder_AndClearsQueue()
    {
        var releases = new TouchActionReleases();
        releases.Enqueue(TouchWidgetId.ButtonInteract);
        releases.Enqueue(TouchWidgetId.ButtonBack);

        InputAction[] taken = releases.TakeAll();

        Assert.Equal(new[] { InputAction.UiInteract, InputAction.UiBack }, taken);
        Assert.Equal(0, releases.Count);
        Assert.Empty(releases.TakeAll());
    }

    [Fact]
    public void Cancel_OnRepress_KeepsTheNewPress()
    {
        var releases = new TouchActionReleases();
        releases.Enqueue(TouchWidgetId.ButtonConfirm);

        Assert.True(releases.Cancel(TouchWidgetId.ButtonConfirm));
        Assert.Equal(0, releases.Count);
        Assert.False(releases.Cancel(TouchWidgetId.ButtonConfirm));
        Assert.False(releases.Cancel(TouchWidgetId.StickPrimary));
    }

    [Fact]
    public void OverlayHiding_KeepsReleasesForTheNextFlush()
    {
        // Именно этот сценарий был сломан: касание открыло паузу, оверлей скрылся,
        // отпускания накоплены и обязаны дойти до движка следующим кадром.
        var releases = new TouchActionReleases();
        releases.Enqueue(TouchWidgetId.ButtonPause);

        Assert.Equal(1, releases.Count);
        InputAction[] flushed = releases.TakeAll();
        Assert.Single(flushed);
        Assert.Equal(InputAction.UiPause, flushed[0]);
    }

    [Fact]
    public void EnqueueAction_WorksForActionsWithoutWidget()
    {
        var releases = new TouchActionReleases();

        Assert.True(releases.EnqueueAction(InputAction.UiConfirm));
        Assert.False(releases.EnqueueAction(InputAction.UiConfirm));
        Assert.True(releases.CancelAction(InputAction.UiConfirm));
        Assert.Equal(0, releases.Count);
    }
}