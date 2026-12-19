using DarkSpace.Core.Data;

namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Один житель процедурной толпы: детерминированно размещённый маршрут или точка интереса.
/// </summary>
/// <remarks>
/// Позиция не хранится как состояние: она вычисляется по времени в <see cref="Evaluate"/>, поэтому
/// толпа воспроизводима от сида и не накапливает ошибок между кадрами.
/// </remarks>
public sealed class StationCrowdResident
{
    internal StationCrowdResident(
        int slot,
        int roomIndex,
        StationCrowdBehaviour behaviour,
        int paletteIndex,
        float scale,
        float stepPhase,
        float ax,
        float az,
        float bx,
        float bz,
        float speed,
        float lateralOffset,
        float phaseDistance,
        float standX,
        float standZ,
        float standYaw,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        int populationSlot,
        RaceArchetype race,
        StationCrowdBody body,
        float heightScale,
        float widthScale)
    {
        Slot = slot;
        RoomIndex = roomIndex;
        Behaviour = behaviour;
        PaletteIndex = paletteIndex;
        Scale = scale;
        StepPhase = stepPhase;
        Ax = ax;
        Az = az;
        Bx = bx;
        Bz = bz;
        Speed = speed;
        LateralOffset = lateralOffset;
        PhaseDistance = phaseDistance;
        StandX = standX;
        StandZ = standZ;
        StandYaw = standYaw;
        MinX = minX;
        MaxX = maxX;
        MinZ = minZ;
        MaxZ = maxZ;
        PopulationSlot = populationSlot;
        Race = race;
        Body = body;
        HeightScale = heightScale;
        WidthScale = widthScale;
    }

    /// <summary>Номер слота (стабилен для сида).</summary>
    public int Slot { get; }

    /// <summary>Индекс комнаты в <see cref="StationCrowdCatalog.Rooms"/>.</summary>
    public int RoomIndex { get; }

    /// <summary>Поведение: ходьба или стойка.</summary>
    public StationCrowdBehaviour Behaviour { get; }

    /// <summary>Индекс палитры костюма (0…<see cref="StationCrowdCatalog.PaletteCount"/>−1).</summary>
    public int PaletteIndex { get; }

    /// <summary>Масштаб модели (0.93…1.07).</summary>
    public float Scale { get; }

    /// <summary>Начальная фаза шага/дыхания, радианы.</summary>
    public float StepPhase { get; }

    /// <summary>X начала маршрута (для ходьбы).</summary>
    public float Ax { get; }

    /// <summary>Z начала маршрута (для ходьбы).</summary>
    public float Az { get; }

    /// <summary>X конца маршрута (для ходьбы).</summary>
    public float Bx { get; }

    /// <summary>Z конца маршрута (для ходьбы).</summary>
    public float Bz { get; }

    /// <summary>Скорость ходьбы, м/с.</summary>
    public float Speed { get; }

    /// <summary>Боковое смещение от оси маршрута, метры.</summary>
    public float LateralOffset { get; }

    /// <summary>Начальное пройденное расстояние по маршруту (для фазы туда-обратно).</summary>
    public float PhaseDistance { get; }

    /// <summary>X точки стойки.</summary>
    public float StandX { get; }

    /// <summary>Z точки стойки.</summary>
    public float StandZ { get; }

    /// <summary>Поворот стоящего жителя, радианы.</summary>
    public float StandYaw { get; }

    /// <summary>Минимальная X проходимой зоны комнаты.</summary>
    public float MinX { get; }

    /// <summary>Максимальная X проходимой зоны комнаты.</summary>
    public float MaxX { get; }

    /// <summary>Минимальная Z проходимой зоны комнаты.</summary>
    public float MinZ { get; }

    /// <summary>Максимальная Z проходимой зоны комнаты.</summary>
    public float MaxZ { get; }

    /// <summary>
    /// Слот жителя в <c>PopulationPlan</c> станции (для будущих диалогов/имён/внешности),
    /// либо <c>-1</c>, если план населения не передан. Стабилен для сида и слота толпы.
    /// </summary>
    public int PopulationSlot { get; }

