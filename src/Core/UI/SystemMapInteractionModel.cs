using System;
using System.Collections.Generic;

namespace DarkSpace.Core.UI;

/// <summary>Вид маркера на карте системы (что именно можно выбрать кликом).</summary>
public enum SystemMapMarkerKind
{
    /// <summary>Планета/тело системы; <see cref="SystemMapMarker.Index"/> — индекс тела.</summary>
    Body,

    /// <summary>Станция на орбите; <see cref="SystemMapMarker.Index"/> не используется (-1).</summary>
    Station,

    /// <summary>Диковинка; <see cref="SystemMapMarker.Index"/> — индекс в списке диковинок.</summary>
    Curiosity,

    /// <summary>Планета-сирота; <see cref="SystemMapMarker.Index"/> — индекс в списке планемо.</summary>
    Planemo,
}

/// <summary>
/// Маркер карты в логических пикселях 640×480: где нарисован, насколько крупный и как называется.
/// </summary>
/// <remarks>
/// Чистая модель без Godot: карта строит маркеры из снимка симуляции, а хит-тест и подписи
/// работают по одному и тому же списку, поэтому «нарисовано» и «кликается» не расходятся.
/// </remarks>
/// <param name="Kind">Вид маркера.</param>
/// <param name="Index">Индекс тела/диковинки или -1 для станции.</param>
/// <param name="X">Координата X в пикселях кадра.</param>
/// <param name="Y">Координата Y в пикселях кадра.</param>
/// <param name="Radius">Радиус отрисованного маркера в пикселях.</param>
/// <param name="Name">Подпись для подсказки наведения.</param>
public readonly record struct SystemMapMarker(
    SystemMapMarkerKind Kind,
    int Index,
    float X,
    float Y,
    float Radius,
    string Name);

/// <summary>Выбор маркера карты системы под указателем (чистая логика, без Godot).</summary>
public static class SystemMapPicker
{
    /// <summary>Допуск клика вокруг маркера: мелкие планеты иначе почти невозможно попасть мышью.</summary>
    public const float DefaultTolerance = 6f;

    /// <summary>
    /// Ищет ближайший к точке маркер в пределах его радиуса плюс <paramref name="tolerance"/>.
    /// Из нескольких перекрывающихся маркеров побеждает тот, чей центр ближе.
    /// </summary>
    /// <param name="markers">Список нарисованных маркеров.</param>
    /// <param name="x">Координата указателя X в пикселях кадра.</param>
    /// <param name="y">Координата указателя Y в пикселях кадра.</param>
    /// <param name="tolerance">Дополнительный допуск в пикселях (0 — только сам маркер).</param>
    /// <param name="marker">Найденный маркер или <see langword="default"/>.</param>
    /// <returns><see langword="true"/>, если указатель попал в маркер.</returns>
    public static bool TryPick(
        IReadOnlyList<SystemMapMarker> markers,
        float x,
        float y,
        float tolerance,
        out SystemMapMarker marker)
    {
        marker = default;
        if (markers is null || markers.Count == 0 || !float.IsFinite(x) || !float.IsFinite(y))
        {
            return false;
        }

        float extra = float.IsFinite(tolerance) ? MathF.Max(0f, tolerance) : 0f;
        float bestDistance = float.PositiveInfinity;
        bool found = false;
        for (int i = 0; i < markers.Count; i++)
        {
            SystemMapMarker candidate = markers[i];
            float dx = x - candidate.X;
            float dy = y - candidate.Y;
            float distance = MathF.Sqrt((dx * dx) + (dy * dy));
            float limit = MathF.Max(0f, candidate.Radius) + extra;
            if (distance > limit || distance >= bestDistance)
            {
                continue;
            }

            bestDistance = distance;
            marker = candidate;
            found = true;
        }

        return found;
    }
}

/// <summary>Что игрок попросил сделать на карте системы.</summary>
public enum SystemMapIntent
{
    /// <summary>Ничего (кадр без команд карты).</summary>
    None,

    /// <summary>Закрыть карту и вернуть управление полётом.</summary>
    CloseMap,

