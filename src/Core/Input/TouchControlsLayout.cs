using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Input;

/// <summary>
/// Прямоугольник в координатах тач-оверлея (логические пиксели вьюпорта/канваса) без движка.
/// Левый/верхний край включён, правый/нижний — нет (как у <c>PointerRect</c>).
/// </summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина (неотрицательная).</param>
/// <param name="Height">Высота (неотрицательная).</param>
public readonly record struct TouchRect(float X, float Y, float Width, float Height)
{
    /// <summary>Левый край.</summary>
    public float Left => X;

    /// <summary>Верхний край.</summary>
    public float Top => Y;

    /// <summary>Правый край (не включителен для <see cref="Contains"/>).</summary>
    public float Right => X + Width;

    /// <summary>Нижний край (не включителен для <see cref="Contains"/>).</summary>
    public float Bottom => Y + Height;

    /// <summary>Центр по X.</summary>
    public float CenterX => X + (Width * 0.5f);

    /// <summary>Центр по Y.</summary>
    public float CenterY => Y + (Height * 0.5f);

    /// <summary>Пустой ли прямоугольник (нулевая или отрицательная ширина/высота).</summary>
    public bool IsEmpty => Width <= 0f || Height <= 0f;

    /// <summary>Строит прямоугольник по центру и размеру.</summary>
    /// <param name="centerX">Центр по X.</param>
    /// <param name="centerY">Центр по Y.</param>
    /// <param name="width">Ширина.</param>
    /// <param name="height">Высота.</param>
    /// <returns>Прямоугольник с неотрицательным размером.</returns>
    public static TouchRect FromCenter(float centerX, float centerY, float width, float height)
        => new(
            centerX - (MathF.Max(0f, width) * 0.5f),
            centerY - (MathF.Max(0f, height) * 0.5f),
            MathF.Max(0f, width),
            MathF.Max(0f, height));

    /// <summary>Проверяет попадание точки (правый/нижний край не включительны).</summary>
    /// <param name="pointX">X точки.</param>
    /// <param name="pointY">Y точки.</param>
    /// <returns><see langword="true"/>, если точка внутри непустого прямоугольника.</returns>
    public bool Contains(float pointX, float pointY)
        => !IsEmpty && pointX >= X && pointX < Right && pointY >= Y && pointY < Bottom;

    /// <summary>Пересекаются ли прямоугольники с ненулевой площадью.</summary>
    /// <param name="other">Второй прямоугольник.</param>
    /// <returns><see langword="true"/>, если площади пересекаются.</returns>
    public bool Intersects(TouchRect other)
        => !IsEmpty && !other.IsEmpty
            && X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;

    /// <summary>Расширяет прямоугольник на отступы со всех сторон (не уходя в отрицательный размер).</summary>
    /// <param name="horizontal">Горизонтальный отступ.</param>
    /// <param name="vertical">Вертикальный отступ.</param>
    /// <returns>Расширенный прямоугольник.</returns>
    public TouchRect Inflate(float horizontal, float vertical)
    {
        float safeHorizontal = MathF.Max(0f, horizontal);
        float safeVertical = MathF.Max(0f, vertical);
        return new TouchRect(
            X - safeHorizontal,
            Y - safeVertical,
            MathF.Max(0f, Width + (safeHorizontal * 2f)),
            MathF.Max(0f, Height + (safeVertical * 2f)));
    }

    /// <summary>Сжимает прямоугольник на отступы со всех сторон.</summary>
    /// <param name="horizontal">Горизонтальный отступ.</param>
    /// <param name="vertical">Вертикальный отступ.</param>
    /// <returns>Вложенный прямоугольник (размер не меньше нуля).</returns>
    public TouchRect Inset(float horizontal, float vertical)
        => new(
            X + horizontal,
            Y + vertical,
            MathF.Max(0f, Width - (horizontal * 2f)),
            MathF.Max(0f, Height - (vertical * 2f)));

    /// <summary>Сдвигает и при необходимости уменьшает прямоугольник так, чтобы он лежал в границах.</summary>
    /// <param name="bounds">Границы (например, безопасная зона).</param>
    /// <returns>Прямоугольник внутри <paramref name="bounds"/>.</returns>
    public TouchRect ClampTo(TouchRect bounds)
    {
        if (bounds.IsEmpty)
        {
            return new TouchRect(bounds.X, bounds.Y, 0f, 0f);
        }

        float width = MathF.Min(MathF.Max(0f, Width), bounds.Width);
        float height = MathF.Min(MathF.Max(0f, Height), bounds.Height);
        float x = Math.Clamp(X, bounds.Left, bounds.Right - width);
        float y = Math.Clamp(Y, bounds.Top, bounds.Bottom - height);
        return new TouchRect(x, y, width, height);
    }
}

/// <summary>
/// Отступы безопасной зоны (вырез/скругления/жестовая полоса) в координатах тач-оверлея.
/// </summary>
/// <param name="Left">Отступ слева.</param>
/// <param name="Top">Отступ сверху.</param>
/// <param name="Right">Отступ справа.</param>
/// <param name="Bottom">Отступ снизу.</param>
public readonly record struct TouchInsets(float Left, float Top, float Right, float Bottom)
{
    /// <summary>Нулевые отступы (безопасная зона совпадает с кадром).</summary>
    public static TouchInsets Zero => new(0f, 0f, 0f, 0f);

    /// <summary>Вырезает безопасную зону из кадра; NaN/∞ и отрицательные отступы считаются нулём.</summary>
    /// <param name="frame">Полный кадр (обычно 0..ширина/высота).</param>
    /// <returns>Безопасная зона внутри кадра (возможно пустая).</returns>
    public TouchRect Deflate(TouchRect frame)
    {
        float left = Sanitize(Left);
        float top = Sanitize(Top);
        float right = Sanitize(Right);
        float bottom = Sanitize(Bottom);

        float width = MathF.Max(0f, frame.Width - left - right);
        float height = MathF.Max(0f, frame.Height - top - bottom);
        return new TouchRect(frame.X + left, frame.Y + top, width, height);
    }

    private static float Sanitize(float value)
        => float.IsFinite(value) ? MathF.Max(0f, value) : 0f;
}

