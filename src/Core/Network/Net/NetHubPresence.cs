using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Network.Net;

/// <summary>Правила и лимиты кооп-присутствия игроков на станции (<c>hub_presence</c>).</summary>
/// <remarks>
/// Транспорт только переносит позиции/анимации игроков в локальном пространстве 3D-хаба;
/// мировоззрение хаба и его сцена остаются у <c>StationHubView</c>. Хост авторитетен: проверяет
/// конечность координат, клампит их в <see cref="MaxCoordinateMeters"/>, нормализует угол и
/// анимацию, подставляет PlayerId/слот/имя из сессии и троттлит обновления на игрока.
/// </remarks>
public static class HubPresenceRules
{
    /// <summary>Максимальная координата позиции в локальном пространстве хаба (метры).</summary>
    public const double MaxCoordinateMeters = 50.0;

    /// <summary>Минимальный интервал между обновлениями одного игрока, секунды модельного времени (~10 Гц).</summary>
    public const double MinIntervalSeconds = 0.1;

    /// <summary>Максимальная длина строки анимации/эмоции.</summary>
    public const int MaxAnimLength = 32;

    /// <summary>Анимация по умолчанию (также fallback для неизвестных идентификаторов).</summary>
    public const string DefaultAnim = "idle";

    /// <summary>Разрешённые идентификаторы анимаций/эмоций.</summary>
    public static readonly IReadOnlySet<string> AllowedAnims = new HashSet<string>(StringComparer.Ordinal)
    {
        string.Empty,
        "idle",
        "walk",
        "run",
        "sit",
        "emote:wave",
        "emote:nod",
        "emote:dance",
        "emote:laugh",
        "emote:point",
        "emote:shrug",
    };

    /// <summary>Проверяет конечность всех числовых полей присутствия.</summary>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="y">Координата Y, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <param name="yaw">Поворот вокруг вертикальной оси, радианы.</param>
    /// <returns><see langword="true"/>, если все значения конечны.</returns>
    public static bool AreFinite(double x, double y, double z, double yaw)
        => double.IsFinite(x) && double.IsFinite(y) && double.IsFinite(z) && double.IsFinite(yaw);

    /// <summary>Клампит координату в допустимый bounding box хаба.</summary>
    /// <param name="value">Координата, метры.</param>
    /// <returns>Значение в диапазоне [−<see cref="MaxCoordinateMeters"/>, +<see cref="MaxCoordinateMeters"/>].</returns>
    public static double ClampCoordinate(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, -MaxCoordinateMeters, MaxCoordinateMeters);
    }

    /// <summary>Нормализует yaw в диапазон (−π, π].</summary>
    /// <param name="yaw">Угол в радианах.</param>
    /// <returns>Нормализованный угол или 0 для нечислового значения.</returns>
    public static double NormalizeYaw(double yaw)
    {
        if (!double.IsFinite(yaw))
        {
            return 0.0;
        }

        double twoPi = Math.PI * 2.0;
        double wrapped = yaw % twoPi;
        if (wrapped > Math.PI)
        {
            wrapped -= twoPi;
        }
        else if (wrapped <= -Math.PI)
        {
            wrapped += twoPi;
        }

        return wrapped == 0.0 ? 0.0 : wrapped;
    }

    /// <summary>
    /// Нормализует идентификатор анимации: обрезает пробелы, приводит к нижнему регистру,
    /// неизвестные значения заменяет на <see cref="DefaultAnim"/>.
    /// </summary>
    /// <param name="anim">Сырой идентификатор.</param>
    /// <returns>Идентификатор из <see cref="AllowedAnims"/>.</returns>
    public static string NormalizeAnim(string? anim)
    {
        if (string.IsNullOrWhiteSpace(anim))
        {
            return string.Empty;
        }

        string clean = anim.Trim().ToLowerInvariant();
        if (clean.Length > MaxAnimLength)
        {
            clean = clean[..MaxAnimLength];
        }

        return AllowedAnims.Contains(clean) ? clean : DefaultAnim;
    }

    /// <summary>Проверяет, прошёл ли интервал троттлинга (0.1 с модельного времени).</summary>
    /// <param name="lastSentSimTime">Время последнего принятого обновления игрока (<c>-∞</c> — ещё не было).</param>
    /// <param name="currentSimTime">Текущее модельное время хоста, секунды.</param>
    /// <returns><see langword="true"/>, если обновление можно принять.</returns>
    public static bool IsThrottleElapsed(double lastSentSimTime, double currentSimTime)
    {
        if (!double.IsFinite(currentSimTime) || currentSimTime < 0.0)
        {
            return false;
        }

        if (double.IsNegativeInfinity(lastSentSimTime))
        {
            return true;
        }

        if (!double.IsFinite(lastSentSimTime))
        {
            return false;
        }

        return currentSimTime - lastSentSimTime >= MinIntervalSeconds - 1e-9;
    }
}

/// <summary>
/// Событие присутствия игрока в хабе станции (после проверки хостом).
/// </summary>
/// <param name="PlayerId">PlayerId игрока (1 — хост, 2..4 — клиенты).</param>
/// <param name="Slot">Слот игрока (0 — хост, 1..3 — клиенты).</param>
/// <param name="Name">Отображаемое имя игрока.</param>
/// <param name="X">Координата X в метрах локального пространства хаба.</param>
/// <param name="Y">Координата Y в метрах.</param>
/// <param name="Z">Координата Z в метрах.</param>
/// <param name="Yaw">Поворот вокруг вертикальной оси, радианы (−π..π).</param>
/// <param name="Anim">Идентификатор анимации/эмоции из белого списка.</param>
/// <param name="Id">Номер обновления/пинга присутствия.</param>
/// <param name="Left">Игрок покинул хаб (запись нужно удалить).</param>
public sealed record HubPresenceEvent(
    int PlayerId,
    int Slot,
    string Name,
    double X,
    double Y,
    double Z,
    double Yaw,
    string Anim,
    long Id,
    bool Left);
