using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Npc.Sleep;

/// <summary>Профиль роли для расписания сна: окно, место, длительность и чувствительность.</summary>
/// <param name="Role">Роль.</param>
/// <param name="DefaultLocation">Где обычно спит эта роль.</param>
/// <param name="WindowStartSecond">Начало окна сна в секундах от полуночи [0; 86400).</param>
/// <param name="WindowEndSecond">Конец окна сна в секундах от полуночи [0; 86400).</param>
/// <param name="BaseDurationSeconds">Базовая длительность сна, игровые секунды.</param>
/// <param name="GrumpinessSensitivity01">Чувствительность к недовольству (0.7…1.25).</param>
/// <param name="RefusalChancePermille">Базовый шанс отказа проснуться при интерактивном пробуждении (‰).</param>
public sealed record SleepRoleProfile(
    SleepRole Role,
    SleepLocationKind DefaultLocation,
    int WindowStartSecond,
    int WindowEndSecond,
    int BaseDurationSeconds,
    float GrumpinessSensitivity01,
    int RefusalChancePermille);

/// <summary>Вердикт расписания на конкретную игровую секунду.</summary>
/// <param name="ShouldSleep">Пора ли спать (окно роли или сильная усталость).</param>
/// <param name="InScheduledWindow">Попадает ли секунда в окно сна роли.</param>
/// <param name="LocalSecondOfDay">Секунда от полуночи [0; 86400).</param>
/// <param name="DayIndex">Номер игровых суток.</param>
/// <param name="Fatigued">Усталость ниже порога — спать нужно независимо от окна.</param>
/// <param name="EffectiveWindowStart">Начало окна с детерминированным джиттером, секунда от полуночи.</param>
/// <param name="EffectiveWindowEnd">Конец окна с детерминированным джиттером, секунда от полуночи.</param>
public readonly record struct SleepScheduleVerdict(
    bool ShouldSleep,
    bool InScheduledWindow,
    int LocalSecondOfDay,
    long DayIndex,
    bool Fatigued,
    int EffectiveWindowStart,
    int EffectiveWindowEnd);

/// <summary>
/// Расписание сна NPC: ночные/сменные окна по ролям, усталость, детерминированный джиттер
/// и производные пороги. Чистые функции без системных часов.
/// </summary>
public static class NpcSleepSchedule
{
    /// <summary>Длина игровых суток, секунды.</summary>
    public const long DayLengthSeconds = 86400L;

    /// <summary>Порог усталости: при энергии ниже этого значения NPC ложится спать вне окна.</summary>
    public const float FatigueThreshold01 = 0.25f;

    /// <summary>Порог, ниже которого NPC не ложится по расписанию (уже отдохнул).</summary>
    public const float RestThreshold01 = 0.88f;

    /// <summary>Максимальный детерминированный джиттер границ окна, секунды.</summary>
    public const int ScheduleJitterSeconds = 600;

    /// <summary>Скорость восстановления энергии во сне за игровую секунду (полный сон ≈ 8 ч).</summary>
    public const float SleepRecoveryPerSecond = 1.0f / 28800.0f;

    /// <summary>Скорость расхода энергии при бодрствовании за игровую секунду (полный запас ≈ 16 ч).</summary>
    public const float AwakeDrainPerSecond = 1.0f / 57600.0f;

    private static readonly Dictionary<SleepRole, SleepRoleProfile> Profiles = BuildProfiles();

    /// <summary>Все профили ролей в порядке объявления.</summary>
    public static IReadOnlyDictionary<SleepRole, SleepRoleProfile> All => Profiles;

    /// <summary>Возвращает профиль роли (неизвестная роль приводится к <see cref="SleepRole.Worker"/>).</summary>
    /// <param name="role">Роль NPC.</param>
    public static SleepRoleProfile ProfileFor(SleepRole role)
    {
        SleepRole normalized = NormalizeRole(role);
        return Profiles.TryGetValue(normalized, out SleepRoleProfile? profile) ? profile : Profiles[SleepRole.Worker];
    }

    /// <summary>Нормализует роль (неизвестное значение → <see cref="SleepRole.Worker"/>).</summary>
    /// <param name="role">Роль.</param>
    public static SleepRole NormalizeRole(SleepRole role)
        => Enum.IsDefined(role) ? role : SleepRole.Worker;