    /// <summary>Поднять слой карты мироздания поверх карты системы.</summary>
    OpenUniverseLayer,

    /// <summary>Назначить выбранное тело/станцию целью полёта.</summary>
    ConfirmTarget,
}

/// <summary>
/// Снимок команд ввода карты за кадр. Все флаги — уже проверенные фронты нажатий
/// (<c>Controls.PressedOnce</c>) или одноразовые запросы мыши, поэтому модель чистая.
/// </summary>
/// <param name="KeyboardTab">Tab на клавиатуре (тумблер карты).</param>
/// <param name="ShiftTab">Shift+Tab (переключение на слой карты мироздания).</param>
/// <param name="Back">Esc/B/Start (назад).</param>
/// <param name="Confirm">Enter/Space/E или T (назначить цель).</param>
/// <param name="PointerClose">ПКМ или кнопка-плашка закрытия мышью.</param>
/// <param name="PointerConfirm">Двойной клик по маркеру мышью.</param>
public readonly record struct SystemMapInputState(
    bool KeyboardTab,
    bool ShiftTab,
    bool Back,
    bool Confirm,
    bool PointerClose,
    bool PointerConfirm);

/// <summary>
/// Единая семантика клавиш карты системы: Tab — тумблер открыть/закрыть, Shift+Tab — слой
/// карты мироздания, Esc/ПКМ — закрыть, Enter/T/двойной клик — назначить цель.
/// </summary>
/// <remarks>
/// Порядок проверок важен: выход сильнее всего (иначе Esc в слое мироздания закрывал бы
/// не то), затем Tab, затем переключение слоя, затем подтверждение. Модель намеренно не знает
/// Godot и тестируется без движка.
/// </remarks>
public static class SystemMapInputModel
{
    /// <summary>Разрешает команду карты по снимку ввода за кадр.</summary>
    /// <param name="state">Фронты нажатий и запросы мыши текущего кадра.</param>
    /// <returns>Одно намерение; приоритет — закрытие, тумблер, слой, подтверждение.</returns>
    public static SystemMapIntent Resolve(in SystemMapInputState state)
    {
        if (state.Back || state.PointerClose)
        {
            return SystemMapIntent.CloseMap;
        }

        if (state.KeyboardTab)
        {
            return SystemMapIntent.CloseMap;
        }

        if (state.ShiftTab)
        {
            return SystemMapIntent.OpenUniverseLayer;
        }

        if (state.Confirm || state.PointerConfirm)
        {
            return SystemMapIntent.ConfirmTarget;
        }

        return SystemMapIntent.None;
    }
}

/// <summary>
/// Зум и панорама карты системы в пикселях логического кадра 640×480 (чистая модель без Godot).
/// </summary>
/// <remarks>
/// <para>
/// Масштаб карты (пиксели на а.е.) задаёт представление по самой дальней орбите; вьюпорт хранит
/// только кратность зума и сдвиг. Поэтому модель тестируется на числах: точка под курсором после
/// зума остаётся на месте, панорама не уводит содержимое за край карты.
/// </para>
/// <para>
/// Сдвиг ограничен так, чтобы край содержимого не отрывался от края карты:
/// <c>|pan| ≤ halfExtent × (1 − 1/zoom)</c>; при <see cref="MinZoom"/> панорама всегда нулевая.
/// </para>
/// </remarks>
public sealed class SystemMapViewport
{
    /// <summary>Минимальная кратность: вся система целиком, как в исходной карте.</summary>
    public const float MinZoom = 1f;

    /// <summary>Максимальная кратность: внутренние орбиты можно рассмотреть вблизи.</summary>
    public const float MaxZoom = 8f;

    /// <summary>Шаг колеса мыши: один щелчок меняет масштаб в 1.25 раза.</summary>
    public const float WheelZoomStep = 1.25f;

    /// <summary>Текущая кратность зума (1..<see cref="MaxZoom"/>).</summary>
    public float Zoom { get; private set; } = MinZoom;

