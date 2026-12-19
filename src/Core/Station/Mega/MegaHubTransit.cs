using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Детерминированное движение кабины лифта многоярусного хаба: остановки, вызов и ход между ними.
/// </summary>
/// <remarks>
/// <para>
/// Модель чистая и без движка: положение кабины считается только из списка остановок, скорости и
/// приращений времени. Внутри нет генератора случайных чисел, времени, GUID и хеш-кодов объектов,
/// поэтому одинаковый порядок <see cref="CallTo"/> и <see cref="Advance"/> всегда даёт одну высоту.
/// </para>
/// <para>
/// Представление (<c>StationHubView</c>) двигает <c>AnimatableBody3D</c> ровно по этому положению:
/// игрок едет в кабине физикой, без телепортов, шторок и смены сцен.
/// </para>
/// </remarks>
public sealed class MegaHubLiftMotion
{
    /// <summary>Скорость кабины по умолчанию, метры в секунду.</summary>
    public const float DefaultSpeedMetersPerSecond = 1.6f;

    /// <summary>Допуск «кабина стоит на этаже», метры.</summary>
    public const float DockToleranceMeters = 0.05f;

    private readonly float[] _stops;
    private readonly float _speed;
    private int _currentStop;
    private int _targetStop;
    private float _positionY;

    /// <summary>
    /// Создаёт модель кабины лифта.
    /// </summary>
    /// <param name="stops">Высоты пола остановок в метрах (по возрастанию).</param>
    /// <param name="speedMetersPerSecond">Скорость кабины, м/с (должна быть больше нуля).</param>
    /// <param name="initialStop">Индекс остановки, на которой стоит кабина.</param>
    /// <exception cref="ArgumentException">
    /// Список остановок пуст, содержит не по возрастанию, либо скорость не положительна.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Индекс начальной остановки вне списка.</exception>
    public MegaHubLiftMotion(
        IReadOnlyList<float> stops,
        float speedMetersPerSecond = DefaultSpeedMetersPerSecond,
        int initialStop = 0)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Count == 0)
        {
            throw new ArgumentException("Список остановок лифта пуст.", nameof(stops));
        }

        if (!(speedMetersPerSecond > 0.0f) || float.IsNaN(speedMetersPerSecond))
        {
            throw new ArgumentException("Скорость кабины должна быть положительной.", nameof(speedMetersPerSecond));
        }

        if (initialStop < 0 || initialStop >= stops.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(initialStop), initialStop, "Нет такой остановки лифта.");
        }

        _stops = new float[stops.Count];
        for (int i = 0; i < stops.Count; i++)
        {
            if (float.IsNaN(stops[i]) || float.IsInfinity(stops[i]))
            {
                throw new ArgumentException("Высота остановки лифта не конечна.", nameof(stops));
            }

            if (i > 0 && stops[i] <= stops[i - 1])
            {
                throw new ArgumentException("Остановки лифта обязаны идти по возрастанию высоты.", nameof(stops));
            }

            _stops[i] = stops[i];
        }

        _speed = speedMetersPerSecond;
        _currentStop = initialStop;
        _targetStop = initialStop;
        _positionY = _stops[initialStop];
    }

    /// <summary>Высоты всех остановок, метры (только чтение).</summary>
    public IReadOnlyList<float> Stops => _stops;

    /// <summary>Текущая высота пола кабины, метры.</summary>
    public float PositionY => _positionY;

    /// <summary>Индекс остановки, на которой кабина стоит или к которой едет.</summary>
    public int TargetStop => _targetStop;

    /// <summary>Индекс последней остановки, на которой кабина была/стоит.</summary>
    public int CurrentStop => _currentStop;

    /// <summary>Истина, если кабина едет.</summary>
    public bool IsMoving => _currentStop != _targetStop
        || Math.Abs(_positionY - _stops[_targetStop]) > DockToleranceMeters;

    /// <summary>Истина, если кабина стоит на остановке <paramref name="stopIndex"/>.</summary>
    /// <param name="stopIndex">Индекс остановки.</param>
    public bool IsDockedAt(int stopIndex)
        => !IsMoving && stopIndex == _currentStop
        && Math.Abs(_positionY - _stops[_currentStop]) <= DockToleranceMeters;

    /// <summary>
    /// Вызывает кабину на остановку. Повторный вызов на пути меняет цель без разгона «в стену»:
    /// позиция и пройденный путь сохраняются, поэтому кабина может развернуться на полпути.
    /// </summary>
    /// <param name="stopIndex">Индекс остановки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Индекс вне списка остановок.</exception>
    public void CallTo(int stopIndex)
    {
        if (stopIndex < 0 || stopIndex >= _stops.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(stopIndex), stopIndex, "Нет такой остановки лифта.");
        }

        _targetStop = stopIndex;
    }

    /// <summary>
    /// Продвигает кабину на <paramref name="deltaSeconds"/> секунд. На остановке позиция выставляется
    /// точно по высоте этажа, поэтому кабина никогда не «висит» в сантиметре от пола.
    /// </summary>
    /// <param name="deltaSeconds">Шаг времени, секунды (отрицательные отбрасываются).</param>
    public void Advance(float deltaSeconds)
    {
        if (float.IsNaN(deltaSeconds) || deltaSeconds <= 0.0f || _currentStop == _targetStop)
        {
            if (_currentStop == _targetStop)
            {
                _positionY = _stops[_currentStop];
            }

            return;
        }

        float targetY = _stops[_targetStop];
        float delta = _speed * deltaSeconds;
        if (Math.Abs(targetY - _positionY) <= delta)
        {
            _positionY = targetY;
            _currentStop = _targetStop;
            return;
        }

        _positionY += Math.Sign(targetY - _positionY) * delta;
    }

    /// <summary>
    /// Готовит модель к повторному запуску прогулки: кабина возвращается на первую остановку
    /// без анимации. Это сброс сцены, а не игровое движение.
    /// </summary>
    /// <param name="stopIndex">Индекс остановки припаркованной кабины.</param>
    public void Reset(int stopIndex = 0)
    {
        if (stopIndex < 0 || stopIndex >= _stops.Length)
        {
            stopIndex = 0;
        }

        _currentStop = stopIndex;
        _targetStop = stopIndex;
        _positionY = _stops[stopIndex];
    }
}

