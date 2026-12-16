using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>
/// Прямоугольная хит-зона указателя в логических пикселях 640×480 без привязки к Godot.
/// Используется панелями для проверки попадания мыши/тапа по отрисованным элементам.
/// </summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина (не меньше нуля).</param>
/// <param name="Height">Высота (не меньше нуля).</param>
public readonly record struct PointerRect(float X, float Y, float Width, float Height)
{
    /// <summary>Правый край (не включительно для <see cref="Contains"/>).</summary>
    public float Right => X + Width;

    /// <summary>Нижний край (не включительно для <see cref="Contains"/>).</summary>
    public float Bottom => Y + Height;

    /// <summary>Пустая ли зона (нулевая или отрицательная ширина/высота).</summary>
    public bool IsEmpty => Width <= 0f || Height <= 0f;

    /// <summary>Проверяет, попадает ли точка внутрь зоны (правый/нижний край не включительны).</summary>
    public bool Contains(float pointX, float pointY)
        => !IsEmpty && pointX >= X && pointX < Right && pointY >= Y && pointY < Bottom;

    /// <summary>Расширяет зону на заданные отступы со всех сторон (не уходя в отрицательный размер).</summary>
    public PointerRect Inflate(float horizontal, float vertical)
    {
        float safeHorizontal = MathF.Max(0f, horizontal);
        float safeVertical = MathF.Max(0f, vertical);
        return new PointerRect(
            X - safeHorizontal,
            Y - safeVertical,
            MathF.Max(0f, Width + (safeHorizontal * 2f)),
            MathF.Max(0f, Height + (safeVertical * 2f)));
    }

    /// <summary>
    /// Расширяет зону до минимального размера хит-зоны (для тача), сохраняя центр.
    /// Пустые зоны не расширяются и остаются пустыми.
    /// </summary>
    public PointerRect ExpandToMinimum(float minimumWidth, float minimumHeight)
    {
        if (IsEmpty)
        {
            return this;
        }

        float width = MathF.Max(Width, MathF.Max(0f, minimumWidth));
        float height = MathF.Max(Height, MathF.Max(0f, minimumHeight));
        return new PointerRect(X - ((width - Width) * 0.5f), Y - ((height - Height) * 0.5f), width, height);
    }

    /// <summary>Квадрат расстояния от точки до ближайшей точки прямоугольника (0 — внутри).</summary>
    public float DistanceSquaredTo(float pointX, float pointY)
    {
        if (IsEmpty)
        {
            return float.PositiveInfinity;
        }

        float clampedX = Math.Clamp(pointX, X, Right);
        float clampedY = Math.Clamp(pointY, Y, Bottom);
        float dx = pointX - clampedX;
        float dy = pointY - clampedY;
        return (dx * dx) + (dy * dy);
    }
}

/// <summary>
/// Чистый hit-testing по списку прямоугольных зон: сначала точное попадание,
/// затем (для тача) — по зонам, расширенным до минимального размера.
/// </summary>
public static class PointerHitTester
{
    /// <summary>Индекс первой зоны, содержащей точку, или -1.</summary>
    public static int HitTest(IReadOnlyList<PointerRect> targets, float x, float y)
    {
        if (targets is null)
        {
            return -1;
        }

        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i].Contains(x, y))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Индекс зоны с учётом минимального размера хит-зоны (например, 44×44 для пальца).
    /// Сначала проверяются исходные границы (приоритет визуально точного попадания),
    /// затем расширенные; среди расширенных выбирается ближайшая к точке зона.
    /// </summary>
    public static int HitTestExpanded(
        IReadOnlyList<PointerRect> targets,
        float x,
        float y,
        float minimumWidth,
        float minimumHeight)
    {
        if (targets is null || targets.Count == 0)
        {
            return -1;
        }

        int exact = HitTest(targets, x, y);
        if (exact >= 0)
        {
            return exact;
        }

        int bestIndex = -1;
        float bestDistance = float.PositiveInfinity;
        for (int i = 0; i < targets.Count; i++)
        {
            PointerRect expanded = targets[i].ExpandToMinimum(minimumWidth, minimumHeight);
            if (!expanded.Contains(x, y))
            {
                continue;
            }

            float distance = targets[i].DistanceSquaredTo(x, y);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = i;
            }
        }

        return bestIndex;
    }
}

