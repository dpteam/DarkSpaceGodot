using System;
using System.Collections.Generic;
using DarkSpace.Core.Emotes;

namespace DarkSpace.Core.Station;

/// <summary>
/// Входящий снимок удалённого игрока в локальных координатах хаба станции.
/// </summary>
/// <param name="PlayerId">Идентификатор игрока в сетевой сессии.</param>
/// <param name="Name">Отображаемый ник (может быть пустым или <see langword="null"/> — будет подставлен ник по умолчанию).</param>
/// <param name="X">Координата X внутри станции, метры.</param>
/// <param name="Y">Высота над полом, метры.</param>
/// <param name="Z">Координата Z внутри станции, метры.</param>
/// <param name="Yaw">Рыскание модели в радианах.</param>
/// <param name="Anim">Идентификатор эмоции из <see cref="EmoteCatalog"/> или пусто.</param>
public readonly record struct HubPresenceSample(
    int PlayerId,
    string? Name,
    float X,
    float Y,
    float Z,
    float Yaw,
    string? Anim = null);

/// <summary>
/// Сглаженное состояние удалённого игрока в хабе: целевые и отображаемые позиция/рыскание,
/// походка и активная эмоция. Обновляется только методами <see cref="HubPresenceRoster"/>.
/// </summary>
public sealed class HubPresenceAvatar
{
    internal HubPresenceAvatar(int playerId)
    {
        PlayerId = playerId;
    }

    /// <summary>Идентификатор игрока.</summary>
    public int PlayerId { get; }

    /// <summary>Отображаемый ник (нормализованный, непустой).</summary>
    public string Name { get; internal set; } = string.Empty;

    /// <summary>Целевая координата X (из последнего принятого снимка).</summary>
    public float TargetX { get; internal set; }

    /// <summary>Целевая высота Y.</summary>
    public float TargetY { get; internal set; }

    /// <summary>Целевая координата Z.</summary>
    public float TargetZ { get; internal set; }

    /// <summary>Целевое рыскание, радианы, в диапазоне (-π; π].</summary>
    public float TargetYaw { get; internal set; }

    /// <summary>Текущая отображаемая координата X (сглаженная).</summary>
    public float X { get; internal set; }

    /// <summary>Текущая отображаемая высота Y.</summary>
    public float Y { get; internal set; }

    /// <summary>Текущая отображаемая координата Z.</summary>
    public float Z { get; internal set; }

    /// <summary>Текущее отображаемое рыскание, радианы.</summary>
    public float Yaw { get; internal set; }

    /// <summary>Активная эмоция (id из <see cref="EmoteCatalog"/>; пусто, если нет).</summary>
    public string AnimId { get; internal set; } = string.Empty;

    /// <summary>Сколько секунд проигрывается текущая эмоция.</summary>
    public float AnimElapsed { get; internal set; }

    /// <summary>Полная длительность текущей эмоции, секунды.</summary>
    public float AnimDuration { get; internal set; }

    /// <summary>Сглаженный вес походки (0 — покой, 1 — шаг, до 1.25 — бег).</summary>
    public float MoveBlend { get; internal set; }

    /// <summary>Фаза шага (радианы) для процедурной анимации конечностей.</summary>
    public float WalkPhase { get; internal set; }

    /// <summary>Сколько секунд ещё считать цель движущейся после последнего обновления.</summary>
    public float MovingSeconds { get; internal set; }

    /// <summary>Целевой вес походки, пока цель движется.</summary>
    public float MoveBlendTarget { get; internal set; }

    /// <summary>Идёт ли сейчас проигрывание эмоции.</summary>
    public bool HasAnim => AnimId.Length > 0;
}

/// <summary>
/// Чистая (без Godot) модель кооп-присутствия в хабе станции: валидация входящих снимков,
/// нормализация ника/координат/рыскания, плавная интерполяция и затухание эмоций.
/// </summary>
/// <remarks>
/// <para>
/// Координаты — локальные координаты станции (метры), те же, что отдаёт <c>StationHubView.LocalPlayerPosition</c>.
/// Рыскание — в радианах в той же конвенции, что поворот модели игрока (<c>Rotation.Y</c>).
/// </para>
/// <para>
/// Класс детерминирован: не использует системное время и ГПСЧ; <see cref="Advance"/> зависит только
/// от переданного <c>dt</c>. Некорректные пакеты (NaN/Infinity) игнорируются и не ломают уже
/// известное состояние игрока; координаты за пределами станции мягко зажимаются в допустимый бокс.
/// </para>
/// </remarks>
public sealed class HubPresenceRoster
{
    /// <summary>Минимальная координата X (левый борт станции с запасом).</summary>
    public const float MinX = -20.0f;

    /// <summary>Максимальная координата X (правый борт станции с запасом).</summary>
    public const float MaxX = 22.0f;

    /// <summary>Минимальная высота Y (чуть ниже пола).</summary>
    public const float MinY = -2.0f;