/// <summary>Уровень детализации зон хаба по расстоянию до игрока (стриминг представления).</summary>
public enum MegaHubLodLevel
{
    /// <summary>Полная детализация: подписи, лампы и весь декор.</summary>
    Full = 0,

    /// <summary>Урезанная детализация: без подписей и ламп, крупный декор остаётся.</summary>
    Reduced = 1,

    /// <summary>Минимум: только оболочка комнаты/коридора и коллизии.</summary>
    Minimal = 2,
}

/// <summary>Решение LOD для зоны хаба: уровень, расстояние и что показывать.</summary>
/// <param name="Level">Уровень детализации.</param>
/// <param name="DistanceMeters">Расстояние до игрока с учётом разноса ярусов, метры.</param>
public readonly record struct MegaHubLodState(MegaHubLodLevel Level, float DistanceMeters)
{
    /// <summary>Истина, если крупный декор зоны можно показывать.</summary>
    public bool ShowDecor => Level != MegaHubLodLevel.Minimal;

    /// <summary>Истина, если можно показывать подписи и вывески.</summary>
    public bool ShowLabels => Level == MegaHubLodLevel.Full;

    /// <summary>Истина, если можно показывать лампы (источники света) зоны.</summary>
    public bool ShowLamps => Level == MegaHubLodLevel.Full;
}

/// <summary>
/// Правила LOD многоярусного хаба: одинаковый для всех зон расчёт расстояния до игрока с учётом
/// разноса ярусов и порогов детализации.
/// </summary>
/// <remarks>
/// Правила чистые и детерминированные (только арифметика): одинаковые координаты всегда дают один и
/// тот же уровень детализации. Геометрия и коллизии остаются в сцене всегда — LOD переключает только
/// декоративные узлы (подписи, лампы, мелкий реквизит), поэтому стриминг не может «съесть» стену.
/// </remarks>
public static class MegaHubDeckLod
{
    /// <summary>Радиус полной детализации, метры.</summary>
    public const float FullDetailRadiusMeters = 18.0f;

    /// <summary>Радиус урезанной детализации, метры (дальше — минимум).</summary>
    public const float ReducedDetailRadiusMeters = 30.0f;

    /// <summary>Расстояние между соседними ярусами, метры (совпадает с высотой палубы района).</summary>
    public const float DeckHeightMeters = MegaHubDistrictBuilder.LevelHeightMeters;

    /// <summary>Считает расстояние от зоны до игрока с учётом разноса ярусов.</summary>
    /// <param name="x">X зоны, метры.</param>
    /// <param name="z">Z зоны, метры.</param>
    /// <param name="level">Ярус зоны.</param>
    /// <param name="playerX">X игрока, метры.</param>
    /// <param name="playerZ">Z игрока, метры.</param>
    /// <param name="playerLevel">Ярус игрока.</param>
    /// <returns>Расстояние, метры.</returns>
    public static float DistanceMeters(
        float x,
        float z,
        int level,
        float playerX,
        float playerZ,
        int playerLevel)
    {
        float dx = x - playerX;
        float dz = z - playerZ;
        float dy = (level - playerLevel) * DeckHeightMeters;
        return MathF.Sqrt((dx * dx) + (dz * dz) + (dy * dy));
    }

    /// <summary>Выбирает уровень детализации зоны по расстоянию до игрока.</summary>
    /// <param name="x">X зоны, метры.</param>
    /// <param name="z">Z зоны, метры.</param>
    /// <param name="level">Ярус зоны.</param>
    /// <param name="playerX">X игрока, метры.</param>
    /// <param name="playerZ">Z игрока, метры.</param>
    /// <param name="playerLevel">Ярус игрока.</param>
    /// <returns>Уровень детализации и расстояние.</returns>
    public static MegaHubLodState Evaluate(
        float x,
        float z,
        int level,
        float playerX,
        float playerZ,
        int playerLevel)
    {
        float distance = DistanceMeters(x, z, level, playerX, playerZ, playerLevel);
        MegaHubLodLevel lod = distance <= FullDetailRadiusMeters
            ? MegaHubLodLevel.Full
            : distance <= ReducedDetailRadiusMeters
                ? MegaHubLodLevel.Reduced
                : MegaHubLodLevel.Minimal;
        return new MegaHubLodState(lod, distance);
    }
}