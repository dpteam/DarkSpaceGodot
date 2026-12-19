using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Мягкие (не блокирующие) коллизии жителей толпы: капсула NPC против капсулы игрока
/// и окружностей крупной мебели, плюс лёгкое сопротивление игрока при входе в толпу.
/// </summary>
/// <remarks>
/// <para>
/// Это не физика и не навигация: жители — часть представления, у них нет <c>RigidBody</c>.
/// Поэтому коллизии решаются аналитически и детерминированно от позиции за кадр:
/// житель выталкивается из капсулы игрока и из окружностей мебели, а игрок никогда не
/// блокируется — он лишь слегка замедляется, когда идёт сквозь толпу. Если житель зажат
/// между игроком и стеной, он остаётся у стены: игрок всё равно проходит (мягкая коллизия).
/// </para>
/// <para>
/// Радиусы подобраны под капсулу игрока (<c>CharacterBody3D</c>, радиус 0.30 м) и PS1-модель
/// жителя (~0.28 м). Функции чистые: только детерминированная арифметика от входных позиций.
/// </para>
/// </remarks>
public static class StationCrowdAvoidance
{
    /// <summary>Радиус капсулы жителя, метры.</summary>
    public const float NpcRadius = 0.28f;

    /// <summary>Радиус капсулы игрока, метры (совпадает с <c>StationHubView.PlayerRadius</c>).</summary>
    public const float PlayerRadius = 0.30f;

    /// <summary>Зазор между капсулами, чтобы модели не касались визуально, метры.</summary>
    public const float ContactPadding = 0.06f;

    /// <summary>Дистанция, с которой игрок начинает чувствовать толпу, метры.</summary>
    public const float SoftContactDistance = 0.95f;

    /// <summary>Минимальный множитель скорости игрока в самой гуще толпы.</summary>
    public const float MinPlayerSpeedScale = 0.55f;

    /// <summary>Максимальное смещение жителя за один расчёт, метры (защита от телепорта).</summary>
    public const float MaxResolveOffset = 1.60f;

    private const int ResolveIterations = 6;

    /// <summary>Минимальная дистанция между центрами капсул игрока и жителя.</summary>
    public static float PlayerSeparation => PlayerRadius + NpcRadius + ContactPadding;

    /// <summary>
    /// Мягко выталкивает жителя из капсулы игрока и окружностей мебели.
    /// </summary>
    /// <param name="room">Комната жителя (проходимая зона).</param>
    /// <param name="obstacles">Окружности крупной мебели.</param>
    /// <param name="x">Желаемая X жителя.</param>
    /// <param name="z">Желаемая Z жителя.</param>
    /// <param name="fallbackYaw">Поворот жителя — детерминированное направление, если центры совпали.</param>
    /// <param name="playerX">X игрока.</param>
    /// <param name="playerZ">Z игрока.</param>
    /// <param name="playerActive">Учитывать ли игрока в этом кадре.</param>
    /// <param name="resolvedX">Итоговая X.</param>
    /// <param name="resolvedZ">Итоговая Z.</param>
    /// <param name="pushed">Был ли житель смещён.</param>
    public static void ResolveResident(
        StationCrowdRoom room,
        IReadOnlyList<StationCrowdKeepout> obstacles,
        float x,
        float z,
        float fallbackYaw,
        float playerX,
        float playerZ,
        bool playerActive,
        out float resolvedX,
        out float resolvedZ,
        out bool pushed)
    {
        ArgumentNullException.ThrowIfNull(room);
        ResolveResident(
            room.MinX,
            room.MaxX,
            room.MinZ,
            room.MaxZ,
            obstacles,
            x,
            z,
            fallbackYaw,
            playerX,
            playerZ,
            playerActive,
            out resolvedX,
            out resolvedZ,
            out pushed);
    }

    /// <summary>
    /// Мягко выталкивает жителя из капсулы игрока и окружностей мебели в коридоре/зоне
    /// с произвольными границами (комнаты, отсеки и галереи всей станции).
    /// </summary>
    /// <param name="minX">Минимальная X проходимой зоны.</param>
    /// <param name="maxX">Максимальная X проходимой зоны.</param>
    /// <param name="minZ">Минимальная Z проходимой зоны.</param>
    /// <param name="maxZ">Максимальная Z проходимой зоны.</param>
    /// <param name="obstacles">Окружности крупной мебели.</param>
    /// <param name="x">Желаемая X жителя.</param>
    /// <param name="z">Желаемая Z жителя.</param>
    /// <param name="fallbackYaw">Поворот жителя — детерминированное направление, если центры совпали.</param>
    /// <param name="playerX">X игрока.</param>
    /// <param name="playerZ">Z игрока.</param>
    /// <param name="playerActive">Учитывать ли игрока в этом кадре.</param>
    /// <param name="resolvedX">Итоговая X.</param>
    /// <param name="resolvedZ">Итоговая Z.</param>
    /// <param name="pushed">Был ли житель смещён.</param>
    public static void ResolveResident(
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        IReadOnlyList<StationCrowdKeepout> obstacles,
        float x,
        float z,
        float fallbackYaw,
        float playerX,
        float playerZ,
        bool playerActive,
        out float resolvedX,
        out float resolvedZ,
        out bool pushed)
    {
        ArgumentNullException.ThrowIfNull(obstacles);

        float startX = x;
        float startZ = z;
        float margin = NpcRadius + 0.05f;

        for (int pass = 0; pass < ResolveIterations; pass++)
        {
            if (playerActive)
            {
                PushFromCircle(
                    ref x,
                    ref z,
                    playerX,
                    playerZ,
                    PlayerSeparation,
                    fallbackYaw);
            }

            for (int i = 0; i < obstacles.Count; i++)
            {
                StationCrowdKeepout obstacle = obstacles[i];
                PushFromCircle(
                    ref x,
                    ref z,
                    obstacle.X,
                    obstacle.Z,
                    obstacle.Radius + NpcRadius,
                    fallbackYaw);
            }

            (x, z) = ClampToBounds(x, z, minX, maxX, minZ, maxZ, margin);
        }

        // Ограничиваем суммарный сдвиг: при телепорте/спавне житель не должен улетать.
        float dx = x - startX;
        float dz = z - startZ;
        float distanceSquared = (dx * dx) + (dz * dz);
        if (distanceSquared > MaxResolveOffset * MaxResolveOffset)
        {
            float scale = MaxResolveOffset / MathF.Sqrt(distanceSquared);
            x = startX + (dx * scale);
            z = startZ + (dz * scale);
        }

        // Кап может вернуть точку за границу комнаты (телепорт/спавн) — снова зажимаем.
        (x, z) = ClampToBounds(x, z, minX, maxX, minZ, maxZ, margin);

        resolvedX = x;
        resolvedZ = z;
        pushed = distanceSquared > 0.000001f;
    }