    /// <summary>Нормализует место сна (неизвестное значение → <see cref="SleepLocationKind.Quarters"/>).</summary>
    /// <param name="location">Место сна.</param>
    public static SleepLocationKind NormalizeLocation(SleepLocationKind location)
        => Enum.IsDefined(location) ? location : SleepLocationKind.Quarters;

    /// <summary>Приводит игровую секунду к секунде от полуночи [0; 86400).</summary>
    /// <param name="gameSecond">Игровые секунды (может быть отрицательной).</param>
    public static int LocalSecondOfDay(long gameSecond)
    {
        long local = gameSecond % DayLengthSeconds;
        if (local < 0)
        {
            local += DayLengthSeconds;
        }

        return (int)local;
    }

    /// <summary>Возвращает номер игровых суток для секунды (с корректным полом для отрицательных).</summary>
    /// <param name="gameSecond">Игровые секунды.</param>
    public static long DayIndex(long gameSecond)
    {
        long day = gameSecond / DayLengthSeconds;
        if (gameSecond < 0 && (gameSecond % DayLengthSeconds) != 0)
        {
            day--;
        }

        return day;
    }

    /// <summary>Попадает ли секунда в окно сна роли (без джиттера).</summary>
    /// <param name="role">Роль.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    public static bool IsInWindow(SleepRole role, long gameSecond)
    {
        SleepRoleProfile profile = ProfileFor(role);
        return IsInWindow(profile.WindowStartSecond, profile.WindowEndSecond, LocalSecondOfDay(gameSecond));
    }

    /// <summary>Проверяет попадание секунды в окно [start; end) с поддержкой перехода через полночь.</summary>
    /// <param name="startSecond">Начало окна от полуночи.</param>
    /// <param name="endSecond">Конец окна от полуночи.</param>
    /// <param name="localSecond">Секунда от полуночи.</param>
    public static bool IsInWindow(int startSecond, int endSecond, int localSecond)
    {
        int start = WrapDay(startSecond);
        int end = WrapDay(endSecond);
        int local = WrapDay(localSecond);
        if (start == end)
        {
            return false;
        }

        return start < end ? local >= start && local < end : local >= start || local < end;
    }

