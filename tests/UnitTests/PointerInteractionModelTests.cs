using System.Collections.Generic;
using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты чистой логики указателя: хит-зоны (включая расширение под палец),
/// прокрутка колесом/перетаскиванием, полоса прокрутки и распознавание тач-жестов.
/// </summary>
public sealed class PointerInteractionModelTests
{
    [Fact]
    public void PointerRect_Contains_IsHalfOpenAndRejectsEmpty()
    {
        var rect = new PointerRect(10f, 20f, 30f, 40f);
        Assert.True(rect.Contains(10f, 20f));
        Assert.True(rect.Contains(39.9f, 59.9f));
        Assert.False(rect.Contains(40f, 20f));
        Assert.False(rect.Contains(10f, 60f));
        Assert.False(new PointerRect(0f, 0f, 0f, 10f).Contains(0f, 0f));
    }

    [Fact]
    public void PointerRect_ExpandToMinimum_KeepsCenterAndSkipsEmpty()
    {
        var rect = new PointerRect(100f, 100f, 20f, 10f);
        PointerRect expanded = rect.ExpandToMinimum(44f, 44f);
        Assert.Equal(88f, expanded.X, 3);
        Assert.Equal(83f, expanded.Y, 3);
        Assert.Equal(44f, expanded.Width, 3);
        Assert.Equal(44f, expanded.Height, 3);

        var empty = new PointerRect(0f, 0f, 0f, 0f);
        Assert.True(empty.ExpandToMinimum(44f, 44f).IsEmpty);
    }

    [Fact]
    public void HitTester_PrefersExactThenNearestExpanded()
    {
        var targets = new List<PointerRect>
        {
            new(0f, 0f, 20f, 20f),
            new(100f, 0f, 40f, 40f),
            new(200f, 0f, 20f, 20f),
        };

        Assert.Equal(1, PointerHitTester.HitTest(targets, 110f, 10f));
        Assert.Equal(-1, PointerHitTester.HitTest(targets, 50f, 10f));

        // Промах мимо маленькой кнопки на 4 px вниз — расширение 44 px делает её кликабельной.
        Assert.Equal(0, PointerHitTester.HitTestExpanded(targets, 10f, 24f, 44f, 44f));
        // Точное попадание в большую кнопку важнее соседней расширенной.
        Assert.Equal(1, PointerHitTester.HitTestExpanded(targets, 105f, 10f, 44f, 44f));
        // Среди двух расширенных выбирается ближайшая.
        var close = new List<PointerRect>
        {
            new(0f, 0f, 10f, 10f),
            new(60f, 0f, 10f, 10f),
        };
        Assert.Equal(1, PointerHitTester.HitTestExpanded(close, 36f, 5f, 60f, 44f));
    }

    [Fact]
    public void ScrollModel_ClampsAndAppliesWheel()
    {
        Assert.Equal(0, PointerScrollModel.Clamp(-5, 100));
        Assert.Equal(100, PointerScrollModel.Clamp(150, 100));
        Assert.Equal(0, PointerScrollModel.Clamp(50, -10));
        Assert.Equal(24, PointerScrollModel.ApplyWheel(0, 1, 24, 100));
        Assert.Equal(0, PointerScrollModel.ApplyWheel(10, -1, 24, 100));
        Assert.Equal(100, PointerScrollModel.ApplyWheel(90, 1, 24, 100));
        Assert.Equal(0, PointerScrollModel.ApplyWheel(0, 1, 0, 100));
    }

    [Fact]
    public void DragScroll_AccumulatesFractionalStepsAndResets()
    {
        var drag = new DragScrollModel();
        Assert.Equal(0, drag.Accumulate(10f, 16f));
        drag.Begin();
        Assert.True(drag.IsDragging);
        Assert.Equal(0, drag.Accumulate(10f, 16f));
        Assert.Equal(1, drag.Accumulate(10f, 16f));
        Assert.Equal(-1, drag.Accumulate(-32f, 16f));
        Assert.Equal(0, drag.Accumulate(float.NaN, 16f));
        Assert.Equal(0, drag.Accumulate(16f, 0f));
        drag.End();
        Assert.False(drag.IsDragging);
        Assert.Equal(0, drag.Accumulate(100f, 16f));
    }

    [Fact]
    public void ScrollBar_ComputesThumbAndMapsDragAndTrackClick()
    {
        ScrollBarMetrics metrics = ScrollBarModel.Compute(200f, 100f, 100f, 24f, 0f);
        Assert.Equal(100f, metrics.ThumbSize, 3);
        Assert.Equal(100f, metrics.Travel, 3);
        Assert.Equal(0f, metrics.ThumbOffset, 3);

        ScrollBarMetrics middle = ScrollBarModel.Compute(200f, 100f, 100f, 24f, 50f);
        Assert.Equal(50f, middle.ThumbOffset, 3);

        Assert.Equal(50, ScrollBarModel.ScrollForThumbDrag(0, 50f, 200f, 100f, 100f, 24f));
        Assert.Equal(100, ScrollBarModel.ScrollForThumbDrag(0, 999f, 200f, 100f, 100f, 24f));
        Assert.Equal(0, ScrollBarModel.ScrollForThumbDrag(50, -999f, 200f, 100f, 100f, 24f));
        Assert.Equal(0, ScrollBarModel.ScrollForThumbDrag(50, 40f, 200f, 100f, 0f, 24f));

        // Клик по центру дорожки (y=100) ставит центр бегунка в 100 → ratio 0.5 → 50.
        Assert.Equal(50, ScrollBarModel.ScrollForTrackClick(100f, 200f, 100f, 100f, 24f));
        Assert.Equal(0, ScrollBarModel.ScrollForTrackClick(5f, 200f, 100f, 100f, 24f));
        Assert.Equal(100, ScrollBarModel.ScrollForTrackClick(500f, 200f, 100f, 100f, 24f));
    }