/// <summary>Простые операции прокрутки списков и полос прокрутки (чистая логика).</summary>
public static class PointerScrollModel
{
    /// <summary>Зажимает прокрутку в диапазон [0; maxScroll].</summary>
    public static int Clamp(int value, int maxScroll)
        => Math.Clamp(value, 0, Math.Max(0, maxScroll));

    /// <summary>
    /// Применяет шаг колеса/клавиш к прокрутке. Положительный <paramref name="steps"/>
    /// прокручивает вниз; отрицательный — вверх.
    /// </summary>
    public static int ApplyWheel(int current, int steps, int stepPx, int maxScroll)
    {
        int max = Math.Max(0, maxScroll);
        if (stepPx <= 0 || steps == 0)
        {
            return Clamp(current, max);
        }

        return Clamp(current + (steps * stepPx), max);
    }
}

/// <summary>
/// Накопитель перетаскивания для прокрутки списка: переводит пиксельное смещение
/// пальца/мыши в целые строки (или пиксели при единице измерения 1).
/// </summary>
public sealed class DragScrollModel
{
    private float _remainder;

    /// <summary>Идёт ли сейчас перетаскивание.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>Начинает перетаскивание и сбрасывает накопленный остаток.</summary>
    public void Begin()
    {
        _remainder = 0f;
        IsDragging = true;
    }

    /// <summary>
    /// Накапливает смещение в пикселях и возвращает целое число шагов прокрутки.
    /// Некорректные (NaN/∞) или неположительные единицы измерения игнорируются.
    /// </summary>
    /// <param name="deltaPixels">Смещение указателя в пикселях (положительное — вниз).</param>
    /// <param name="unitPixels">Размер шага в пикселях (высота строки либо 1 для пиксельной прокрутки).</param>
    public int Accumulate(float deltaPixels, float unitPixels)
    {
        if (!IsDragging || !float.IsFinite(deltaPixels) || unitPixels <= 0f || !float.IsFinite(unitPixels))
        {
            return 0;
        }

        _remainder += deltaPixels;
        float stepsFloat = _remainder / unitPixels;
        int steps = (int)stepsFloat;
        _remainder -= steps * unitPixels;
        return steps;
    }

    /// <summary>Завершает перетаскивание и сбрасывает остаток.</summary>
    public void End()
    {
        IsDragging = false;
        _remainder = 0f;
    }

    /// <summary>Сбрасывает состояние без ожидания отпускания указателя.</summary>
    public void Reset() => End();
}

/// <summary>Геометрия полосы прокрутки: размер и смещение бегунка.</summary>
/// <param name="ThumbSize">Длина бегунка в пикселях.</param>
/// <param name="ThumbOffset">Смещение бегунка от начала дорожки.</param>
/// <param name="Travel">Доступный ход бегунка (дорожка минус бегунок).</param>
public readonly record struct ScrollBarMetrics(float ThumbSize, float ThumbOffset, float Travel);

