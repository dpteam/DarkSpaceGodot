using System;
using DarkSpace.Core.UI;
using Godot;

namespace DarkSpace.UI.Widgets;

/// <summary>
/// Мост между событиями касания Godot и чистой машиной жестов
/// <see cref="TouchGestureModel"/>: переводит <see cref="InputEventScreenTouch"/> и
/// <see cref="InputEventScreenDrag"/> в локальные координаты панели и отдаёт распознанные жесты.
/// </summary>
/// <remarks>
/// Мышь на панелях обрабатывается отдельно (ЛКМ/ПКМ/колесо). Эмулированные из тача мышиные
/// события (<see cref="InputEvent.DeviceIdEmulation"/>) отфильтровываются вызывающей стороной,
/// чтобы не было двойного срабатывания. Время берётся из <see cref="Time.GetTicksMsec"/>.
/// </remarks>
public sealed class PointerGestureTracker
{
    private readonly TouchGestureModel _model;

    /// <summary>Создаёт трекер с порогами по умолчанию.</summary>
    public PointerGestureTracker()
    {
        _model = new TouchGestureModel();
    }

    /// <summary>Создаёт трекер с явными порогами распознавания.</summary>
    /// <param name="config">Пороги жестов.</param>
    public PointerGestureTracker(TouchGestureConfig config)
    {
        _model = new TouchGestureModel(config);
    }

    /// <summary>Активно ли касание в данный момент.</summary>
    public bool IsActive => _model.IsActive;

    /// <summary>Идёт ли перетаскивание.</summary>
    public bool IsDragging => _model.IsDragging;

    /// <summary>
    /// Обрабатывает событие касания/перетаскивания. Для остальных событий возвращает <see langword="null"/>.
    /// </summary>
    /// <param name="event">Событие Godot.</param>
    /// <param name="localPosition">Позиция в локальных координатах панели.</param>
    /// <param name="nowMs">Текущее время в миллисекундах.</param>
    public PointerGestureEvent? ProcessTouch(InputEvent @event, Vector2 localPosition, long nowMs)
    {
        switch (@event)
        {
            case InputEventScreenTouch touch:
                return touch.Pressed
                    ? _model.Down(touch.Index, localPosition.X, localPosition.Y, nowMs)
                    : _model.Up(touch.Index, localPosition.X, localPosition.Y, nowMs);

            case InputEventScreenDrag drag:
                return _model.Move(drag.Index, localPosition.X, localPosition.Y, nowMs);

            default:
                return null;
        }
    }

    /// <summary>Опрос по времени: выдаёт долгий тап, если палец удерживается достаточно долго.</summary>
    public PointerGestureEvent? Poll(long nowMs) => _model.Poll(nowMs);

    /// <summary>Сбрасывает активное касание (закрытие/переоткрытие панели, потеря фокуса).</summary>
    public void Reset() => _model.Reset();

    /// <summary>Текущее время в миллисекундах для передачи в жесты.</summary>
    public static long NowMs => (long)Time.GetTicksMsec();

    /// <summary>
    /// Переводит позицию события из координат вьюпорта в локальные координаты контрола
    /// (учитывает смещение/масштаб родителя и CanvasLayer).
    /// </summary>
    public static Vector2 ToLocal(Control control, Vector2 viewportPosition)
        => control.GetGlobalTransformWithCanvas().AffineInverse() * viewportPosition;

    /// <summary>
    /// <see langword="true"/>, если событие — синтетическая мышь, порождённая движком из касания.
    /// Такие события не должны обрабатываться второй раз вместе с <see cref="InputEventScreenTouch"/>.
    /// </summary>
    public static bool IsEmulatedMouse(InputEvent @event)
        => @event.Device == InputEvent.DeviceIdEmulation;
}

/// <summary>Расширения <see cref="Rect2"/> для удобных тач-хит-зон.</summary>
public static class PointerRectGodotExtensions
{
    /// <summary>
    /// Расширяет прямоугольник до минимального размера хит-зоны (по умолчанию 44×44 логических px),
    /// сохраняя центр. Пустой прямоугольник не расширяется.
    /// </summary>
    public static Rect2 ExpandToTouch(this Rect2 rect, float minimumWidth = 44f, float minimumHeight = 44f)
    {
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f)
        {
            return rect;
        }

        float width = MathF.Max(rect.Size.X, minimumWidth);
        float height = MathF.Max(rect.Size.Y, minimumHeight);
        Vector2 center = rect.Position + (rect.Size * 0.5f);
        return new Rect2(center - (new Vector2(width, height) * 0.5f), new Vector2(width, height));
    }
}