/// <summary>Режим экрана, для которого строится тач-раскладка (стики и семантика кнопок).</summary>
public enum TouchControlsMode
{
    /// <summary>Полёт: левый стик — тангаж/рыскание, правый — тяга/крен.</summary>
    Flight,

    /// <summary>Поверхность планеты: левый стик — ходьба, правый — обзор.</summary>
    Surface,

    /// <summary>Хаб станции: левый стик — ходьба, правый — обзор.</summary>
    Hub,
}

/// <summary>Ориентация экрана, влияющая на расположение кнопок (портрет/ландшафт).</summary>
public enum TouchOrientation
{
    /// <summary>Ландшафт (ширина больше высоты): кластер кнопок вокруг правого стика.</summary>
    Landscape,

    /// <summary>Портрет (высота больше ширины): кнопки — вертикальной колонкой над правым стиком.</summary>
    Portrait,
}

/// <summary>Вид тач-элемента.</summary>
public enum TouchWidgetKind
{
    /// <summary>Виртуальный стик (круг): центр, радиус и нуб.</summary>
    Stick,

    /// <summary>Кнопка действия (прямоугольник).</summary>
    Button,
}

/// <summary>Идентификаторы элементов тач-оверлея (стабильные для тестов и ввода).</summary>
public enum TouchWidgetId
{
    /// <summary>Основной стик (в полёте — тангаж/рыскание, в ходьбе — движение).</summary>
    StickPrimary,

    /// <summary>Второй стик (в полёте — тяга/крен, в ходьбе — обзор).</summary>
    StickSecondary,

    /// <summary>Кнопка взаимодействия (E).</summary>
    ButtonInteract,

    /// <summary>Кнопка «назад»/Esc.</summary>
    ButtonBack,

    /// <summary>Кнопка подтверждения (Enter/OK).</summary>
    ButtonConfirm,

    /// <summary>Кнопка карты.</summary>
    ButtonMap,

    /// <summary>Кнопка паузы.</summary>
    ButtonPause,
}

/// <summary>Один элемент раскладки: идентификатор, вид и прямоугольник в координатах оверлея.</summary>
/// <param name="Id">Идентификатор элемента.</param>
/// <param name="Kind">Вид (стик/кнопка).</param>
/// <param name="Rect">Прямоугольник (для стика — описанный вокруг круга).</param>
/// <param name="Radius">Радиус стика в координатах оверлея (0 для кнопки).</param>
public readonly record struct TouchWidget(TouchWidgetId Id, TouchWidgetKind Kind, TouchRect Rect, float Radius)
{
    /// <summary>Является ли элемент стиком.</summary>
    public bool IsStick => Kind == TouchWidgetKind.Stick;

    /// <summary>Центр по X.</summary>
    public float CenterX => Rect.CenterX;

    /// <summary>Центр по Y.</summary>
    public float CenterY => Rect.CenterY;

    /// <summary>
    /// Попадает ли точка в элемент с учётом допуска для пальца: для стика — круг радиуса
    /// <see cref="Radius"/> + <paramref name="slop"/>, для кнопки — прямоугольник с расширением.
    /// </summary>
    /// <param name="pointX">X точки.</param>
    /// <param name="pointY">Y точки.</param>
    /// <param name="slop">Допуск/расширение хит-зоны в координатах оверлея.</param>
    /// <returns><see langword="true"/>, если точка попадает в элемент.</returns>
    public bool ContainsPoint(float pointX, float pointY, float slop)
    {
        float extra = MathF.Max(0f, slop);
        if (!IsStick)
        {
            return Rect.Inflate(extra, extra).Contains(pointX, pointY);
        }

        float dx = pointX - CenterX;
        float dy = pointY - CenterY;
        float limit = MathF.Max(0f, Radius) + extra;
        return (dx * dx) + (dy * dy) <= limit * limit;
    }
}

/// <summary>Готовая раскладка тач-оверлея: безопасная зона, элементы и хит-тест.</summary>
public sealed class TouchControlsFrame
{
    private readonly TouchWidget[] _widgets;

    /// <summary>Создаёт раскладку (обычно через <see cref="TouchControlsLayout.Build"/>).</summary>
    /// <param name="mode">Режим экрана.</param>
    /// <param name="orientation">Ориентация экрана.</param>
    /// <param name="frameRect">Полный кадр оверлея.</param>
    /// <param name="usableRect">Безопасная зона, в которой размещены элементы.</param>
    /// <param name="widgets">Элементы в порядке отрисовки (последний — сверху).</param>
    /// <param name="hitSlop">Допуск хит-зоны кнопок/стиков для пальца.</param>
    public TouchControlsFrame(
        TouchControlsMode mode,
        TouchOrientation orientation,
        TouchRect frameRect,
        TouchRect usableRect,
        IReadOnlyList<TouchWidget> widgets,
        float hitSlop)
    {
        ArgumentNullException.ThrowIfNull(widgets);
        Mode = mode;
        Orientation = orientation;
        FrameRect = frameRect;
        UsableRect = usableRect;
        HitSlop = MathF.Max(0f, hitSlop);
        _widgets = new TouchWidget[widgets.Count];
        for (int i = 0; i < widgets.Count; i++)
        {
            _widgets[i] = widgets[i];
        }
    }

    /// <summary>Режим экрана, под который построена раскладка.</summary>
    public TouchControlsMode Mode { get; }

    /// <summary>Ориентация экрана.</summary>
    public TouchOrientation Orientation { get; }