    private static (float X, float Z) ClampToBounds(
        float x,
        float z,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        float margin)
    {
        float innerMinX = minX + margin;
        float innerMaxX = maxX - margin;
        float innerMinZ = minZ + margin;
        float innerMaxZ = maxZ - margin;
        if (innerMaxX < innerMinX)
        {
            float centerX = (minX + maxX) * 0.5f;
            innerMinX = centerX;
            innerMaxX = centerX;
        }

        if (innerMaxZ < innerMinZ)
        {
            float centerZ = (minZ + maxZ) * 0.5f;
            innerMinZ = centerZ;
            innerMaxZ = centerZ;
        }

        return (Math.Clamp(x, innerMinX, innerMaxX), Math.Clamp(z, innerMinZ, innerMaxZ));
    }

    /// <summary>
    /// Выталкивает точку из окружности с сохранением детерминированного направления при совпадении.
    /// </summary>
    private static void PushFromCircle(
        ref float x,
        ref float z,
        float centerX,
        float centerZ,
        float minDistance,
        float fallbackYaw)
    {
        float dx = x - centerX;
        float dz = z - centerZ;
        float distanceSquared = (dx * dx) + (dz * dz);
        if (distanceSquared >= minDistance * minDistance)
        {
            return;
        }

        float distance = MathF.Sqrt(distanceSquared);
        if (distance < 0.0001f)
        {
            // Центры совпали: разводим по направлению взгляда жителя (детерминизм без Random).
            dx = MathF.Sin(fallbackYaw);
            dz = MathF.Cos(fallbackYaw);
            if ((dx * dx) + (dz * dz) < 0.0001f)
            {
                dx = 1.0f;
                dz = 0.0f;
            }

            x = centerX + (dx * minDistance);
            z = centerZ + (dz * minDistance);
            return;
        }

        float scale = minDistance / distance;
        x = centerX + (dx * scale);
        z = centerZ + (dz * scale);
    }

    /// <summary>
    /// Мягкое сопротивление игрока: чем ближе житель, тем сильнее замедление, но не блокировка.
    /// </summary>
    /// <param name="distance">Дистанция до ближайшего жителя, метры.</param>
    /// <returns>Множитель скорости 0.55…1.0.</returns>
    public static float PlayerSpeedScale(float distance)
    {
        if (float.IsNaN(distance) || distance >= SoftContactDistance)
        {
            return 1.0f;
        }

        float contact = PlayerSeparation;
        if (distance <= contact)
        {
            return MinPlayerSpeedScale;
        }

        float t = (distance - contact) / MathF.Max(0.0001f, SoftContactDistance - contact);
        return MinPlayerSpeedScale + ((1.0f - MinPlayerSpeedScale) * t);
    }

    /// <summary>
    /// Точечная обратная связь для игрока: крошечный толчок от перекрывающегося жителя.
    /// </summary>
    /// <param name="playerX">X игрока.</param>
    /// <param name="playerZ">Z игрока.</param>
    /// <param name="npcX">X жителя.</param>
    /// <param name="npcZ">Z жителя.</param>
    /// <param name="maxPush">Максимальная длина толчка за шаг физики, метры.</param>
    /// <returns>Смещение игрока по осям X/Z; нули, если перекрытия нет.</returns>
    public static (float X, float Z) PlayerPushback(
        float playerX,
        float playerZ,
        float npcX,
        float npcZ,
        float maxPush = 0.02f)
    {
        float dx = playerX - npcX;
        float dz = playerZ - npcZ;
        float distanceSquared = (dx * dx) + (dz * dz);
        float separation = PlayerSeparation;
        if (distanceSquared >= separation * separation)
        {
            return (0.0f, 0.0f);
        }

        float distance = MathF.Sqrt(distanceSquared);
        if (distance < 0.0001f)
        {
            return (0.0f, 0.0f);
        }

        float overlap = separation - distance;
        float push = MathF.Min(MathF.Max(0.0f, maxPush), overlap * 0.5f);
        return ((dx / distance) * push, (dz / distance) * push);
    }
}