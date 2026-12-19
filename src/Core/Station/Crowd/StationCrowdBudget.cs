namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Бюджет отрисовки процедурной толпы: дистанции переключения LOD, максимальное число
/// инстансов на каждый уровень, лимит жителей на комнату и число одновременно видимых зон.
/// </summary>
/// <remarks>
/// Бюджеты не меняют план толпы: они только решают, сколько жителей и на каком LOD попадает
/// в кадр. Население станции остаётся большим в данных, а на экране одновременно рисуется
/// заметно меньше жителей (мировые бюджеты ниже 200), чтобы хаб не выглядел переполненным.
/// Обычный профиль рассчитан на ПК без сотен <c>Node3D</c> (всё через <c>MultiMesh</c>),
/// LowSpec — на H700/Mali-G31: меньше полных моделей, билбордов и видимых зон.
/// </remarks>
public sealed class StationCrowdBudget
{
    /// <summary>Обычный бюджет (ПК): до 16 полных, 36 упрощённых и 60 билбордов (112 инстансов).</summary>
    public static StationCrowdBudget Normal { get; } = new(
        maxFull: 16,
        maxSimplified: 36,
        maxBillboard: 60,
        fullDistance: 7.5f,
        simplifiedDistance: 18.0f,
        billboardDistance: 46.0f,
        maxPerArea: 18,
        maxVisibleAreas: 8);

    /// <summary>LowSpec-бюджет (H700/Mali-G31): до 6 полных, 16 упрощённых и 28 билбордов (50 инстансов).</summary>
    public static StationCrowdBudget LowSpec { get; } = new(
        maxFull: 6,
        maxSimplified: 16,
        maxBillboard: 28,
        fullDistance: 5.5f,
        simplifiedDistance: 12.0f,
        billboardDistance: 30.0f,
        maxPerArea: 8,
        maxVisibleAreas: 4);

    /// <summary>Создаёт бюджет отрисовки толпы.</summary>
    /// <param name="maxFull">Максимум полных моделей.</param>
    /// <param name="maxSimplified">Максимум упрощённых моделей.</param>
    /// <param name="maxBillboard">Максимум билбордов.</param>
    /// <param name="fullDistance">Дистанция полной модели, метры.</param>
    /// <param name="simplifiedDistance">Дистанция упрощённой модели, метры.</param>
    /// <param name="billboardDistance">Максимальная дистанция отрисовки, метры.</param>
    /// <param name="maxPerArea">Максимум одновременно видимых жителей одной зоны.</param>
    /// <param name="maxVisibleAreas">Максимум одновременно видимых зон (стриминг по комнате).</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Если лимиты отрицательны или дистанции не возрастают.
    /// </exception>
    public StationCrowdBudget(
        int maxFull,
        int maxSimplified,
        int maxBillboard,
        float fullDistance,
        float simplifiedDistance,
        float billboardDistance,
        int maxPerArea = int.MaxValue,
        int maxVisibleAreas = int.MaxValue)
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

        if (maxPerArea < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPerArea), "Лимит жителей на зону не может быть отрицательным.");
        }

        if (maxVisibleAreas < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxVisibleAreas), "Лимит видимых зон не может быть отрицательным.");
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
        MaxPerArea = maxPerArea;
        MaxVisibleAreas = maxVisibleAreas;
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

    /// <summary>Максимум одновременно видимых жителей одной зоны (плотность на экране).</summary>
    public int MaxPerArea { get; }

    /// <summary>Максимум одновременно видимых зон (стриминг по комнате).</summary>
    public int MaxVisibleAreas { get; }

    /// <summary>Суммарный лимит отрисованных инстансов.</summary>
    public int TotalLimit => MaxFull + MaxSimplified + MaxBillboard;

    /// <summary>Возвращает бюджет по профилю устройства.</summary>
    /// <param name="lowSpec">Щадящий режим (LowSpec/H700).</param>
    public static StationCrowdBudget For(bool lowSpec) => lowSpec ? LowSpec : Normal;
}