    /// <summary>Архетип расы жителя (люди, ксеносы, киборги, синтетики…).</summary>
    public RaceArchetype Race { get; }

    /// <summary>Семейство силуэта для 3D-геометрии.</summary>
    public StationCrowdBody Body { get; }

    /// <summary>Множитель роста расы (0.92…1.10).</summary>
    public float HeightScale { get; }

    /// <summary>Множитель ширины корпуса расы (0.72…1.08).</summary>
    public float WidthScale { get; }

    /// <summary>
    /// Вычисляет позу жителя в момент времени <paramref name="timeSeconds"/>.
    /// </summary>
    /// <param name="timeSeconds">Время прогулки по хабу, секунды (детерминированное, не системное).</param>
    /// <param name="x">Итоговая X.</param>
    /// <param name="z">Итоговая Z.</param>
    /// <param name="yawRadians">Итоговый поворот модели.</param>
    /// <param name="walkBlend">Вес походки (1 — идёт, 0 — стоит).</param>
    /// <param name="stepPhase">Фаза шага/дыхания для анимации конечностей.</param>
    public void Evaluate(float timeSeconds, out float x, out float z, out float yawRadians, out float walkBlend, out float stepPhase)
    {
        if (Behaviour == StationCrowdBehaviour.Standing)
        {
            x = StandX;
            z = StandZ;
            yawRadians = StandYaw;
            walkBlend = 0.0f;
            stepPhase = StepPhase;
            return;
        }

        float dx = Bx - Ax;
        float dz = Bz - Az;
        float length = MathF.Sqrt((dx * dx) + (dz * dz));
        if (length < 0.01f)
        {
            x = StandX;
            z = StandZ;
            yawRadians = StandYaw;
            walkBlend = 0.0f;
            stepPhase = StepPhase;
            return;
        }

        float dirX = dx / length;
        float dirZ = dz / length;
        float cycle = length * 2.0f;
        float travelled = PhaseDistance + (timeSeconds * Speed);
        travelled -= MathF.Floor(travelled / cycle) * cycle;
        bool forward = travelled < length;
        float along = forward ? travelled : cycle - travelled;
        x = Ax + (dirX * along) + (-dirZ * LateralOffset);
        z = Az + (dirZ * along) + (dirX * LateralOffset);
        x = Math.Clamp(x, MinX, MaxX);
        z = Math.Clamp(z, MinZ, MaxZ);
        yawRadians = forward ? MathF.Atan2(dirX, dirZ) : MathF.Atan2(-dirX, -dirZ);
        walkBlend = 1.0f;
        // Фаза привязана к пройденному расстоянию: на развороте конечности меняют направление
        // без рывка, а скорость шага не зависит от FPS.
        stepPhase = StepPhase + (travelled * 5.0f);
    }
}

/// <summary>
/// Готовый к отрисовке инстанс жителя: координаты, поворот, LOD-фаза и палитра.
/// </summary>
/// <param name="Slot">Номер слота.</param>
/// <param name="RoomIndex">Индекс комнаты.</param>
/// <param name="PaletteIndex">Индекс палитры костюма.</param>
/// <param name="X">X на полу хаба.</param>
/// <param name="Y">Высота пола (0).</param>
/// <param name="Z">Z на полу хаба.</param>
/// <param name="YawRadians">Поворот модели.</param>
/// <param name="WalkBlend">Вес походки (1 — идёт, 0 — стоит).</param>
/// <param name="StepPhase">Фаза шага/дыхания.</param>
/// <param name="Scale">Масштаб модели.</param>
/// <param name="Race">Архетип расы жителя.</param>
/// <param name="Body">Семейство силуэта.</param>
/// <param name="HeightScale">Множитель роста расы.</param>
/// <param name="WidthScale">Множитель ширины корпуса расы.</param>
public readonly record struct StationCrowdInstance(
    int Slot,
    int RoomIndex,
    int PaletteIndex,
    float X,
    float Y,
    float Z,
    float YawRadians,
    float WalkBlend,
    float StepPhase,
    float Scale,
    RaceArchetype Race,
    StationCrowdBody Body,
    float HeightScale,
    float WidthScale);