    /// <summary>Максимальная высота Y (под потолком с запасом).</summary>
    public const float MaxY = 8.0f;

    /// <summary>Минимальная координата Z.</summary>
    public const float MinZ = -12.0f;

    /// <summary>Максимальная координата Z.</summary>
    public const float MaxZ = 20.0f;

    /// <summary>Максимальная длина ника в символах.</summary>
    public const int MaxNameLength = 18;

    /// <summary>Скачок цели больше этого расстояния считается телепортом (сглаживание сбрасывается), метры.</summary>
    public const float TeleportDistance = 3.0f;

    /// <summary>Скорость экспоненциального сглаживания позиции, 1/с.</summary>
    public const float PositionSmoothing = 12.0f;

    /// <summary>Скорость экспоненциального сглаживания рыскания, 1/с.</summary>
    public const float YawSmoothing = 14.0f;

    /// <summary>Сколько секунд после обновления цели персонаж ещё считается идущим.</summary>
    public const float MoveHoldSeconds = 0.32f;

    /// <summary>Опорная скорость шага для фазы конечностей, м/с.</summary>
    public const float WalkSpeedReference = 3.1f;

    /// <summary>Множитель скорости фазы шага (как у локального игрока).</summary>
    public const float WalkPhaseRate = 3.4f;

    private const float MaxAdvanceDelta = 0.1f;
    private const float MoveEpsilonMeters = 0.015f;
    private const float SprintStepMeters = 0.28f;
    private const float MoveBlendDecay = 12.0f;

    private readonly Dictionary<int, HubPresenceAvatar> _players = new();

    /// <summary>Количество удалённых игроков в ростере.</summary>
    public int Count => _players.Count;

    /// <summary>Текущие записи удалённых игроков (только чтение для рендера и тестов).</summary>
    public IReadOnlyDictionary<int, HubPresenceAvatar> Players => _players;

    /// <summary>Содержит ли ростер игрока с указанным id.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public bool Contains(int playerId) => _players.ContainsKey(playerId);

    /// <summary>
    /// Принимает/обновляет снимок удалённого игрока. Новый игрок появляется сразу в целевой точке;
    /// существующий плавно едет к новой цели (телепорт при скачке &gt; <see cref="TeleportDistance"/>).
    /// </summary>
    /// <param name="sample">Входящий снимок; нефинитные координаты/рыскание отклоняются.</param>
    /// <param name="avatar">Итоговое состояние игрока (или <see langword="null"/>, если снимок отклонён).</param>
    /// <returns><see langword="true"/>, если снимок принят.</returns>
    public bool Upsert(HubPresenceSample sample, out HubPresenceAvatar? avatar)
    {
        avatar = null;
        if (!IsFinite(sample.X) || !IsFinite(sample.Y) || !IsFinite(sample.Z) || !IsFinite(sample.Yaw))
        {
            return false;
        }

        float x = Math.Clamp(sample.X, MinX, MaxX);
        float y = Math.Clamp(sample.Y, MinY, MaxY);
        float z = Math.Clamp(sample.Z, MinZ, MaxZ);
        float yaw = NormalizeYaw(sample.Yaw);
        string name = NormalizeName(sample.Name, sample.PlayerId);
        string anim = NormalizeAnim(sample.Anim);

        if (!_players.TryGetValue(sample.PlayerId, out HubPresenceAvatar? state))
        {
            state = new HubPresenceAvatar(sample.PlayerId)
            {
                Name = name,
                TargetX = x,
                TargetY = y,
                TargetZ = z,
                TargetYaw = yaw,
                X = x,
                Y = y,
                Z = z,
                Yaw = yaw,
            };
            ApplyAnim(state, anim, resetAge: true);
            _players.Add(sample.PlayerId, state);
            avatar = state;
            return true;
        }

        state.Name = name;
        float dx = x - state.TargetX;
        float dz = z - state.TargetZ;
        float step = MathF.Sqrt((dx * dx) + (dz * dz));
        if (step > TeleportDistance)
        {
            // Телепорт/смена комнаты: не тянем модель через полстанции.
            state.X = x;
            state.Y = y;
            state.Z = z;
            state.Yaw = yaw;
            state.MoveBlend = 0.0f;
            state.MovingSeconds = 0.0f;
        }
        else if (step > MoveEpsilonMeters)
        {
            state.MovingSeconds = MoveHoldSeconds;
            state.MoveBlendTarget = step >= SprintStepMeters ? 1.2f : 0.85f;
        }

        state.TargetX = x;
        state.TargetY = y;
        state.TargetZ = z;
        state.TargetYaw = yaw;
        if (anim != state.AnimId)
        {
            ApplyAnim(state, anim, resetAge: true);
        }

        avatar = state;
        return true;
    }

    /// <summary>Удаляет игрока из ростера (выход из игры/комнаты).</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <returns><see langword="true"/>, если игрок был и удалён.</returns>
    public bool Remove(int playerId) => _players.Remove(playerId);