    /// <summary>Полный кадр оверлея в координатах канваса.</summary>
    public TouchRect FrameRect { get; }

    /// <summary>Безопасная зона (кадр минус отступы и поля).</summary>
    public TouchRect UsableRect { get; }

    /// <summary>Элементы в порядке отрисовки: стики, затем кнопки.</summary>
    public IReadOnlyList<TouchWidget> Widgets => _widgets;

    /// <summary>Допуск хит-зоны для пальца (уже с учётом масштаба настроек).</summary>
    public float HitSlop { get; }

    /// <summary>Пустая ли раскладка (слишком маленький/вырожденный кадр).</summary>
    public bool IsEmpty => _widgets.Length == 0;

    /// <summary>Пытается получить элемент по идентификатору.</summary>
    /// <param name="id">Идентификатор элемента.</param>
    /// <param name="widget">Найденный элемент.</param>
    /// <returns><see langword="true"/>, если элемент есть в раскладке.</returns>
    public bool TryGetWidget(TouchWidgetId id, out TouchWidget widget)
    {
        for (int i = 0; i < _widgets.Length; i++)
        {
            if (_widgets[i].Id == id)
            {
                widget = _widgets[i];
                return true;
            }
        }

        widget = default;
        return false;
    }

    /// <summary>
    /// Хит-тест точки: проверяет элементы сверху вниз (последний отрисованный приоритетнее)
    /// с допуском <see cref="HitSlop"/>.
    /// </summary>
    /// <param name="pointX">X точки в координатах оверлея.</param>
    /// <param name="pointY">Y точки в координатах оверлея.</param>
    /// <returns>Идентификатор элемента или <see langword="null"/>, если попадания нет.</returns>
    public TouchWidgetId? HitTest(float pointX, float pointY)
    {
        for (int i = _widgets.Length - 1; i >= 0; i--)
        {
            if (_widgets[i].ContainsPoint(pointX, pointY, HitSlop))
            {
                return _widgets[i].Id;
            }
        }

        return null;
    }
}

/// <summary>
/// Настройки тач-оверлея (масштаб, прозрачность, мёртвая зона, чувствительность, кривая,
/// левая рука, видимость кнопок). Сериализуются вложенной секцией <c>touchControls</c>
/// в <c>settings.json</c>; отсутствующая секция даёт значения по умолчанию.
/// </summary>
/// <remarks>
/// Чистая модель без движка и без времени/случайности: <see cref="ToJson"/> и
/// <see cref="TryFromJson"/> детерминированы, значения клампятся в <see cref="Normalize"/>.
/// </remarks>
public sealed class TouchControlsSettings
{
    /// <summary>Версия схемы настроек тач-оверлея (1 — текущая).</summary>
    public const int CurrentVersion = 1;

    /// <summary>Минимальный масштаб элементов.</summary>
    public const float MinScale = 0.6f;

    /// <summary>Максимальный масштаб элементов.</summary>
    public const float MaxScale = 1.6f;

    /// <summary>Масштаб по умолчанию.</summary>
    public const float DefaultScale = 1.0f;

    /// <summary>Минимальная непрозрачность оверлея.</summary>
    public const float MinOpacity = 0.25f;

    /// <summary>Максимальная непрозрачность оверлея.</summary>
    public const float MaxOpacity = 1.0f;

    /// <summary>Непрозрачность по умолчанию.</summary>
    public const float DefaultOpacity = 0.75f;

    /// <summary>Минимальная мёртвая зона стика.</summary>
    public const float MinDeadzone = 0.0f;

    /// <summary>Максимальная мёртвая зона стика.</summary>
    public const float MaxDeadzone = 0.35f;

    /// <summary>Мёртвая зона по умолчанию.</summary>
    public const float DefaultDeadzone = 0.12f;

    /// <summary>Минимальная чувствительность стика.</summary>
    public const float MinSensitivity = 0.5f;

    /// <summary>Максимальная чувствительность стика.</summary>
    public const float MaxSensitivity = 2.0f;

    /// <summary>Чувствительность по умолчанию.</summary>
    public const float DefaultSensitivity = 1.0f;

    /// <summary>Минимальная экспонента кривой стика.</summary>
    public const float MinExponent = 1.0f;

    /// <summary>Максимальная экспонента кривой стика.</summary>
    public const float MaxExponent = 3.0f;

    /// <summary>Экспонента кривой по умолчанию.</summary>
    public const float DefaultExponent = 1.3f;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы.</summary>
    public int Version { get; set; } = CurrentVersion;

    /// <summary>Показывать ли тач-оверлей (на ПК по умолчанию выключен).</summary>
    public bool Enabled { get; set; }

    /// <summary>Масштаб стиков/кнопок (0.6..1.6).</summary>
    public float Scale { get; set; } = DefaultScale;

    /// <summary>Непрозрачность оверлея (0.25..1.0).</summary>
    public float Opacity { get; set; } = DefaultOpacity;

    /// <summary>Мёртвая зона стика (0..0.35 от радиуса).</summary>
    public float Deadzone { get; set; } = DefaultDeadzone;

    /// <summary>Чувствительность стика (0.5..2.0).</summary>
    public float Sensitivity { get; set; } = DefaultSensitivity;

    /// <summary>Экспонента кривой стика (1.0..3.0).</summary>
    public float Exponent { get; set; } = DefaultExponent;

    /// <summary>Левша: раскладка зеркалится по горизонтали (стики и кнопки меняются местами).</summary>
    public bool LeftHanded { get; set; }

    /// <summary>Рисовать ли кнопки действий (только стики — для полёта на маленьком экране).</summary>
    public bool ShowActionButtons { get; set; } = true;