    /// <summary>
    /// Оценивает расписание роли на игровую секунду с детерминированным джиттером от
    /// <c>(root, npcKey, placeSeed, slot, dayIndex)</c>.
    /// </summary>
    /// <param name="role">Роль NPC.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="energy01">Текущая энергия 0…1.</param>
    /// <param name="root">Корневой сид <see cref="SleepSeeds.Root(ulong)"/>.</param>
    /// <param name="npcKey">Ключ NPC.</param>
    /// <param name="placeSeed">Сид станции/города.</param>
    /// <param name="slot">Слот/номер койки.</param>
    public static SleepScheduleVerdict Evaluate(
        SleepRole role,
        long gameSecond,
        float energy01,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot)
    {
        SleepRoleProfile profile = ProfileFor(role);
        int local = LocalSecondOfDay(gameSecond);
        long day = DayIndex(gameSecond);
        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.ScheduleJitter, npcKey, placeSeed, slot, day);
        int jitter = SleepSeeds.Range(hash, -ScheduleJitterSeconds, ScheduleJitterSeconds + 1);
        int start = WrapDay(profile.WindowStartSecond + jitter);
        int end = WrapDay(profile.WindowEndSecond + jitter);
        bool inWindow = IsInWindow(start, end, local);
        float energy = float.IsFinite(energy01) ? Math.Clamp(energy01, 0.0f, 1.0f) : 0.0f;
        bool fatigued = energy <= FatigueThreshold01;
        bool shouldSleep = (inWindow && energy < RestThreshold01) || fatigued;
        return new SleepScheduleVerdict(shouldSleep, inWindow, local, day, fatigued, start, end);
    }

    /// <summary>Детерминированная длительность сна для слота/суток (база профиля ± 20 минут).</summary>
    /// <param name="role">Роль.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="npcKey">Ключ NPC.</param>
    /// <param name="placeSeed">Сид места.</param>
    /// <param name="slot">Слот.</param>
    /// <param name="dayIndex">Номер суток начала сна.</param>
    public static int SleepDurationSeconds(
        SleepRole role,
        ulong root,
        ulong npcKey,
        ulong placeSeed,
        long slot,
        long dayIndex)
    {
        SleepRoleProfile profile = ProfileFor(role);
        ulong hash = SleepSeeds.For(root, SleepSeedPurpose.ScheduleJitter, npcKey, placeSeed, slot, dayIndex + 1);
        int offset = SleepSeeds.Range(hash, -1200, 1201);
        int min = Math.Min(profile.BaseDurationSeconds, 1800);
        int max = profile.BaseDurationSeconds + 5400;
        return Math.Clamp(profile.BaseDurationSeconds + offset, min, max);
    }

    /// <summary>Применяет шаг энергии за <paramref name="elapsedSeconds"/> секунд.</summary>
    /// <param name="energy01">Текущая энергия.</param>
    /// <param name="elapsedSeconds">Прошедшие игровые секунды.</param>
    /// <param name="sleeping">Спит ли NPC (восстановление вместо расхода).</param>
    public static float AdvanceEnergy(float energy01, double elapsedSeconds, bool sleeping)
    {
        if (!float.IsFinite(energy01))
        {
            return 0.0f;
        }

        float energy = Math.Clamp(energy01, 0.0f, 1.0f);
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds <= 0.0)
        {
            return energy;
        }

        double clamped = Math.Min(elapsedSeconds, (double)DayLengthSeconds * 7.0);
        double next = sleeping
            ? energy + (clamped * SleepRecoveryPerSecond)
            : energy - (clamped * AwakeDrainPerSecond);
        return (float)Math.Clamp(next, 0.0, 1.0);
    }

    /// <summary>Определяет полосу недовольства по значению 0…1.</summary>
    /// <param name="grumpiness01">Недовольство 0…1.</param>
    public static GrumpinessBand BandFor(float grumpiness01)
    {
        float value = float.IsFinite(grumpiness01) ? Math.Clamp(grumpiness01, 0.0f, 1.0f) : 0.0f;
        if (value < 0.15f)
        {
            return GrumpinessBand.Calm;
        }

        if (value < 0.35f)
        {
            return GrumpinessBand.SlightlyGrumpy;
        }

        return value < 0.65f ? GrumpinessBand.Grumpy : GrumpinessBand.VeryGrumpy;
    }

    private static int WrapDay(int second)
    {
        int local = second % (int)DayLengthSeconds;
        if (local < 0)
        {
            local += (int)DayLengthSeconds;
        }

        return local;
    }

    private static Dictionary<SleepRole, SleepRoleProfile> BuildProfiles()
    {
        // Окна заданы в секундах от полуночи; ночные смены пересекают полночь.
        return new Dictionary<SleepRole, SleepRoleProfile>
        {
            [SleepRole.Worker] = new(SleepRole.Worker, SleepLocationKind.Quarters, 22 * 3600, 6 * 3600, 8 * 3600, 1.0f, 80),
            [SleepRole.Clerk] = new(SleepRole.Clerk, SleepLocationKind.Cabin, 23 * 3600, 7 * 3600, 8 * 3600, 0.95f, 70),
            [SleepRole.Monk] = new(SleepRole.Monk, SleepLocationKind.Cabin, 21 * 3600 + 1800, 4 * 3600 + 1800, 7 * 3600, 0.9f, 60),
            [SleepRole.Bartender] = new(SleepRole.Bartender, SleepLocationKind.Quarters, 2 * 3600, 10 * 3600, 8 * 3600, 1.15f, 100),
            [SleepRole.Engineer] = new(SleepRole.Engineer, SleepLocationKind.Post, 1 * 3600, 7 * 3600, 6 * 3600, 1.05f, 60),
            [SleepRole.Passenger] = new(SleepRole.Passenger, SleepLocationKind.Bench, 23 * 3600, 6 * 3600, 7 * 3600, 1.1f, 110),
            [SleepRole.Guard] = new(SleepRole.Guard, SleepLocationKind.Post, 8 * 3600, 14 * 3600, 6 * 3600, 0.8f, 40),
            [SleepRole.Medic] = new(SleepRole.Medic, SleepLocationKind.Cabin, 22 * 3600 + 1800, 6 * 3600 + 1800, 8 * 3600, 0.95f, 50),
            [SleepRole.Pilot] = new(SleepRole.Pilot, SleepLocationKind.Cabin, 23 * 3600 + 1800, 5 * 3600 + 1800, 6 * 3600, 0.9f, 60),
            [SleepRole.Pet] = new(SleepRole.Pet, SleepLocationKind.Bench, 20 * 3600, 8 * 3600, 12 * 3600, 1.2f, 120),
        };
    }
}