    /// <summary>Очищает ростер (закрытие/перезапуск хаба).</summary>
    public void Clear() => _players.Clear();

    /// <summary>Пробует получить состояние игрока по id.</summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    /// <param name="avatar">Найденное состояние или <see langword="null"/>.</param>
    public bool TryGet(int playerId, out HubPresenceAvatar? avatar)
    {
        if (_players.TryGetValue(playerId, out HubPresenceAvatar? found))
        {
            avatar = found;
            return true;
        }

        avatar = null;
        return false;
    }

    /// <summary>
    /// Продвигает интерполяцию позиции/рыскания, походку и таймер эмоций на <paramref name="dt"/> секунд.
    /// </summary>
    /// <param name="dt">Шаг времени в секундах; отрицательные/NaN игнорируются, большие зажимаются до 0.1 с.</param>
    public void Advance(float dt)
    {
        if (!IsFinite(dt) || dt <= 0.0f)
        {
            return;
        }

        dt = Math.Min(dt, MaxAdvanceDelta);
        float posFactor = 1.0f - MathF.Exp(-PositionSmoothing * dt);
        float yawFactor = 1.0f - MathF.Exp(-YawSmoothing * dt);
        float blendFactor = 1.0f - MathF.Exp(-MoveBlendDecay * dt);

        foreach (HubPresenceAvatar state in _players.Values)
        {
            state.X += (state.TargetX - state.X) * posFactor;
            state.Y += (state.TargetY - state.Y) * posFactor;
            state.Z += (state.TargetZ - state.Z) * posFactor;
            state.Yaw = LerpAngle(state.Yaw, state.TargetYaw, yawFactor);

            if (state.MovingSeconds > 0.0f)
            {
                state.MovingSeconds = MathF.Max(0.0f, state.MovingSeconds - dt);
            }

            float targetBlend = state.MovingSeconds > 0.0f ? state.MoveBlendTarget : 0.0f;
            state.MoveBlend += (targetBlend - state.MoveBlend) * blendFactor;
            if (state.MoveBlend < 0.005f && targetBlend <= 0.0f)
            {
                state.MoveBlend = 0.0f;
            }

            state.WalkPhase += state.MoveBlend * WalkSpeedReference * dt * WalkPhaseRate;

            if (state.AnimId.Length > 0)
            {
                state.AnimElapsed += dt;
                if (state.AnimElapsed >= state.AnimDuration)
                {
                    state.AnimId = string.Empty;
                    state.AnimElapsed = 0.0f;
                    state.AnimDuration = 0.0f;
                }
            }
        }
    }

    /// <summary>
    /// Детерминированный индекс окраса «колобка» (1..3) по id игрока; 0 зарезервирован за локальным
    /// игроком (оранжевый скафандр). Разные соседние id получают разные окрасы.
    /// </summary>
    /// <param name="playerId">Идентификатор игрока.</param>
    public static int ColorSlot(int playerId)
    {
        uint id = unchecked((uint)playerId) & 0x7FFFFFFFu;
        return 1 + (int)(id % 3u);
    }

    /// <summary>Заворачивает угол в диапазон (-π; π].</summary>
    /// <param name="angle">Угол в радианах.</param>
    public static float NormalizeYaw(float angle)
    {
        if (!IsFinite(angle))
        {
            return 0.0f;
        }

        float wrapped = angle % MathF.Tau;
        if (wrapped > MathF.PI)
        {
            wrapped -= MathF.Tau;
        }
        else if (wrapped <= -MathF.PI)
        {
            wrapped += MathF.Tau;
        }

        return wrapped;
    }

    private static string NormalizeName(string? raw, int playerId)
    {
        string value = (raw ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            value = $"ПИЛОТ {playerId}";
        }

        return value.Length > MaxNameLength ? value[..MaxNameLength] : value;
    }

    private static string NormalizeAnim(string? raw)
    {
        EmoteDefinition? emote = EmoteCatalog.FindById(raw);
        return emote is null ? string.Empty : emote.Id;
    }

    private static void ApplyAnim(HubPresenceAvatar state, string animId, bool resetAge)
    {
        if (animId.Length == 0)
        {
            state.AnimId = string.Empty;
            state.AnimElapsed = 0.0f;
            state.AnimDuration = 0.0f;
            return;
        }

        EmoteDefinition? emote = EmoteCatalog.FindById(animId);
        if (emote is null)
        {
            state.AnimId = string.Empty;
            state.AnimElapsed = 0.0f;
            state.AnimDuration = 0.0f;
            return;
        }

        state.AnimId = emote.Id;
        state.AnimDuration = (float)Math.Max(0.1, emote.DurationSeconds);
        if (resetAge)
        {
            state.AnimElapsed = 0.0f;
        }
    }

    private static float LerpAngle(float from, float to, float weight)
    {
        float delta = NormalizeYaw(to - from);
        return NormalizeYaw(from + (delta * weight));
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
