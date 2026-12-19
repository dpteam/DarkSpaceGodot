namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Уровень детализации жителя в 3D-хабе станции.
/// </summary>
public enum StationCrowdLod
{
    /// <summary>Полная модель с анимированными конечностями (близко к камере).</summary>
    Full = 0,

    /// <summary>Упрощённая модель без суставов (средняя дистанция).</summary>
    Simplified = 1,

    /// <summary>Билборд-силуэт (далеко от камеры).</summary>
    Billboard = 2,

    /// <summary>Не рисуется: другая комната или дальше бюджета.</summary>
    Culled = 3,
}

/// <summary>
/// Поведение жителя в толпе: идёт по маршруту или стоит на якоре.
/// </summary>
public enum StationCrowdBehaviour
{
    /// <summary>Ходит по линейному маршруту (туда-обратно).</summary>
    Walking = 0,

    /// <summary>Стоит на точке интереса (очередь, стойка, окно, скамья).</summary>
    Standing = 1,
}

/// <summary>
/// Прямой маршрут ходьбы внутри комнаты (локальные координаты хаба, метры, пол <c>y = 0</c>).
/// </summary>
/// <param name="RoomIndex">Индекс комнаты в <see cref="StationCrowdCatalog.Rooms"/>.</param>
/// <param name="Ax">X начала маршрута.</param>
/// <param name="Az">Z начала маршрута.</param>
/// <param name="Bx">X конца маршрута.</param>
/// <param name="Bz">Z конца маршрута.</param>
public readonly record struct StationCrowdLane(int RoomIndex, float Ax, float Az, float Bx, float Bz)
{
    /// <summary>Длина маршрута в метрах.</summary>
    public float Length
    {
        get
        {
            float dx = Bx - Ax;
            float dz = Bz - Az;
            return MathF.Sqrt((dx * dx) + (dz * dz));
        }
    }
}

/// <summary>
/// Точка интереса, где житель стоит лицом в заданную сторону.
/// </summary>
/// <param name="RoomIndex">Индекс комнаты в <see cref="StationCrowdCatalog.Rooms"/>.</param>
/// <param name="X">X точки.</param>
/// <param name="Z">Z точки.</param>
/// <param name="YawRadians">Поворот модели в радианах (<c>atan2(x, z)</c>-конвенция Godot).</param>
public readonly record struct StationCrowdSpot(int RoomIndex, float X, float Z, float YawRadians);

/// <summary>
/// Запретная зона: точка существующего NPC/интерактива, вокруг которой толпа не встаёт.
/// </summary>
/// <param name="X">X центра зоны.</param>
/// <param name="Z">Z центра зоны.</param>
/// <param name="Radius">Радиус запрета, метры.</param>
public readonly record struct StationCrowdKeepout(float X, float Z, float Radius)
{
    /// <summary>Проверяет, попадает ли точка в запретную зону.</summary>
    /// <param name="x">Проверяемая X.</param>
    /// <param name="z">Проверяемая Z.</param>
    public bool Contains(float x, float z)
    {
        float dx = x - X;
        float dz = z - Z;
        return (dx * dx) + (dz * dz) < Radius * Radius;
    }
}

/// <summary>
/// Комната хаба, в которой может стоять/ходить процедурная толпа.
/// </summary>
/// <remarks>
/// Границы — проходимая зона (уже стен и крупной мебели), чтобы жители не проходили сквозь стены.
/// Список соседей задаёт видимость при room-culling: рисуются только текущая комната и смежные.
/// </remarks>
public sealed class StationCrowdRoom
{
    private readonly string[] _neighbours;

    internal StationCrowdRoom(
        int index,
        string id,
        string title,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        int weight,
        string[] neighbours)
    {
        Index = index;
        Id = id;
        Title = title;
        MinX = minX;
        MaxX = maxX;
        MinZ = minZ;
        MaxZ = maxZ;
        Weight = weight;
        _neighbours = neighbours;
    }

    /// <summary>Индекс комнаты в каталоге.</summary>
    public int Index { get; }

    /// <summary>Стабильный идентификатор комнаты (совпадает с <c>StationHubView.RoomZones</c>).</summary>
    public string Id { get; }

    /// <summary>Человекочитаемое название комнаты.</summary>
    public string Title { get; }

    /// <summary>Минимальная X проходимой зоны.</summary>
    public float MinX { get; }

    /// <summary>Максимальная X проходимой зоны.</summary>
    public float MaxX { get; }

    /// <summary>Минимальная Z проходимой зоны.</summary>
    public float MinZ { get; }

    /// <summary>Максимальная Z проходимой зоны.</summary>
    public float MaxZ { get; }

    /// <summary>Вес комнаты при распределении толпы (пропорция жителей).</summary>
    public int Weight { get; }

    /// <summary>Идентификаторы смежных комнат (за дверьми/проёмами).</summary>
    public IReadOnlyList<string> Neighbours => _neighbours;

    /// <summary>Проверяет, попадает ли точка в проходимую зону комнаты.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="z">Координата Z.</param>
    public bool Contains(float x, float z)
        => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    /// <summary>Зажимает точку в проходимую зону с отступом от границ.</summary>
    /// <param name="x">Исходная X.</param>
    /// <param name="z">Исходная Z.</param>
    /// <param name="margin">Отступ от границ, метры.</param>
    /// <returns>Ближайшая точка внутри зоны.</returns>
    public (float X, float Z) Clamp(float x, float z, float margin = 0.3f)
    {
        float minX = MinX + margin;
        float maxX = MaxX - margin;
        float minZ = MinZ + margin;
        float maxZ = MaxZ - margin;
        if (maxX < minX)
        {
            float centerX = (MinX + MaxX) * 0.5f;
            minX = centerX;
            maxX = centerX;
        }

        if (maxZ < minZ)
        {
            float centerZ = (MinZ + MaxZ) * 0.5f;
            minZ = centerZ;
            maxZ = centerZ;
        }

        return (Math.Clamp(x, minX, maxX), Math.Clamp(z, minZ, maxZ));
    }
}