    /// <summary>Возвращает глубокую копию настроек.</summary>
    /// <returns>Новый экземпляр с теми же значениями.</returns>
    public TouchControlsSettings Clone() => new()
    {
        Version = Version,
        Enabled = Enabled,
        Scale = Scale,
        Opacity = Opacity,
        Deadzone = Deadzone,
        Sensitivity = Sensitivity,
        Exponent = Exponent,
        LeftHanded = LeftHanded,
        ShowActionButtons = ShowActionButtons,
    };

    /// <summary>Сбрасывает настройки к значениям по умолчанию.</summary>
    public void ResetToDefaults()
    {
        Version = CurrentVersion;
        Enabled = false;
        Scale = DefaultScale;
        Opacity = DefaultOpacity;
        Deadzone = DefaultDeadzone;
        Sensitivity = DefaultSensitivity;
        Exponent = DefaultExponent;
        LeftHanded = false;
        ShowActionButtons = true;
    }

    /// <summary>Клампит значения в допустимые диапазоны; NaN/∞ заменяются значениями по умолчанию.</summary>
    public void Normalize()
    {
        if (Version < 1)
        {
            Version = CurrentVersion;
        }

        Scale = Sanitize(Scale, DefaultScale, MinScale, MaxScale);
        Opacity = Sanitize(Opacity, DefaultOpacity, MinOpacity, MaxOpacity);
        Deadzone = Sanitize(Deadzone, DefaultDeadzone, MinDeadzone, MaxDeadzone);
        Sensitivity = Sanitize(Sensitivity, DefaultSensitivity, MinSensitivity, MaxSensitivity);
        Exponent = Sanitize(Exponent, DefaultExponent, MinExponent, MaxExponent);
    }

