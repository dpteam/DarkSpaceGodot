using DarkSpace.Core.UI;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты чистой модели карты системы: зум/панорама вокруг курсора, выбор маркера мышью и
/// единая семантика Tab/Shift+Tab/Esc/Enter для карты и слоя карты мироздания.
/// </summary>
public sealed class SystemMapInteractionTests
{
    private const float HalfExtent = 186f;

    private static SystemMapMarker Body(int index, float x, float y, float radius = 5f)
        => new(SystemMapMarkerKind.Body, index, x, y, radius, $"планета {index + 1}");

    // ------------------------------------------------------------------
    // Зум и панорама
    // ------------------------------------------------------------------

    [Fact]
    public void Viewport_StartsAtWholeSystem()
    {
        var viewport = new SystemMapViewport();

        Assert.Equal(SystemMapViewport.MinZoom, viewport.Zoom);
        Assert.Equal(0f, viewport.PanX);
        Assert.Equal(0f, viewport.PanY);
        Assert.True(viewport.IsDefault);
    }

    [Fact]
    public void ZoomByStops_ClampsIntoRange()
    {
        var viewport = new SystemMapViewport();

        for (int i = 0; i < 20; i++)
        {
            viewport.ZoomByStops(1, 0f, 0f, HalfExtent);
        }

        Assert.Equal(SystemMapViewport.MaxZoom, viewport.Zoom);

        for (int i = 0; i < 40; i++)
        {
            viewport.ZoomByStops(-1, 0f, 0f, HalfExtent);
        }

        Assert.Equal(SystemMapViewport.MinZoom, viewport.Zoom);
        Assert.Equal(0f, viewport.PanX);
        Assert.Equal(0f, viewport.PanY);
    }

    [Fact]
    public void ZoomByStops_KeepsPointUnderCursor()
    {
        var viewport = new SystemMapViewport();
        const float pivotX = 74f;
        const float pivotY = -38f;

        // Пиксель содержимого, который сейчас находится под курсором.
        float contentX = (pivotX - viewport.PanX) / viewport.Zoom;
        float contentY = (pivotY - viewport.PanY) / viewport.Zoom;

        Assert.True(viewport.ZoomByStops(2, pivotX, pivotY, HalfExtent));

        Assert.Equal(pivotX, viewport.PanX + (contentX * viewport.Zoom), 3);
        Assert.Equal(pivotY, viewport.PanY + (contentY * viewport.Zoom), 3);
    }

    [Fact]
    public void ZoomByStops_ReturnsFalseAtLimit()
    {
        var viewport = new SystemMapViewport();

        Assert.False(viewport.ZoomByStops(-1, 10f, 10f, HalfExtent));
        Assert.True(viewport.IsDefault);
    }

    [Fact]
    public void PanBy_DoesNotMoveWholeSystemView()
    {
        var viewport = new SystemMapViewport();

        Assert.False(viewport.PanBy(80f, -40f, HalfExtent));
        Assert.Equal(0f, viewport.PanX);
        Assert.Equal(0f, viewport.PanY);
    }

    [Fact]
    public void PanBy_IsClampedAtMaxZoom()
    {
        var viewport = new SystemMapViewport();
        for (int i = 0; i < 40; i++)
        {
            viewport.ZoomByStops(1, 0f, 0f, HalfExtent);
        }

        Assert.True(viewport.PanBy(5000f, -5000f, HalfExtent));
        float limit = HalfExtent * (1f - (1f / SystemMapViewport.MaxZoom));
        Assert.Equal(limit, viewport.PanX, 3);
        Assert.Equal(-limit, viewport.PanY, 3);
    }

    [Fact]
    public void PanBy_IgnoresNonFiniteInput()
    {
        var viewport = new SystemMapViewport();
        viewport.ZoomByStops(2, 0f, 0f, HalfExtent);
        float before = viewport.PanX;

        Assert.False(viewport.PanBy(float.NaN, 0f, HalfExtent));
        Assert.Equal(before, viewport.PanX);
    }

    [Fact]
    public void Reset_ReturnsToWholeSystem()
    {
        var viewport = new SystemMapViewport();
        viewport.ZoomByStops(3, 40f, 40f, HalfExtent);
        viewport.PanBy(30f, 30f, HalfExtent);

        viewport.Reset();

        Assert.True(viewport.IsDefault);
        Assert.Equal(0f, viewport.PanX);
        Assert.Equal(0f, viewport.PanY);
    }

    // ------------------------------------------------------------------
    // Выбор маркера мышью
    // ------------------------------------------------------------------

