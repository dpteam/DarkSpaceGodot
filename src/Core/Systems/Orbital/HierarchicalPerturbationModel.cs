using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Иерархические гравитационные возмущения в звёздной системе: звезда → планеты → станция.
/// </summary>
/// <remarks>
/// <para>
/// Аналитические орбиты <see cref="StarSystemModel"/> — задача двух тел (patched conics). Этот класс
/// считает малые добавки от соседей в гелиоцентрической системе, не меняя базовую модель и снимок.
/// Для планеты <c>i</c> возмущение от планеты <c>j</c>:
/// <c>a_ij = μ_j·[(r_j − r_i)/|r_j − r_i|³ − r_j/|r_j|³]</c> (прямой и косвенный члены).
/// Для станции вокруг планеты-хозяина добавляется приливное поле звезды и соседних планет
/// <c>μ·[(R − r_s)/|R − r_s|³ − (R − r_h)/|R − r_h|³]</c>.
/// </para>
/// <para>
/// Модель детерминирована, не хранит времени и не использует ГПСЧ; все позиции берутся из
/// аналитического Кеплера. Она предназначена для измерений/презентации (насколько велики возмущения)
/// и для будущего интегратора, а не для замены базовых орбит по умолчанию.
/// </para>
/// </remarks>
public sealed class HierarchicalPerturbationModel
{
    private readonly StarSystemModel _model;

    /// <summary>Создаёт модель возмущений для готовой системы.</summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public HierarchicalPerturbationModel(StarSystemModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        _model = model;
    }

    /// <summary>Модель системы, для которой считаются возмущения.</summary>
    public StarSystemModel Model => _model;

    /// <summary>
    /// Гелиоцентрическое возмущающее ускорение планеты от всех других планет, AU/с².
    /// </summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс или время недопустимы.</exception>
    public Vector3D HeliocentricPerturbation(int bodyIndex, double timeSeconds)
    {
        ValidateBodyIndex(bodyIndex);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        Vector3D position = _model.BodyPosition(bodyIndex, timeSeconds);
        Vector3D sum = Vector3D.Zero;
        for (int j = 0; j < _model.BodyCount; j++)
        {
            if (j == bodyIndex)
            {
                continue;
            }

            Vector3D other = _model.BodyPosition(j, timeSeconds);
            sum += PerturbingTerm(_model.BodyMu(j), position, other);
        }

        return sum;
    }

    /// <summary>
    /// Относительная сила возмущения: <c>|a_pert| / (μ★/r²)</c>. Обычно 10⁻⁶…10⁻²;
    /// в плотной системе вблизи соединения может достигать десятых долей поля звезды.
    /// </summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс или время недопустимы.</exception>
    public double RelativeStrength(int bodyIndex, double timeSeconds)
    {
        ValidateBodyIndex(bodyIndex);
        Vector3D position = _model.BodyPosition(bodyIndex, timeSeconds);
        double radius = position.Length;
        if (!(radius > 0.0))
        {
            return 0.0;
        }

        double stellar = _model.Mu / (radius * radius);
        if (!(stellar > 0.0))
        {
            return 0.0;
        }

        double perturbation = HeliocentricPerturbation(bodyIndex, timeSeconds).Length;
        return double.IsFinite(perturbation) ? perturbation / stellar : 0.0;
    }

    /// <summary>
    /// Возвращает индекс самой сильной возмущающей планеты и модуль её вклада, AU/с².
    /// </summary>
    /// <param name="bodyIndex">Индекс возмущаемой планеты.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="magnitude">Модуль вклада выбранной планеты, AU/с².</param>
    /// <returns>Индекс доминирующей планеты или −1, если других планет нет.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс или время недопустимы.</exception>
    public int DominantPerturber(int bodyIndex, double timeSeconds, out double magnitude)
    {
        ValidateBodyIndex(bodyIndex);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        Vector3D position = _model.BodyPosition(bodyIndex, timeSeconds);
        int dominant = -1;
        double best = 0.0;
        for (int j = 0; j < _model.BodyCount; j++)
        {
            if (j == bodyIndex)
            {
                continue;
            }

            Vector3D other = _model.BodyPosition(j, timeSeconds);
            double value = PerturbingTerm(_model.BodyMu(j), position, other).Length;
            if (double.IsFinite(value) && value > best)
            {
                best = value;
                dominant = j;
            }
        }

        magnitude = best;
        return dominant;
    }

    /// <summary>
    /// Приливное возмущение станции в системе планеты-хозяина от звезды и соседних планет, AU/с².
    /// </summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <returns>Вектор возмущения или <see cref="Vector3D.Zero"/>, если станции нет.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D StationTidalPerturbation(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        if (_model.Station is not { } station)
        {
            return Vector3D.Zero;
        }

        Vector3D stationPosition = _model.StationPosition(timeSeconds);
        Vector3D hostPosition = _model.BodyPosition(station.HostBodyIndex, timeSeconds);

        // Звезда: прямое поле в точке станции минус поле в центре планеты-хозяина.
        Vector3D sum = DifferentialAcceleration(_model.Mu, stationPosition, hostPosition, Vector3D.Zero);
        for (int j = 0; j < _model.BodyCount; j++)
        {
            if (j == station.HostBodyIndex)
            {
                continue;
            }

            Vector3D other = _model.BodyPosition(j, timeSeconds);
            sum += DifferentialAcceleration(_model.BodyMu(j), stationPosition, hostPosition, other);
        }

        return sum;
    }

    /// <summary>Полное возмущающее ускорение от всех планет для каждого тела (в порядке индексов).</summary>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно.</exception>
    public Vector3D[] PerturbationsAt(double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        var result = new Vector3D[_model.BodyCount];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = HeliocentricPerturbation(i, timeSeconds);
        }

        return result;
    }

    private static Vector3D PerturbingTerm(double mu, Vector3D target, Vector3D perturber)
    {
        Vector3D delta = perturber - target;
        double distance = delta.Length;
        double perturberRadius = perturber.Length;
        if (!double.IsFinite(distance) || distance <= 1.0e-12 || !double.IsFinite(perturberRadius) || perturberRadius <= 1.0e-12)
        {
            return Vector3D.Zero;
        }

        Vector3D direct = delta * (1.0 / (distance * distance * distance));
        Vector3D indirect = perturber * (-1.0 / (perturberRadius * perturberRadius * perturberRadius));
        return (direct + indirect) * mu;
    }

    private static Vector3D DifferentialAcceleration(double mu, Vector3D point, Vector3D host, Vector3D perturber)
    {
        // a(point) − a(host) для поля точечной массы в perturber.
        Vector3D pointDelta = perturber - point;
        Vector3D hostDelta = perturber - host;
        double pointDistance = pointDelta.Length;
        double hostDistance = hostDelta.Length;
        if (!double.IsFinite(pointDistance) || pointDistance <= 1.0e-12
            || !double.IsFinite(hostDistance) || hostDistance <= 1.0e-12)
        {
            return Vector3D.Zero;
        }

        Vector3D atPoint = pointDelta * (1.0 / (pointDistance * pointDistance * pointDistance));
        Vector3D atHost = hostDelta * (1.0 / (hostDistance * hostDistance * hostDistance));
        return (atPoint - atHost) * mu;
    }

    private void ValidateBodyIndex(int bodyIndex)
    {
        if (bodyIndex < 0 || bodyIndex >= _model.BodyCount)
        {
            throw new ArgumentOutOfRangeException(nameof(bodyIndex), bodyIndex, $"Нет тела с индексом {bodyIndex}.");
        }
    }
}