    /// <summary>Горизонтальный сдвиг содержимого относительно центра карты, пиксели.</summary>
    public float PanX { get; private set; }

    /// <summary>Вертикальный сдвиг содержимого относительно центра карты, пиксели.</summary>
    public float PanY { get; private set; }

    /// <summary>Стоит ли вид по умолчанию (без зума и сдвига).</summary>
    public bool IsDefault => Zoom <= MinZoom + 1.0e-6f && PanX == 0f && PanY == 0f;

    /// <summary>Сбрасывает вид к «вся система целиком».</summary>
    public void Reset()
    {
        Zoom = MinZoom;
        PanX = 0f;
        PanY = 0f;
    }

    /// <summary>
    /// Меняет зум на <paramref name="stops"/> щелчков колеса, удерживая точку под курсором.
    /// </summary>
    /// <param name="stops">Направление колеса: +1 — приблизить, −1 — отдалить.</param>
    /// <param name="pivotX">Смещение курсора от центра карты по X, пиксели.</param>
    /// <param name="pivotY">Смещение курсора от центра карты по Y, пиксели.</param>
    /// <param name="halfExtent">Половина стороны квадрата карты в пикселях.</param>
    /// <returns><see langword="true"/>, если вид изменился.</returns>
    public bool ZoomByStops(int stops, float pivotX, float pivotY, float halfExtent)
    {
        if (stops == 0 || !float.IsFinite(pivotX) || !float.IsFinite(pivotY))
        {
            return false;
        }

        float factor = MathF.Pow(WheelZoomStep, stops);
        if (!float.IsFinite(factor) || factor <= 0f)
        {
            return false;
        }

        float target = Math.Clamp(Zoom * factor, MinZoom, MaxZoom);
        if (MathF.Abs(target - Zoom) <= 1.0e-6f)
        {
            return false;
        }

        // Точка под курсором остаётся на месте: p = pan + content × zoom, значит
        // новый сдвиг = p − (p − pan) × (новый зум / старый зум).
        float ratio = target / Zoom;
        PanX = pivotX - ((pivotX - PanX) * ratio);
        PanY = pivotY - ((pivotY - PanY) * ratio);
        Zoom = target;
        ClampPan(halfExtent);
        return true;
    }

    /// <summary>Сдвигает содержимое (перетаскивание мышью) и зажимает его в границы карты.</summary>
    /// <param name="dx">Смещение по X в пикселях кадра.</param>
    /// <param name="dy">Смещение по Y в пикселях кадра.</param>
    /// <param name="halfExtent">Половина стороны квадрата карты в пикселях.</param>
    /// <returns><see langword="true"/>, если сдвиг действительно изменился.</returns>
    public bool PanBy(float dx, float dy, float halfExtent)
    {
        if (!float.IsFinite(dx) || !float.IsFinite(dy))
        {
            return false;
        }

        float beforeX = PanX;
        float beforeY = PanY;
        PanX += dx;
        PanY += dy;
        ClampPan(halfExtent);
        return PanX != beforeX || PanY != beforeY;
    }

    /// <summary>Предел сдвига для текущего зума: при зуме 1 — ноль.</summary>
    /// <param name="halfExtent">Половина стороны квадрата карты в пикселях.</param>
    public float PanLimit(float halfExtent)
    {
        float half = float.IsFinite(halfExtent) ? MathF.Max(0f, halfExtent) : 0f;
        float zoom = MathF.Max(Zoom, MinZoom);
        return half * (1f - (1f / zoom));
    }

    /// <summary>Зажимает сдвиг в допустимые границы текущего зума.</summary>
    /// <param name="halfExtent">Половина стороны квадрата карты в пикселях.</param>
    public void ClampPan(float halfExtent)
    {
        float limit = PanLimit(halfExtent);
        if (!float.IsFinite(PanX))
        {
            PanX = 0f;
        }

        if (!float.IsFinite(PanY))
        {
            PanY = 0f;
        }

        PanX = Math.Clamp(PanX, -limit, limit);
        PanY = Math.Clamp(PanY, -limit, limit);
    }
}