    /// <summary>Сериализует настройки в отформатированный JSON (camelCase, инвариантная культура).</summary>
    /// <returns>JSON-текст.</returns>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>Разбирает JSON настроек тач-оверлея; при ошибке возвращает настройки по умолчанию.</summary>
    /// <param name="json">JSON-текст (например, значение секции <c>touchControls</c>).</param>
    /// <param name="settings">Результат (нормализованный) либо новые настройки по умолчанию при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран.</returns>
    public static bool TryFromJson(string? json, out TouchControlsSettings settings)
    {
        settings = new TouchControlsSettings();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            TouchControlsSettings? parsed = JsonSerializer.Deserialize<TouchControlsSettings>(json, JsonOptions);
            if (parsed is null)
            {
                return false;
            }

            parsed.Normalize();
            settings = parsed;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    private static float Sanitize(float value, float fallback, float min, float max)
        => float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

/// <summary>Нормализованный вектор стика в экранных осях (X вправо, Y вниз), |v| ≤ 1.</summary>
/// <param name="X">Горизонтальная составляющая.</param>
/// <param name="Y">Вертикальная составляющая (вниз положительная, как у экранных координат).</param>
public readonly record struct TouchStickVector(float X, float Y)
{
    /// <summary>Нулевой вектор (стик в покое/в мёртвой зоне).</summary>
    public static TouchStickVector Zero => new(0f, 0f);

    /// <summary>Длина вектора (0..1).</summary>
    public float Magnitude => MathF.Sqrt((X * X) + (Y * Y));

    /// <summary>Стик в покое (обе оси нулевые).</summary>
    public bool IsIdle => X == 0f && Y == 0f;
}

/// <summary>Чистая математика виртуального стика: мёртвая зона, кламп по радиусу и кривая.</summary>
public static class TouchStickMath
{
    /// <summary>
    /// Переводит смещение пальца от центра стика в нормализованный вектор.
    /// Внутри мёртвой зоны — ноль; на радиусе и дальше — единица (с учётом кривой).
    /// </summary>
    /// <param name="dx">Смещение пальца по X от центра стика.</param>
    /// <param name="dy">Смещение пальца по Y от центра стика.</param>
    /// <param name="radius">Радиус стика (&gt; 0).</param>
    /// <param name="deadzone">Мёртвая зона 0..0.35 от радиуса.</param>
    /// <param name="sensitivity">Множитель чувствительности 0.5..2.0.</param>
    /// <param name="exponent">Экспонента кривой 1.0..3.0 (1 — линейно).</param>
    /// <returns>
    /// Нормализованный вектор; нечисловые/вырожденные входы дают <see cref="TouchStickVector.Zero"/>.
    /// </returns>
    public static TouchStickVector Evaluate(
        float dx,
        float dy,
        float radius,
        float deadzone,
        float sensitivity,
        float exponent)
    {
        if (!float.IsFinite(dx) || !float.IsFinite(dy) || !float.IsFinite(radius) || radius <= 0f)
        {
            return TouchStickVector.Zero;
        }

        float zoned = float.IsFinite(deadzone) ? Math.Clamp(deadzone, 0f, 0.9f) : 0f;
        float gain = float.IsFinite(sensitivity) ? Math.Clamp(sensitivity, 0.05f, 4f) : 1f;
        float curve = float.IsFinite(exponent) ? Math.Clamp(exponent, 1f, 4f) : 1f;

        float distance = MathF.Sqrt((dx * dx) + (dy * dy));
        if (distance <= 0f)
        {
            return TouchStickVector.Zero;
        }

        float ratio = MathF.Min(distance / radius, 1f);
        if (ratio <= zoned)
        {
            return TouchStickVector.Zero;
        }

        // После мёртвой зоны шкала растягивается на [0;1], иначе маленькие движения «прыгают».
        float shaped = (ratio - zoned) / (1f - zoned);
        shaped = MathF.Pow(shaped, curve) * gain;
        float magnitude = Math.Clamp(shaped, 0f, 1f);
        float unitX = dx / distance;
        float unitY = dy / distance;
        return new TouchStickVector(unitX * magnitude, unitY * magnitude);
    }
}

/// <summary>Статические правила раскладки тач-оверлея: безопасная зона, ориентация и позиции элементов.</summary>
/// <remarks>
/// Раскладка строится в координатах канваса (пиксели вьюпорта), поэтому одинаково работает
/// на 640×480, вытянутых телефонах и планшетах: стики прижаты к нижним углам безопасной зоны,
/// кнопки — кластером вокруг правого стика (ландшафт) или колонкой над ним (портрет).
/// </remarks>
public static class TouchControlsLayout
{
    /// <summary>Базовый радиус стика при масштабе 1.0.</summary>
    public const float BaseStickRadius = 46f;

    /// <summary>Минимальный радиус стика после клампа по короткой стороне.</summary>
    public const float MinStickRadius = 24f;

    /// <summary>Максимальная доля короткой стороны безопасной зоны под радиус стика.</summary>
    public const float MaxStickShare = 0.2f;

    /// <summary>Базовый размер большой кнопки (взаимодействие/назад) при масштабе 1.0.</summary>
    public const float BaseLargeButtonWidth = 54f;

    /// <summary>Базовая высота большой кнопки при масштабе 1.0.</summary>
    public const float BaseLargeButtonHeight = 30f;

    /// <summary>Базовый размер малой кнопки (подтверждение/карта/пауза) при масштабе 1.0.</summary>
    public const float BaseSmallButtonWidth = 40f;

    /// <summary>Базовая высота малой кнопки при масштабе 1.0.</summary>
    public const float BaseSmallButtonHeight = 24f;

    /// <summary>Базовый зазор между элементами при масштабе 1.0.</summary>
    public const float BaseGap = 6f;

    /// <summary>Базовый допуск хит-зоны для пальца при масштабе 1.0.</summary>
    public const float BaseHitSlop = 4f;

    /// <summary>Поле от края безопасной зоны при масштабе 1.0.</summary>
    public const float BaseEdgeInset = 8f;

    /// <summary>Минимальный размер безопасной зоны, при котором раскладка вообще строится.</summary>
    public const float MinUsableSize = 64f;

    /// <summary>Определяет ориентацию по размеру кадра (квадрат считается ландшафтом).</summary>
    /// <param name="frameWidth">Ширина кадра.</param>
    /// <param name="frameHeight">Высота кадра.</param>
    /// <returns>Ориентация раскладки.</returns>
    public static TouchOrientation DetectOrientation(float frameWidth, float frameHeight)
        => frameHeight > frameWidth ? TouchOrientation.Portrait : TouchOrientation.Landscape;

    /// <summary>
    /// Переводит отступы безопасной зоны из физических пикселей экрана в координаты кадра
    /// (канваса), масштабируя каждую сторону пропорционально.
    /// </summary>
    /// <param name="safeLeftPx">Отступ слева в пикселях экрана.</param>
    /// <param name="safeTopPx">Отступ сверху в пикселях экрана.</param>
    /// <param name="safeRightPx">Отступ справа в пикселях экрана.</param>
    /// <param name="safeBottomPx">Отступ снизу в пикселях экрана.</param>
    /// <param name="screenWidthPx">Ширина экрана в пикселях.</param>
    /// <param name="screenHeightPx">Высота экрана в пикселях.</param>
    /// <param name="frameWidth">Ширина кадра в координатах канваса.</param>
    /// <param name="frameHeight">Высота кадра в координатах канваса.</param>
    /// <returns>Отступы в координатах кадра; вырожденные входы дают <see cref="TouchInsets.Zero"/>.</returns>
    public static TouchInsets ConvertSafeInsets(
        float safeLeftPx,
        float safeTopPx,
        float safeRightPx,
        float safeBottomPx,
        float screenWidthPx,
        float screenHeightPx,
        float frameWidth,
        float frameHeight)
    {
        if (!(screenWidthPx > 0f) || !(screenHeightPx > 0f)
            || !float.IsFinite(screenWidthPx) || !float.IsFinite(screenHeightPx)
            || !(frameWidth > 0f) || !(frameHeight > 0f))
        {
            return TouchInsets.Zero;
        }

        float scaleX = frameWidth / screenWidthPx;
        float scaleY = frameHeight / screenHeightPx;
        return new TouchInsets(
            Positive(safeLeftPx) * scaleX,
            Positive(safeTopPx) * scaleY,
            Positive(safeRightPx) * scaleX,
            Positive(safeBottomPx) * scaleY);
    }

    /// <summary>Строит раскладку для режима, настроек и размера кадра.</summary>
    /// <param name="mode">Режим экрана (полёт/поверхность/хаб).</param>
    /// <param name="settings">Настройки (не изменяются; значения клампятся в копии).</param>
    /// <param name="frameWidth">Ширина кадра в координатах канваса.</param>
    /// <param name="frameHeight">Высота кадра в координатах канваса.</param>
    /// <param name="safeInsets">Отступы безопасной зоны в координатах кадра.</param>
    /// <returns>Раскладка; при вырожденном кадре — пустая (без элементов).</returns>
    public static TouchControlsFrame Build(
        TouchControlsMode mode,
        TouchControlsSettings? settings,
        float frameWidth,
        float frameHeight,
        TouchInsets safeInsets = default)
    {
        TouchControlsSettings config = (settings ?? new TouchControlsSettings()).Clone();
        config.Normalize();

        TouchOrientation orientation = DetectOrientation(frameWidth, frameHeight);
        var frameRect = new TouchRect(0f, 0f, NonNegative(frameWidth), NonNegative(frameHeight));
        TouchRect safe = safeInsets.Deflate(frameRect);
        TouchRect usable = safe.Inset(BaseEdgeInset, BaseEdgeInset);
        if (usable.Width < MinUsableSize || usable.Height < MinUsableSize)
        {
            return new TouchControlsFrame(
                mode,
                orientation,
                frameRect,
                usable,
                Array.Empty<TouchWidget>(),
                0f);
        }

        float scale = config.Scale;
        float shortSide = MathF.Min(usable.Width, usable.Height);
        float radius = Math.Clamp(
            BaseStickRadius * scale,
            MinStickRadius,
            MathF.Max(MinStickRadius, shortSide * MaxStickShare));
        float gap = MathF.Max(2f, BaseGap * scale);
        float hitSlop = MathF.Max(2f, BaseHitSlop * scale);
        float largeWidth = BaseLargeButtonWidth * scale;
        float largeHeight = BaseLargeButtonHeight * scale;
        float smallWidth = BaseSmallButtonWidth * scale;
        float smallHeight = BaseSmallButtonHeight * scale;

        float leftCenterX = usable.Left + radius;
        float rightCenterX = usable.Right - radius;
        float stickCenterY = usable.Bottom - radius;
        float stickTop = stickCenterY - radius;

        TouchRect leftStick = TouchRect.FromCenter(leftCenterX, stickCenterY, radius * 2f, radius * 2f);
        TouchRect rightStick = TouchRect.FromCenter(rightCenterX, stickCenterY, radius * 2f, radius * 2f);

        float largeCenterY = stickTop - gap - (largeHeight * 0.5f);
        TouchRect interact;
        TouchRect back;
        TouchRect confirm;
        TouchRect map;
        TouchRect pause;

        if (orientation == TouchOrientation.Portrait)
        {
            // Портрет: правая колонка кнопок над стиком, «назад» — над левым стиком.
            interact = TouchRect.FromCenter(rightCenterX, largeCenterY, largeWidth, largeHeight);
            back = TouchRect.FromCenter(leftCenterX, stickTop - gap - (smallHeight * 0.5f), smallWidth, smallHeight);
            confirm = TouchRect.FromCenter(
                rightCenterX,
                interact.Top - gap - (smallHeight * 0.5f),
                smallWidth,
                smallHeight);
            map = TouchRect.FromCenter(
                rightCenterX,
                confirm.Top - gap - (smallHeight * 0.5f),
                smallWidth,
                smallHeight);
            pause = TouchRect.FromCenter(
                rightCenterX,
                map.Top - gap - (smallHeight * 0.5f),
                smallWidth,
                smallHeight);
        }
        else
        {
            // Ландшафт: «взаимодействие» над правым стиком, малые кнопки — слева и выше него.
            interact = TouchRect.FromCenter(rightCenterX, largeCenterY, largeWidth, largeHeight);
            back = TouchRect.FromCenter(leftCenterX, largeCenterY, largeWidth, largeHeight);
            confirm = TouchRect.FromCenter(
                interact.Left - gap - (smallWidth * 0.5f),
                interact.CenterY,
                smallWidth,
                smallHeight);
            map = TouchRect.FromCenter(
                interact.CenterX,
                interact.Top - gap - (smallHeight * 0.5f),
                smallWidth,
                smallHeight);
            pause = TouchRect.FromCenter(
                interact.CenterX,
                map.Top - gap - (smallHeight * 0.5f),
                smallWidth,
                smallHeight);
        }

        interact = interact.ClampTo(usable);
        back = back.ClampTo(usable);
        confirm = confirm.ClampTo(usable);
        map = map.ClampTo(usable);
        pause = pause.ClampTo(usable);

        TouchRect primaryRect = leftStick;
        TouchRect secondaryRect = rightStick;

        if (config.LeftHanded)
        {
            primaryRect = Mirror(primaryRect, usable);
            secondaryRect = Mirror(secondaryRect, usable);
            interact = Mirror(interact, usable);
            back = Mirror(back, usable);
            confirm = Mirror(confirm, usable);
            map = Mirror(map, usable);
            pause = Mirror(pause, usable);
        }

        var widgets = new List<TouchWidget>(7)
        {
            new(TouchWidgetId.StickPrimary, TouchWidgetKind.Stick, primaryRect, radius),
            new(TouchWidgetId.StickSecondary, TouchWidgetKind.Stick, secondaryRect, radius),
        };

        if (config.ShowActionButtons)
        {
            widgets.Add(new TouchWidget(TouchWidgetId.ButtonBack, TouchWidgetKind.Button, back, 0f));
            widgets.Add(new TouchWidget(TouchWidgetId.ButtonInteract, TouchWidgetKind.Button, interact, 0f));
            widgets.Add(new TouchWidget(TouchWidgetId.ButtonConfirm, TouchWidgetKind.Button, confirm, 0f));
            widgets.Add(new TouchWidget(TouchWidgetId.ButtonMap, TouchWidgetKind.Button, map, 0f));
            widgets.Add(new TouchWidget(TouchWidgetId.ButtonPause, TouchWidgetKind.Button, pause, 0f));
        }

        return new TouchControlsFrame(mode, orientation, frameRect, usable, widgets, hitSlop);
    }

    private static TouchRect Mirror(TouchRect rect, TouchRect bounds)
        => new(bounds.Left + bounds.Right - rect.Right, rect.Y, rect.Width, rect.Height);

    private static float NonNegative(float value)
        => float.IsFinite(value) ? MathF.Max(0f, value) : 0f;

    private static float Positive(float value)
        => float.IsFinite(value) ? MathF.Max(0f, value) : 0f;
}

/// <summary>Фаза касания в тач-оверлее (мультитач: каждый палец ведёт свой элемент).</summary>
public enum TouchPointerPhase
{
    /// <summary>Палец коснулся элемента.</summary>
    Down,

    /// <summary>Палец движется внутри своего элемента.</summary>
    Move,

    /// <summary>Палец отпущен.</summary>
    Up,

    /// <summary>Состояние сброшено принудительно (потеря фокуса/смена раскладки).</summary>
    Cancel,
}

/// <summary>Одно событие мультитач-трекера: какой палец, какой элемент и вектор стика.</summary>
/// <param name="PointerId">Идентификатор пальца (Index касания в движке).</param>
/// <param name="Widget">Элемент, которому принадлежит палец.</param>
/// <param name="Phase">Фаза касания.</param>
/// <param name="X">Последняя X пальца в координатах оверлея.</param>
/// <param name="Y">Последняя Y пальца в координатах оверлея.</param>
/// <param name="StickX">Горизонтальная составляющая стика (0 для кнопок).</param>
/// <param name="StickY">Вертикальная составляющая стика (0 для кнопок).</param>
public readonly record struct TouchPointerUpdate(
    int PointerId,
    TouchWidgetId Widget,
    TouchPointerPhase Phase,
    float X,
    float Y,
    float StickX,
    float StickY)
{
    /// <summary>Вектор стика события (для кнопок — <see cref="TouchStickVector.Zero"/>).</summary>
    public TouchStickVector Stick => new(StickX, StickY);
}

/// <summary>
/// Детерминированный мультитач-трекер виртуальных стиков и кнопок: каждый палец захватывает
/// один элемент, второй палец на занятый элемент игнорируется, пальцы не «перескакивают»
/// между элементами до отпускания. Без времени и случайности — тестируется без движка.
/// </summary>
public sealed class TouchControlsPointerTracker
{
    /// <summary>Максимум одновременно отслеживаемых пальцев.</summary>
    public const int MaxPointers = 10;

    private struct Binding
    {
        public int PointerId;
        public TouchWidgetId Widget;
        public float CenterX;
        public float CenterY;
        public float Radius;
        public float LastX;
        public float LastY;
    }

    private readonly List<Binding> _bindings = new(MaxPointers);
    private TouchControlsSettings _settings;

    /// <summary>Создаёт трекер с настройками стика (копия; значения клампятся).</summary>
    /// <param name="settings">Настройки тач-оверлея; <see langword="null"/> — значения по умолчанию.</param>
    public TouchControlsPointerTracker(TouchControlsSettings? settings = null)
    {
        _settings = (settings ?? new TouchControlsSettings()).Clone();
        _settings.Normalize();
    }

    /// <summary>Сколько пальцев сейчас удерживают элементы.</summary>
    public int ActiveCount => _bindings.Count;

    /// <summary>Настройки стика, применяемые к новым событиям.</summary>
    public TouchControlsSettings Settings
    {
        get => _settings;
        set
        {
            _settings = (value ?? new TouchControlsSettings()).Clone();
            _settings.Normalize();
        }
    }

    /// <summary>Проверяет, удерживается ли элемент каким-либо пальцем.</summary>
    /// <param name="widget">Идентификатор элемента.</param>
    /// <returns><see langword="true"/>, если элемент занят.</returns>
    public bool IsHeld(TouchWidgetId widget) => IndexOfWidget(widget) >= 0;

    /// <summary>Пытается получить палец, удерживающий элемент.</summary>
    /// <param name="widget">Идентификатор элемента.</param>
    /// <param name="pointerId">Идентификатор пальца.</param>
    /// <returns><see langword="true"/>, если элемент занят.</returns>
    public bool TryGetPointer(TouchWidgetId widget, out int pointerId)
    {
        int index = IndexOfWidget(widget);
        pointerId = index >= 0 ? _bindings[index].PointerId : -1;
        return index >= 0;
    }

    /// <summary>
    /// Начало касания: захватывает элемент под точкой, если он свободен. Повторное касание
    /// тем же пальцем или касание занятого элемента игнорируется.
    /// </summary>
    /// <param name="frame">Текущая раскладка.</param>
    /// <param name="pointerId">Идентификатор пальца.</param>
    /// <param name="x">X касания в координатах оверлея.</param>
    /// <param name="y">Y касания в координатах оверлея.</param>
    /// <returns>
    /// Событие <see cref="TouchPointerPhase.Down"/> или <see langword="null"/>, если элемент не захвачен.
    /// </returns>
    public TouchPointerUpdate? Down(TouchControlsFrame frame, int pointerId, float x, float y)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (pointerId < 0 || _bindings.Count >= MaxPointers || IndexOfPointer(pointerId) >= 0
            || !float.IsFinite(x) || !float.IsFinite(y))
        {
            return null;
        }

        TouchWidgetId? hit = frame.HitTest(x, y);
        if (hit is null || IsHeld(hit.Value))
        {
            return null;
        }

        if (!frame.TryGetWidget(hit.Value, out TouchWidget widget))
        {
            return null;
        }

        _bindings.Add(new Binding
        {
            PointerId = pointerId,
            Widget = widget.Id,
            CenterX = widget.CenterX,
            CenterY = widget.CenterY,
            Radius = widget.Radius,
            LastX = x,
            LastY = y,
        });

        return MakeUpdate(pointerId, widget.Id, TouchPointerPhase.Down, x, y);
    }

    /// <summary>
    /// Движение пальца: обновляет позицию и вектор стика. Возвращает <see langword="null"/>,
    /// если палец не захватил элемент (жест проходит мимо оверлея).
    /// </summary>
    /// <param name="pointerId">Идентификатор пальца.</param>
    /// <param name="x">X пальца в координатах оверлея.</param>
    /// <param name="y">Y пальца в координатах оверлея.</param>
    /// <returns>Событие <see cref="TouchPointerPhase.Move"/> или <see langword="null"/>.</returns>
    public TouchPointerUpdate? Move(int pointerId, float x, float y)
    {
        int index = IndexOfPointer(pointerId);
        if (index < 0 || !float.IsFinite(x) || !float.IsFinite(y))
        {
            return null;
        }

        Binding binding = _bindings[index];
        binding.LastX = x;
        binding.LastY = y;
        _bindings[index] = binding;
        return MakeUpdate(pointerId, binding.Widget, TouchPointerPhase.Move, x, y);
    }

    /// <summary>Отпускание пальца: освобождает элемент, вектор стика обнуляется.</summary>
    /// <param name="pointerId">Идентификатор пальца.</param>
    /// <returns>Событие <see cref="TouchPointerPhase.Up"/> или <see langword="null"/>.</returns>
    public TouchPointerUpdate? Up(int pointerId)
    {
        int index = IndexOfPointer(pointerId);
        if (index < 0)
        {
            return null;
        }

        Binding binding = _bindings[index];
        _bindings.RemoveAt(index);
        return new TouchPointerUpdate(
            pointerId,
            binding.Widget,
            TouchPointerPhase.Up,
            binding.LastX,
            binding.LastY,
            0f,
            0f);
    }

    /// <summary>Сбрасывает все касания (потеря фокуса, смена раскладки, закрытие оверлея).</summary>
    /// <returns>Идентификаторы освобождённых элементов в порядке касаний.</returns>
    public IReadOnlyList<TouchWidgetId> ReleaseAll()
    {
        if (_bindings.Count == 0)
        {
            return Array.Empty<TouchWidgetId>();
        }

        var released = new TouchWidgetId[_bindings.Count];
        for (int i = 0; i < _bindings.Count; i++)
        {
            released[i] = _bindings[i].Widget;
        }

        _bindings.Clear();
        return released;
    }

    /// <summary>Текущий вектор стика по последнему событию (или <see cref="TouchStickVector.Zero"/>).</summary>
    /// <param name="widget">Идентификатор стика.</param>
    /// <returns>Нормализованный вектор стика.</returns>
    public TouchStickVector GetStick(TouchWidgetId widget)
    {
        int index = IndexOfWidget(widget);
        if (index < 0)
        {
            return TouchStickVector.Zero;
        }

        Binding binding = _bindings[index];
        return binding.Radius > 0f
            ? TouchStickMath.Evaluate(
                binding.LastX - binding.CenterX,
                binding.LastY - binding.CenterY,
                binding.Radius,
                _settings.Deadzone,
                _settings.Sensitivity,
                _settings.Exponent)
            : TouchStickVector.Zero;
    }

    private TouchPointerUpdate MakeUpdate(
        int pointerId,
        TouchWidgetId widget,
        TouchPointerPhase phase,
        float x,
        float y)
    {
        int index = IndexOfWidget(widget);
        if (index < 0 || _bindings[index].Radius <= 0f)
        {
            return new TouchPointerUpdate(pointerId, widget, phase, x, y, 0f, 0f);
        }

        Binding binding = _bindings[index];
        TouchStickVector stick = TouchStickMath.Evaluate(
            x - binding.CenterX,
            y - binding.CenterY,
            binding.Radius,
            _settings.Deadzone,
            _settings.Sensitivity,
            _settings.Exponent);
        return new TouchPointerUpdate(pointerId, widget, phase, x, y, stick.X, stick.Y);
    }

    private int IndexOfPointer(int pointerId)
    {
        for (int i = 0; i < _bindings.Count; i++)
        {
            if (_bindings[i].PointerId == pointerId)
            {
                return i;
            }
        }

        return -1;
    }

    private int IndexOfWidget(TouchWidgetId widget)
    {
        for (int i = 0; i < _bindings.Count; i++)
        {
            if (_bindings[i].Widget == widget)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>
/// Подписи и семантика тач-кнопок: короткие надписи для PS1-оверлея и существующие
/// <see cref="InputAction"/> для проброса в общий ввод (без новых действий InputMap).
/// </summary>
public static class TouchControlsLabels
{
    /// <summary>Короткая подпись кнопки для отрисовки на оверлее.</summary>
    /// <param name="widget">Идентификатор элемента.</param>
    /// <returns>Текст подписи (для стиков — пустая строка).</returns>
    public static string Label(TouchWidgetId widget) => widget switch
    {
        TouchWidgetId.ButtonInteract => "E",
        TouchWidgetId.ButtonBack => "НАЗАД",
        TouchWidgetId.ButtonConfirm => "OK",
        TouchWidgetId.ButtonMap => "КАРТА",
        TouchWidgetId.ButtonPause => "ПАУЗА",
        _ => string.Empty,
    };

    /// <summary>Название режима для верхней метки оверлея.</summary>
    /// <param name="mode">Режим экрана.</param>
    /// <returns>Короткое название режима.</returns>
    public static string ModeTitle(TouchControlsMode mode) => mode switch
    {
        TouchControlsMode.Flight => "ПОЛЁТ",
        TouchControlsMode.Surface => "ПОВЕРХНОСТЬ",
        _ => "ХАБ",
    };

    /// <summary>
    /// Действие ввода, которое эмулирует кнопка (существующие действия проекта, без новых
    /// привязок в InputMap). Для стиков возвращается <see cref="InputAction.UiConfirm"/> как
    /// безопасное значение — стики передаются осями, а не действиями.
    /// </summary>
    /// <param name="widget">Идентификатор элемента.</param>
    /// <returns>Действие ввода.</returns>
    public static InputAction Action(TouchWidgetId widget) => widget switch
    {
        TouchWidgetId.ButtonInteract => InputAction.UiInteract,
        TouchWidgetId.ButtonBack => InputAction.UiBack,
        TouchWidgetId.ButtonConfirm => InputAction.UiConfirm,
        TouchWidgetId.ButtonMap => InputAction.MapToggle,
        TouchWidgetId.ButtonPause => InputAction.UiPause,
        _ => InputAction.UiConfirm,
    };

    /// <summary>Является ли элемент кнопкой действия.</summary>
    /// <param name="widget">Идентификатор элемента.</param>
    /// <returns><see langword="true"/> для кнопок.</returns>
    public static bool IsButton(TouchWidgetId widget) => widget switch
    {
        TouchWidgetId.StickPrimary or TouchWidgetId.StickSecondary => false,
        _ => true,
    };
}