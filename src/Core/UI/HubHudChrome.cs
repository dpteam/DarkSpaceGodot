using System;

namespace DarkSpace.Core.UI;

/// <summary>Насколько подробно показывать карточку станции в 3D-хабе.</summary>
/// <remarks>
/// Значения упорядочены: хост может сравнивать уровень через <c>&gt;=</c>, например
/// «прятать подробности, но оставить идентичность станции».
/// </remarks>
public enum HubStationCardLevel
{
    /// <summary>Карточка не рисуется (модалка, пауза, путеводитель или долгий простой).</summary>
    Hidden = 0,

    /// <summary>Компактный вид: только название станции и параметры плана.</summary>
    Compact = 1,

    /// <summary>Полный вид: статус, цель, контракт и слух рынка.</summary>
    Full = 2,
}

/// <summary>
/// Чистая политика видимости фонового HUD 3D-хаба станции: что можно рисовать при открытой
/// модалке и как долго карточка станции живёт в полном виде.
/// </summary>
/// <remarks>
/// <para>
/// Политика не знает о Godot и не читает часы: время простоя передаёт вызывающий вид. Это
/// позволяет тестировать «карточка не висит вечно» и «модалка прячет весь фоновый HUD» без
/// запуска движка и без дублирования условий по десяткам панелей хаба.
/// </para>
/// <para>
/// Модалкой считается любая панель хаба, пауза, путеводитель, колесо эмоций, сцена старта и
/// фоторежим: во всех этих состояниях карточка станции, чат-плашка, трекер заданий и подсказки
/// уступают экран панели и возвращаются после её закрытия.
/// </para>
/// </remarks>
public static class HubHudChromePolicy
{
    /// <summary>Через сколько секунд простоя карточка станции сворачивается в компактный вид.</summary>
    public const double StationCardCompactAfterSeconds = 20.0;

    /// <summary>Через сколько секунд простоя карточка станции полностью скрывается.</summary>
    public const double StationCardHideAfterSeconds = 60.0;

    /// <summary>Верхняя граница учитываемого простоя, секунды (защита от переполнения счётчика).</summary>
    public const double MaxIdleSeconds = 86_400.0;

    /// <summary>Можно ли рисовать фоновый HUD прогулки (шапка, подсказка, промпт, карточки).</summary>
    /// <param name="hubRoam">Хаб в режиме свободной прогулки (не старт корабля и не финал).</param>
    /// <param name="modalOpen">Открыта модалка/пауза/путеводитель/колесо эмоций/фоторежим.</param>
    /// <returns><see langword="true"/>, если фоновая обвязка хаба уступает экран панели.</returns>
    public static bool AmbientChromeVisible(bool hubRoam, bool modalOpen) => hubRoam && !modalOpen;

    /// <summary>Приводит переданный простой к безопасному неотрицательному значению.</summary>
    /// <param name="idleSeconds">Секунды без действий игрока; отрицательные и NaN — «нет простоя».</param>
    /// <returns>Простой в диапазоне 0..<see cref="MaxIdleSeconds"/>.</returns>
    public static double NormalizeIdleSeconds(double idleSeconds)
    {
        if (!double.IsFinite(idleSeconds) || idleSeconds <= 0.0)
        {
            return 0.0;
        }

        return Math.Min(idleSeconds, MaxIdleSeconds);
    }

    /// <summary>Решает, в каком виде показывать карточку станции.</summary>
    /// <param name="ambientVisible">Разрешён ли фоновый HUD (см. <see cref="AmbientChromeVisible"/>).</param>
    /// <param name="idleSeconds">Секунды без действий игрока.</param>
    /// <returns>
    /// <see cref="HubStationCardLevel.Hidden"/> при модалке или долгом простое,
    /// <see cref="HubStationCardLevel.Compact"/> после <see cref="StationCardCompactAfterSeconds"/>,
    /// иначе <see cref="HubStationCardLevel.Full"/>.
    /// </returns>
    public static HubStationCardLevel ResolveStationCard(bool ambientVisible, double idleSeconds)
    {
        if (!ambientVisible)
        {
            return HubStationCardLevel.Hidden;
        }

        double idle = NormalizeIdleSeconds(idleSeconds);
        if (idle >= StationCardHideAfterSeconds)
        {
            return HubStationCardLevel.Hidden;
        }

        return idle >= StationCardCompactAfterSeconds ? HubStationCardLevel.Compact : HubStationCardLevel.Full;
    }
}

/// <summary>
/// Учёт простоя игрока в хабе для автосворачивания фоновых карточек.
/// </summary>
/// <remarks>
/// Часы не читаются: вид сам передаёт <c>delta</c> и сообщает о действиях игрока
/// (<see cref="NotifyActivity"/>), поэтому поведение детерминировано и проверяется тестами.
/// </remarks>
public sealed class HubChromeIdleTracker
{
    /// <summary>Сколько секунд прошло с последнего действия игрока.</summary>
    public double IdleSeconds { get; private set; }

    /// <summary>Накапливает простой; нечисловые и отрицательные приращения игнорируются.</summary>
    /// <param name="deltaSeconds">Секунды с прошлого кадра.</param>
    public void Tick(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        IdleSeconds = Math.Min(IdleSeconds + deltaSeconds, HubHudChromePolicy.MaxIdleSeconds);
    }

    /// <summary>Сбрасывает простой: игрок что-то сделал (движение, взаимодействие, смена комнаты).</summary>
    public void NotifyActivity() => IdleSeconds = 0.0;

    /// <summary>Сбрасывает счётчик полностью (новый визит в хаб, повторный <c>Begin</c>).</summary>
    public void Reset() => NotifyActivity();
}