/// <summary>Расчёт бегунка полосы прокрутки и перетаскивания (чистая логика, без Godot).</summary>
public static class ScrollBarModel
{
    /// <summary>Вычисляет размер и положение бегунка для текущей прокрутки.</summary>
    public static ScrollBarMetrics Compute(
        float trackLength,
        float viewportLength,
        float maxScroll,
        float minThumb,
        float scroll)
    {
        float safeTrack = MathF.Max(0f, trackLength);
        float safeViewport = MathF.Max(0f, viewportLength);
        float safeMinThumb = MathF.Max(0f, minThumb);
        float safeMaxScroll = MathF.Max(0f, maxScroll);
        if (safeTrack <= 0f)
        {
            return new ScrollBarMetrics(0f, 0f, 0f);
        }

        float total = safeViewport + safeMaxScroll;
        float ratio = total > 0f ? Math.Clamp(safeViewport / total, 0f, 1f) : 1f;
        float thumb = Math.Clamp(MathF.Max(safeMinThumb, safeTrack * ratio), 1f, safeTrack);
        float travel = MathF.Max(0f, safeTrack - thumb);
        float scrollRatio = safeMaxScroll > 0f ? Math.Clamp(scroll / safeMaxScroll, 0f, 1f) : 0f;
        return new ScrollBarMetrics(thumb, travel * scrollRatio, travel);
    }

    /// <summary>
    /// Новая прокрутка при перетаскивании бегунка: смещение указателя переводится
    /// в долю хода и масштабируется на максимальную прокрутку.
    /// </summary>
    public static int ScrollForThumbDrag(
        int startScroll,
        float dragPixels,
        float trackLength,
        float viewportLength,
        float maxScroll,
        float minThumb)
    {
        int max = Math.Max(0, (int)MathF.Round(MathF.Max(0f, maxScroll)));
        if (max <= 0)
        {
            return 0;
        }

        ScrollBarMetrics metrics = Compute(trackLength, viewportLength, max, minThumb, startScroll);
        if (metrics.Travel <= 0f)
        {
            return PointerScrollModel.Clamp(startScroll, max);
        }

        float startRatio = Math.Clamp((float)startScroll / max, 0f, 1f);
        float nextRatio = Math.Clamp(startRatio + (dragPixels / metrics.Travel), 0f, 1f);
        return PointerScrollModel.Clamp((int)MathF.Round(nextRatio * max), max);
    }

    /// <summary>
    /// Прокрутка при клике по дорожке: центр бегунка ставится в точку клика.
    /// </summary>
    public static int ScrollForTrackClick(
        float clickY,
        float trackLength,
        float viewportLength,
        float maxScroll,
        float minThumb)
    {
        int max = Math.Max(0, (int)MathF.Round(MathF.Max(0f, maxScroll)));
        if (max <= 0)
        {
            return 0;
        }

        ScrollBarMetrics metrics = Compute(trackLength, viewportLength, max, minThumb, 0f);
        if (metrics.Travel <= 0f)
        {
            return 0;
        }

        float ratio = Math.Clamp((clickY - (metrics.ThumbSize * 0.5f)) / metrics.Travel, 0f, 1f);
        return PointerScrollModel.Clamp((int)MathF.Round(ratio * max), max);
    }
}

/// <summary>Вид распознанного жеста указателя (тач/перо).</summary>
public enum PointerGestureKind
{
    /// <summary>Жест не распознан (служебное значение).</summary>
    None,

    /// <summary>Короткий тап без заметного смещения (аналог ЛКМ).</summary>
    Tap,

    /// <summary>Долгое удержание пальца на месте (аналог ПКМ/назад).</summary>
    LongPress,

    /// <summary>Палец сдвинулся дальше порога — начало перетаскивания.</summary>
    DragBegin,

    /// <summary>Перетаскивание продолжается; смещение — от предыдущей позиции.</summary>
    Drag,

    /// <summary>Перетаскивание завершено (палец поднят).</summary>
    DragEnd,

    /// <summary>Жест отменён (например, быстрый сдвиг без перетаскивания).</summary>
    Cancel,
}

