using System;

namespace DarkSpace.Core.StationGen;

/// <summary>
/// Настройки генерации планировки станции с поддержкой клампов в допустимые пределы.
/// </summary>
/// <remarks>
/// <para>
/// Значения по умолчанию (<see cref="Default"/>) дают 8–30 комнат на станцию и 1–4 этажа.
/// <see cref="Validate"/> бросает <see cref="ArgumentOutOfRangeException"/> на заведомо некорректные
/// значения (например, <c>MaxRooms &lt; MinRooms</c>); <see cref="Clamped"/> возвращает копию,
/// прижатую к поддерживаемым пределам, — используется генератором для безопасного сужения диапазонов
/// типа станции.
/// </para>
/// </remarks>
public sealed class StationGenConfig
{
    /// <summary>Минимально поддерживаемое число комнат на станцию.</summary>
    public const int MinRoomsSupported = 8;

    /// <summary>Максимально поддерживаемое число комнат на станцию.</summary>
    public const int MaxRoomsSupported = 30;

    /// <summary>Минимально поддерживаемое число этажей.</summary>
    public const int MinFloorsSupported = 1;

    /// <summary>Максимально поддерживаемое число этажей.</summary>
    public const int MaxFloorsSupported = 4;

    /// <summary>Максимум комнат на одной палубе (ограничение BSP-разбиения).</summary>
    public const int MaxRoomsPerFloor = 8;

    /// <summary>Максимум дополнительных петель сверх остовного дерева.</summary>
    public const int MaxExtraLoopsSupported = 16;

    /// <summary>Максимум населения станции (используется и как кламп при загрузке сейва).</summary>
    public const int MaxPopulationSupported = 200000;

    private static readonly StationGenConfig DefaultValue = new();

    /// <summary>Настройки по умолчанию: 8–30 комнат, 1–4 этажа, шанс петель 45 %, до 6 петель.</summary>
    public static StationGenConfig Default => DefaultValue;

    /// <summary>Минимальное число комнат (включая док и конкорс).</summary>
    public int MinRooms { get; init; } = MinRoomsSupported;

    /// <summary>Максимальное число комнат (включая док и конкорс).</summary>
    public int MaxRooms { get; init; } = MaxRoomsSupported;

    /// <summary>Минимальное число этажей.</summary>
    public int MinFloors { get; init; } = MinFloorsSupported;

    /// <summary>Максимальное число этажей.</summary>
    public int MaxFloors { get; init; } = MaxFloorsSupported;

    /// <summary>Шанс дополнительной петли между соседними комнатами (базисные пункты 0..10000).</summary>
    public int LoopChanceBasisPoints { get; init; } = 4500;

    /// <summary>Максимум дополнительных петель на станцию (0..16).</summary>
    public int MaxExtraLoops { get; init; } = 6;

    /// <summary>Проверяет корректность настроек.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если любое поле вне допустимого диапазона.</exception>
    public void Validate()
    {
        RequireRange(MinRooms, MinRoomsSupported, MaxRoomsSupported, nameof(MinRooms));
        RequireRange(MaxRooms, MinRoomsSupported, MaxRoomsSupported, nameof(MaxRooms));
        if (MaxRooms < MinRooms)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxRooms),
                MaxRooms,
                $"MaxRooms не может быть меньше MinRooms ({MinRooms}).");
        }

        RequireRange(MinFloors, MinFloorsSupported, MaxFloorsSupported, nameof(MinFloors));
        RequireRange(MaxFloors, MinFloorsSupported, MaxFloorsSupported, nameof(MaxFloors));
        if (MaxFloors < MinFloors)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxFloors),
                MaxFloors,
                $"MaxFloors не может быть меньше MinFloors ({MinFloors}).");
        }

        RequireRange(LoopChanceBasisPoints, 0, 10000, nameof(LoopChanceBasisPoints));
        RequireRange(MaxExtraLoops, 0, MaxExtraLoopsSupported, nameof(MaxExtraLoops));
    }

    /// <summary>
    /// Возвращает копию настроек с полями, прижатыми к поддерживаемым пределам.
    /// </summary>
    /// <remarks>
    /// Клампы: комнаты — в [8; 30] с сохранением <c>MaxRooms &gt;= MinRooms</c>, этажи — в [1; 4],
    /// шанс петель — в [0; 10000], число петель — в [0; 16]. Метод идемпотентен.
    /// </remarks>
    public StationGenConfig Clamped()
    {
        int minRooms = Math.Clamp(MinRooms, MinRoomsSupported, MaxRoomsSupported);
        int maxRooms = Math.Clamp(MaxRooms, minRooms, MaxRoomsSupported);
        int minFloors = Math.Clamp(MinFloors, MinFloorsSupported, MaxFloorsSupported);
        int maxFloors = Math.Clamp(MaxFloors, minFloors, MaxFloorsSupported);
        return new StationGenConfig
        {
            MinRooms = minRooms,
            MaxRooms = maxRooms,
            MinFloors = minFloors,
            MaxFloors = maxFloors,
            LoopChanceBasisPoints = Math.Clamp(LoopChanceBasisPoints, 0, 10000),
            MaxExtraLoops = Math.Clamp(MaxExtraLoops, 0, MaxExtraLoopsSupported),
        };
    }

    private static void RequireRange(int value, int min, int max, string name)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(
                name,
                value,
                $"Значение должно быть в диапазоне {min}–{max}.");
        }
    }
}
