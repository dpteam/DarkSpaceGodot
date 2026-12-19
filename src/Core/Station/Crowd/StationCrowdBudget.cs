namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Бюджет отрисовки процедурной толпы: дистанции переключения LOD и максимальное число
/// инстансов на каждый уровень.
/// </summary>
/// <remarks>
/// Бюджеты не меняют план толпы: они только решают, сколько жителей и на каком LOD попадает
/// в кадр. Обычный профиль рассчитан на 200 жителей без 200 узлов <c>Node3D</c> (всё через
/// <c>MultiMesh</c>), LowSpec — на H700/Mali-G31: меньше полных моделей и билбордов.
/// </remarks>
public sealed class StationCrowdBudget
{
    /// <summary>Обычный бюджет (ПК): до 28 полных, 84 упрощённых и 200 билбордов.</summary>
    public static StationCrowdBudget Normal { get; } = new(
        maxFull: 28,
        maxSimplified: 84,
        maxBillboard: StationCrowdCatalog.MaxResidents,
        fullDistance: 7.5f,
        simplifiedDistance: 18.0f,
        billboardDistance: 46.0f);

    /// <summary>LowSpec-бюджет (H700/Mali-G31): до 10 полных, 40 упрощённых и 120 билбордов.</summary>
    public static StationCrowdBudget LowSpec { get; } = new(
        maxFull: 10,
        maxSimplified: 40,
        maxBillboard: 120,
        fullDistance: 5.5f,
        simplifiedDistance: 12.0f,
        billboardDistance: 30.0f);

    /// <summary>Создаёт бюджет отрисовки толпы.</summary>
    /// <param name="maxFull">Максимум полных моделей.</param>
    /// <param name="maxSimplified">Максимум упрощённых моделей.</param>
    /// <param name="maxBillboard">Максимум билбордов.</param>
    /// <param name="fullDistance">Дистанция полной модели, метры.</param>
    /// <param name="simplifiedDistance">Дистанция упрощённой модели, метры.</param>
    /// <param name="billboardDistance">Максимальная дистанция отрисовки, метры.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Если лимиты отрицательны или дистанции не возрастают.
    /// </exception>
    public StationCrowdBudget(
        int maxFull,
        int maxSimplified,
        int maxBillboard,
        float fullDistance,
        float simplifiedDistance,
        float billboardDistance)
    {
        if (maxFull < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxFull), "Лимит полных моделей не может быть отрицательным.");
        }

        if (maxSimplified < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxSimplified), "Лимит упрощённых моделей не может быть отрицательным.");
        }

        if (maxBillboard < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBillboard), "Лимит билбордов не может быть отрицательным.");
        }

        if (!(fullDistance > 0.0f))
        {
            throw new ArgumentOutOfRangeException(nameof(fullDistance), "Дистанция полной модели должна быть положительной.");
        }

        if (simplifiedDistance < fullDistance)
        {
            throw new ArgumentOutOfRangeException(
                nameof(simplifiedDistance),
                "Дистанция упрощённой модели не может быть меньше дистанции полной.");
        }

        if (billboardDistance < simplifiedDistance)
        {
            throw new ArgumentOutOfRangeException(
                nameof(billboardDistance),
                "Дистанция билборда не может быть меньше дистанции упрощённой модели.");
        }

        MaxFull = maxFull;
        MaxSimplified = maxSimplified;
        MaxBillboard = maxBillboard;
        FullDistance = fullDistance;
        SimplifiedDistance = simplifiedDistance;
        BillboardDistance = billboardDistance;
    }

    /// <summary>Максимум полных моделей (анимированные конечности).</summary>
    public int MaxFull { get; }

    /// <summary>Максимум упрощённых моделей.</summary>
    public int MaxSimplified { get; }

    /// <summary>Максимум билбордов.</summary>
    public int MaxBillboard { get; }

    /// <summary>Дистанция полной модели, метры.</summary>
    public float FullDistance { get; }

    /// <summary>Дистанция упрощённой модели, метры.</summary>
    public float SimplifiedDistance { get; }

    /// <summary>Максимальная дистанция отрисовки, метры.</summary>
    public float BillboardDistance { get; }

    /// <summary>Суммарный лимит отрисованных инстансов.</summary>
    public int TotalLimit => MaxFull + MaxSimplified + MaxBillboard;

    /// <summary>Возвращает бюджет по профилю устройства.</summary>
    /// <param name="lowSpec">Щадящий режим (LowSpec/H700).</param>
    public static StationCrowdBudget For(bool lowSpec) => lowSpec ? LowSpec : Normal;
}