/// <summary>Одно распознанное событие жеста касания.</summary>
/// <param name="Kind">Вид жеста.</param>
/// <param name="PointerId">Идентификатор пальца (Index у Godot).</param>
/// <param name="X">Координата X в локальных пикселях панели.</param>
/// <param name="Y">Координата Y в локальных пикселях панели.</param>
/// <param name="DeltaX">Смещение по X с предыдущего события (для Drag*/DragEnd).</param>
/// <param name="DeltaY">Смещение по Y с предыдущего события (для Drag*/DragEnd).</param>
/// <param name="TimeMs">Время события в миллисекундах.</param>
public readonly record struct PointerGestureEvent(
    PointerGestureKind Kind,
    int PointerId,
    float X,
    float Y,
    float DeltaX,
    float DeltaY,
    long TimeMs);

/// <summary>Пороги распознавания тач-жестов.</summary>
/// <param name="TapMaxMovePx">Максимальное смещение короткого тапа.</param>
/// <param name="TapMaxDurationMs">Максимальная длительность короткого тапа.</param>
/// <param name="DragThresholdPx">Порог начала перетаскивания.</param>
/// <param name="LongPressMs">Время удержания для долгого тапа.</param>
/// <param name="LongPressMovePx">Максимальное дрожание пальца для долгого тапа.</param>
public readonly record struct TouchGestureConfig(
    float TapMaxMovePx,
    long TapMaxDurationMs,
    float DragThresholdPx,
    long LongPressMs,
    float LongPressMovePx)
{
    /// <summary>Пороги по умолчанию: тап ≤12 px / ≤350 мс, drag ≥10 px, долгий тап 600 мс / ≤14 px.</summary>
    public static TouchGestureConfig Default => new(12f, 350, 10f, 600, 14f);
}

/// <summary>
/// Детерминированная машина жестов одного активного пальца: тап, долгий тап (назад)
/// и перетаскивание. Второй палец игнорируется, пока активен первый; время передаётся
/// снаружи в миллисекундах (без <see cref="DateTime"/>), поэтому модель тестируема без движка.
/// </summary>
public sealed class TouchGestureModel
{
    private readonly TouchGestureConfig _config;
    private int _pointerId = -1;
    private float _startX;
    private float _startY;
    private float _lastX;
    private float _lastY;
    private long _startTimeMs;
    private long _lastTimeMs;
    private bool _dragging;
    private bool _longPressFired;

    /// <summary>Создаёт модель с заданными порогами (по умолчанию — <see cref="TouchGestureConfig.Default"/>).</summary>
    public TouchGestureModel(TouchGestureConfig? config = null)
    {
        _config = config ?? TouchGestureConfig.Default;
    }

    /// <summary>Активен ли сейчас палец.</summary>
    public bool IsActive => _pointerId >= 0;

    /// <summary>Идентификатор активного пальца или -1.</summary>
    public int ActivePointerId => _pointerId;

    /// <summary>Началось ли перетаскивание.</summary>
    public bool IsDragging => _dragging;

    /// <summary>Был ли уже выдан долгий тап для текущего касания.</summary>
    public bool LongPressFired => _longPressFired;

    /// <summary>Начало касания. Второй палец во время активного касания игнорируется.</summary>
    public PointerGestureEvent? Down(int pointerId, float x, float y, long timeMs)
    {
        if (_pointerId >= 0)
        {
            return null;
        }

        if (!float.IsFinite(x) || !float.IsFinite(y))
        {
            return null;
        }

        _pointerId = pointerId;
        _startX = x;
        _startY = y;
        _lastX = x;
        _lastY = y;
        _startTimeMs = timeMs;
        _lastTimeMs = timeMs;
        _dragging = false;
        _longPressFired = false;
        return null;
    }

    /// <summary>Движение активного пальца: переход в Drag после порога или Drag-событие.</summary>
    public PointerGestureEvent? Move(int pointerId, float x, float y, long timeMs)
    {
        if (_pointerId < 0 || pointerId != _pointerId || !float.IsFinite(x) || !float.IsFinite(y))
        {
            return null;
        }

        _lastTimeMs = Math.Max(_lastTimeMs, timeMs);
        float stepX = x - _lastX;
        float stepY = y - _lastY;
        _lastX = x;
        _lastY = y;
        float distance = DistanceFromStart(x, y);
        if (!_dragging)
        {
            if (distance < MathF.Max(0f, _config.DragThresholdPx))
            {
                return null;
            }

            _dragging = true;
            _longPressFired = true;
            return new PointerGestureEvent(
                PointerGestureKind.DragBegin,
                _pointerId,
                x,
                y,
                stepX,
                stepY,
                _lastTimeMs);
        }

        return new PointerGestureEvent(
            PointerGestureKind.Drag,
            _pointerId,
            x,
            y,
            stepX,
            stepY,
            _lastTimeMs);
    }