    [Fact]
    public void TouchGestures_Tap_WithSmallJitter()
    {
        var model = new TouchGestureModel();
        Assert.Null(model.Down(0, 100f, 100f, 0));
        Assert.True(model.IsActive);
        Assert.Null(model.Move(0, 105f, 102f, 100));
        PointerGestureEvent? tap = model.Up(0, 106f, 103f, 180);
        Assert.NotNull(tap);
        Assert.Equal(PointerGestureKind.Tap, tap!.Value.Kind);
        Assert.Equal(106f, tap.Value.X);
        Assert.Equal(103f, tap.Value.Y);
        Assert.False(model.IsActive);
    }

    [Fact]
    public void TouchGestures_Drag_BeginMoveEnd()
    {
        var model = new TouchGestureModel();
        model.Down(1, 50f, 200f, 0);
        Assert.Null(model.Move(1, 55f, 195f, 20));

        PointerGestureEvent? begin = model.Move(1, 50f, 180f, 40);
        Assert.NotNull(begin);
        Assert.Equal(PointerGestureKind.DragBegin, begin!.Value.Kind);
        Assert.Equal(-5f, begin.Value.DeltaX);
        Assert.Equal(-15f, begin.Value.DeltaY);
        Assert.True(model.IsDragging);

        PointerGestureEvent? move = model.Move(1, 50f, 160f, 60);
        Assert.NotNull(move);
        Assert.Equal(PointerGestureKind.Drag, move!.Value.Kind);
        Assert.Equal(-20f, move.Value.DeltaY);

        PointerGestureEvent? end = model.Up(1, 50f, 150f, 80);
        Assert.NotNull(end);
        Assert.Equal(PointerGestureKind.DragEnd, end!.Value.Kind);
        Assert.Equal(-10f, end.Value.DeltaY);
        Assert.False(model.IsActive);
        Assert.False(model.IsDragging);
    }

    [Fact]
    public void TouchGestures_LongPress_FromPollAndFromUp_OnlyOnce()
    {
        var model = new TouchGestureModel();
        model.Down(2, 300f, 240f, 1000);
        Assert.Null(model.Poll(1200));
        PointerGestureEvent? longPress = model.Poll(1600);
        Assert.NotNull(longPress);
        Assert.Equal(PointerGestureKind.LongPress, longPress!.Value.Kind);
        Assert.Equal(300f, longPress.Value.X);
        Assert.True(model.LongPressFired);
        Assert.Null(model.Poll(2000));

        // Отпускание после сработавшего долгого тапа не даёт ни Tap, ни повторного LongPress.
        Assert.Null(model.Up(2, 300f, 240f, 2100));

        // Без Poll длинный удержанный тап распознаётся на отпускании.
        model.Down(3, 10f, 10f, 0);
        PointerGestureEvent? onUp = model.Up(3, 12f, 11f, 700);
        Assert.NotNull(onUp);
        Assert.Equal(PointerGestureKind.LongPress, onUp!.Value.Kind);
    }

    [Fact]
    public void TouchGestures_LongPressDoesNotFireAfterMovement()
    {
        var model = new TouchGestureModel();
        model.Down(0, 100f, 100f, 0);
        PointerGestureEvent? drag = model.Move(0, 130f, 100f, 100);
        Assert.NotNull(drag);
        Assert.Equal(PointerGestureKind.DragBegin, drag!.Value.Kind);
        Assert.Null(model.Poll(1000));
        PointerGestureEvent? end = model.Up(0, 130f, 100f, 1100);
        Assert.NotNull(end);
        Assert.Equal(PointerGestureKind.DragEnd, end!.Value.Kind);
    }

    [Fact]
    public void TouchGestures_SecondPointerIgnoredAndCancelReturns()
    {
        var model = new TouchGestureModel();
        model.Down(0, 10f, 10f, 0);
        Assert.Null(model.Down(1, 200f, 200f, 10));
        Assert.Equal(0, model.ActivePointerId);
        Assert.Null(model.Move(1, 250f, 250f, 20));
        Assert.Null(model.Up(1, 250f, 250f, 30));

        // Короткое движение меньше drag-порога, но дольше tap-окна — отмена.
        PointerGestureEvent? cancel = model.Up(0, 12f, 10f, 500);
        Assert.NotNull(cancel);
        Assert.Equal(PointerGestureKind.Cancel, cancel!.Value.Kind);
        Assert.False(model.IsActive);
    }

    [Fact]
    public void TouchGestures_Reset_AbandonsActiveTouch()
    {
        var model = new TouchGestureModel();
        model.Down(0, 10f, 10f, 0);
        model.Reset();
        Assert.False(model.IsActive);
        Assert.Null(model.Up(0, 10f, 10f, 20));
        Assert.Null(model.Poll(1000));
    }
}