    [Fact]
    public void Picker_HitsMarkerWithinTolerance()
    {
        var markers = new[] { Body(0, 100f, 100f) };

        Assert.True(SystemMapPicker.TryPick(markers, 100f + 5f + 6f, 100f, SystemMapPicker.DefaultTolerance, out var hit));
        Assert.Equal(SystemMapMarkerKind.Body, hit.Kind);
        Assert.Equal(0, hit.Index);
    }

    [Fact]
    public void Picker_IgnoresClickOutsideTolerance()
    {
        var markers = new[] { Body(0, 100f, 100f) };

        Assert.False(SystemMapPicker.TryPick(markers, 140f, 100f, SystemMapPicker.DefaultTolerance, out _));
    }

    [Fact]
    public void Picker_PrefersNearestMarker()
    {
        var markers = new[]
        {
            Body(0, 100f, 100f, 8f),
            Body(1, 114f, 100f, 8f),
        };

        Assert.True(SystemMapPicker.TryPick(markers, 112f, 100f, 0f, out var hit));
        Assert.Equal(1, hit.Index);
    }

    [Fact]
    public void Picker_ReturnsFalseForEmptyList()
    {
        Assert.False(SystemMapPicker.TryPick(System.Array.Empty<SystemMapMarker>(), 10f, 10f, 6f, out _));
    }

    [Fact]
    public void Picker_SelectsStationAndCuriosityKinds()
    {
        var markers = new[]
        {
            new SystemMapMarker(SystemMapMarkerKind.Station, -1, 50f, 50f, 7f, "станция"),
            new SystemMapMarker(SystemMapMarkerKind.Curiosity, 3, 200f, 200f, 5f, "аномалия"),
        };

        Assert.True(SystemMapPicker.TryPick(markers, 50f, 50f, 0f, out var station));
        Assert.Equal(SystemMapMarkerKind.Station, station.Kind);
        Assert.Equal(-1, station.Index);

        Assert.True(SystemMapPicker.TryPick(markers, 200f, 200f, 0f, out var curiosity));
        Assert.Equal(SystemMapMarkerKind.Curiosity, curiosity.Kind);
        Assert.Equal(3, curiosity.Index);
    }

    // ------------------------------------------------------------------
    // Семантика клавиш карты
    // ------------------------------------------------------------------

    [Fact]
    public void Input_EscapeClosesMap()
    {
        var state = new SystemMapInputState(false, false, Back: true, false, false, false);

        Assert.Equal(SystemMapIntent.CloseMap, SystemMapInputModel.Resolve(state));
    }

    [Fact]
    public void Input_TabIsSingleMapToggle()
    {
        var state = new SystemMapInputState(KeyboardTab: true, false, false, false, false, false);

        // Tab — тумблер: в открытой карте он её закрывает, а не уводит на другой экран.
        Assert.Equal(SystemMapIntent.CloseMap, SystemMapInputModel.Resolve(state));
    }

    [Fact]
    public void Input_ShiftTabOpensUniverseLayer()
    {
        var state = new SystemMapInputState(false, ShiftTab: true, false, false, false, false);

        Assert.Equal(SystemMapIntent.OpenUniverseLayer, SystemMapInputModel.Resolve(state));
    }

    [Fact]
    public void Input_EnterAndPointerDoubleClickConfirmTarget()
    {
        var keyboard = new SystemMapInputState(false, false, false, Confirm: true, false, false);
        var pointer = new SystemMapInputState(false, false, false, false, false, PointerConfirm: true);

        Assert.Equal(SystemMapIntent.ConfirmTarget, SystemMapInputModel.Resolve(keyboard));
        Assert.Equal(SystemMapIntent.ConfirmTarget, SystemMapInputModel.Resolve(pointer));
    }

    [Fact]
    public void Input_RightClickClosesMap()
    {
        var state = new SystemMapInputState(false, false, false, false, PointerClose: true, false);

        Assert.Equal(SystemMapIntent.CloseMap, SystemMapInputModel.Resolve(state));
    }

    [Fact]
    public void Input_NoInputDoesNothing()
    {
        Assert.Equal(SystemMapIntent.None, SystemMapInputModel.Resolve(default));
    }

    [Fact]
    public void Input_CloseWinsOverLayerAndConfirm()
    {
        var state = new SystemMapInputState(
            KeyboardTab: false,
            ShiftTab: true,
            Back: true,
            Confirm: true,
            PointerClose: false,
            PointerConfirm: true);

        Assert.Equal(SystemMapIntent.CloseMap, SystemMapInputModel.Resolve(state));
    }

    [Fact]
    public void Input_TabWinsOverShiftTabWhenBothArrive()
    {
        var state = new SystemMapInputState(true, true, false, true, false, false);

        Assert.Equal(SystemMapIntent.CloseMap, SystemMapInputModel.Resolve(state));
    }
}