    /// <summary>
    /// Завершение касания: тап, долгий тап (если <see cref="Poll"/> не успел), DragEnd или отмена.
    /// </summary>
    public PointerGestureEvent? Up(int pointerId, float x, float y, long timeMs)
    {
        if (_pointerId < 0 || pointerId != _pointerId)
        {
            return null;
        }

        int activeId = _pointerId;
        bool wasDragging = _dragging;
        bool longFired = _longPressFired;
        float stepX = float.IsFinite(x) ? x - _lastX : 0f;
        float stepY = float.IsFinite(y) ? y - _lastY : 0f;
        float finalX = float.IsFinite(x) ? x : _lastX;
        float finalY = float.IsFinite(y) ? y : _lastY;
        long duration = Math.Max(0, timeMs - _startTimeMs);
        float distance = DistanceFromStart(finalX, finalY);
        ResetState();

        if (wasDragging)
        {
            return new PointerGestureEvent(
                PointerGestureKind.DragEnd,
                activeId,
                finalX,
                finalY,
                stepX,
                stepY,
                timeMs);
        }

        if (longFired)
        {
            return null;
        }

        if (duration <= Math.Max(0, _config.TapMaxDurationMs)
            && distance <= MathF.Max(0f, _config.TapMaxMovePx))
        {
            return new PointerGestureEvent(PointerGestureKind.Tap, activeId, finalX, finalY, 0f, 0f, timeMs);
        }

        if (duration >= Math.Max(0, _config.LongPressMs)
            && distance <= MathF.Max(0f, _config.LongPressMovePx))
        {
            return new PointerGestureEvent(PointerGestureKind.LongPress, activeId, finalX, finalY, 0f, 0f, timeMs);
        }

        return new PointerGestureEvent(PointerGestureKind.Cancel, activeId, finalX, finalY, 0f, 0f, timeMs);
    }

    /// <summary>
    /// Опрос по времени (вызывать каждый кадр): выдаёт LongPress, если палец удерживается
    /// достаточно долго и не сдвинулся дальше порога.
    /// </summary>
    public PointerGestureEvent? Poll(long nowMs)
    {
        if (_pointerId < 0 || _dragging || _longPressFired)
        {
            return null;
        }

        long duration = Math.Max(0, nowMs - _startTimeMs);
        if (duration < Math.Max(0, _config.LongPressMs))
        {
            return null;
        }

        float distance = DistanceFromStart(_lastX, _lastY);
        if (distance > MathF.Max(0f, _config.LongPressMovePx))
        {
            return null;
        }

        _longPressFired = true;
        _lastTimeMs = nowMs;
        return new PointerGestureEvent(
            PointerGestureKind.LongPress,
            _pointerId,
            _lastX,
            _lastY,
            0f,
            0f,
            nowMs);
    }

    /// <summary>Сбрасывает состояние (потеря фокуса, закрытие панели, отмена жеста).</summary>
    public void Reset() => ResetState();

    private float DistanceFromStart(float x, float y)
    {
        float dx = x - _startX;
        float dy = y - _startY;
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }

    private void ResetState()
    {
        _pointerId = -1;
        _startX = 0f;
        _startY = 0f;
        _lastX = 0f;
        _lastY = 0f;
        _startTimeMs = 0;
        _lastTimeMs = 0;
        _dragging = false;
        _longPressFired = false;
    }
}
