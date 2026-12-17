using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Npc.Sleep;

/// <summary>Запрос на пробуждение спящего NPC.</summary>
public sealed record WakeRequest
{
    /// <summary>Идентификатор спящего NPC.</summary>
    public string NpcId { get; init; } = string.Empty;

    /// <summary>Способ пробуждения.</summary>
    public WakeMethod Method { get; init; } = WakeMethod.Interactive;

    /// <summary>Игровая секунда запроса.</summary>
    public long GameSecond { get; init; }

    /// <summary>Пиковая громкость 0…1 (для микрофона/крика; для остальных способов не используется).</summary>
    public float Volume01 { get; init; }

    /// <summary>Длительность крика/шума, секунды (для микрофона).</summary>
    public float DurationSeconds { get; init; }

    /// <summary>Кто будит (игрок, сосед, сирена и т.п.).</summary>
    public string ActorId { get; init; } = "player";
}

/// <summary>Результат попытки разбудить NPC со всеми последствиями как данными.</summary>
public sealed record WakeResult
{
    /// <summary>Идентификатор NPC.</summary>
    public string NpcId { get; init; } = string.Empty;

    /// <summary>Имя NPC для отображения.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Исход.</summary>
    public WakeOutcome Outcome { get; init; }

    /// <summary>Использованный способ.</summary>
    public WakeMethod Method { get; init; }

    /// <summary>Игровая секунда оценки.</summary>
    public long GameSecond { get; init; }

    /// <summary>Прирост недовольства 0…1 (неотрицательный).</summary>
    public float GrumpinessDelta01 { get; init; }

    /// <summary>Недовольство после попытки 0…1.</summary>
    public float GrumpinessAfter01 { get; init; }

    /// <summary>Полоса недовольства после попытки.</summary>
    public GrumpinessBand Band { get; init; } = GrumpinessBand.Calm;

    /// <summary>Предлагаемое настроение NPC (без агрессии: Tired/Wary/Calm).</summary>
    public NpcMood Mood { get; init; } = NpcMood.Tired;

    /// <summary>Изменение отношения к игроку (отрицательное при недовольстве).</summary>
    public int RelationDelta { get; init; }

    /// <summary>Надбавка к ценам у NPC в ‰ (0…150, «чуть хуже цены»).</summary>
    public int PricePenaltyPermille { get; init; }

    /// <summary>Снижение качества сервиса в ‰ (0…250).</summary>
    public int ServiceQualityPenaltyPermille { get; init; }

    /// <summary>Сколько секунд действует кулдаун (0 — нет).</summary>
    public int CooldownSeconds { get; init; }

    /// <summary>Основная реплика NPC.</summary>
    public string MainLine { get; init; } = string.Empty;

    /// <summary>Дополнительная реплика (может быть пустой).</summary>
    public string FollowUpLine { get; init; } = string.Empty;

    /// <summary>Тост/уведомление HUD.</summary>
    public string ToastText { get; init; } = string.Empty;

    /// <summary>Запись дневника.</summary>
    public SleepDiaryEntry? DiaryEntry { get; init; }

    /// <summary>Заготовка для СМИ/ленты станции.</summary>
    public SleepMediaHook? Media { get; init; }

    /// <summary>TTS-хук (данные для адаптера озвучки).</summary>
    public SleepTtsHook? Tts { get; init; }

    /// <summary>Markov-хук (данные для адаптера реплик).</summary>
    public SleepMarkovHook? Markov { get; init; }

    /// <summary>Достижение, если событие его открывает.</summary>
    public SleepAchievementHook? Achievement { get; init; }

    /// <summary>Реплики разбуженных соседей/охраны/питомцев.</summary>
    public IReadOnlyList<string> NeighborLines { get; init; } = Array.Empty<string>();

    /// <summary>Идентификаторы соседей, разбуженных цепочкой.</summary>
    public IReadOnlyList<string> NeighborsWoken { get; init; } = Array.Empty<string>();

    /// <summary>Была ли уведомлена охрана (сирена/толчок/разбужен охранник).</summary>
    public bool GuardNotified { get; init; }

    /// <summary>Отреагировал ли питомец.</summary>
    public bool PetReacted { get; init; }

    /// <summary>Короткое машинное описание для логов/тестов.</summary>
    public string Summary => $"{Outcome}:{NpcId}:{Method}:grump={GrumpinessAfter01:0.00}";
}

/// <summary>Результат социального действия (извинение/угощение/дать поспать).</summary>
public sealed record SleepSocialResult
{
    /// <summary>Идентификатор NPC.</summary>
    public string NpcId { get; init; } = string.Empty;

    /// <summary>Принято ли действие.</summary>
    public bool Accepted { get; init; }

    /// <summary>Действие.</summary>
    public SleepSocialAction Action { get; init; }

    /// <summary>Игровая секунда.</summary>
    public long GameSecond { get; init; }

    /// <summary>Изменение недовольства (обычно отрицательное).</summary>
    public float GrumpinessDelta01 { get; init; }

    /// <summary>Недовольство после действия.</summary>
    public float GrumpinessAfter01 { get; init; }

    /// <summary>Полоса недовольства после действия.</summary>
    public GrumpinessBand Band { get; init; }

    /// <summary>Изменение отношения к игроку.</summary>
    public int RelationDelta { get; init; }

    /// <summary>Состояние сна после действия.</summary>
    public NpcSleepStateKind State { get; init; }

    /// <summary>Реплика NPC.</summary>
    public string Line { get; init; } = string.Empty;

    /// <summary>Тост HUD.</summary>
    public string ToastText { get; init; } = string.Empty;

    /// <summary>Кулдаун повторного социального действия, секунды.</summary>
    public int CooldownSeconds { get; init; }

    /// <summary>TTS-хук.</summary>
    public SleepTtsHook? Tts { get; init; }

    /// <summary>Markov-хук.</summary>
    public SleepMarkovHook? Markov { get; init; }

    /// <summary>Достижение, если действие его открывает.</summary>
    public SleepAchievementHook? Achievement { get; init; }
}

/// <summary>
/// Чистая логика пробуждения: исходы, недовольство, последствия, кулдауны, лимиты
/// и социальные действия. Не мутирует запись в <see cref="Evaluate"/>; применение —
/// через <see cref="Apply"/> или <see cref="NpcSleepSimulation"/>.
/// </summary>
public static class WakeService
{
    /// <summary>Кулдаун повторного пробуждения после успешного/отказного исхода, секунды.</summary>
    public const int WakeCooldownSeconds = 25;

    /// <summary>Кулдаун после отказа проснуться, секунды.</summary>
    public const int RefusalCooldownSeconds = 12;

    /// <summary>Кулдаун социального действия, секунды.</summary>
    public const int SocialCooldownSeconds = 18;

    /// <summary>Максимум пробуждений одного NPC за игровые сутки.</summary>
    public const int MaxWakesPerDay = 6;

    /// <summary>Окно «повторных» пробуждений для дополнительного недовольства, секунды.</summary>
    public const int RepeatWindowSeconds = 300;

    /// <summary>Порог, с которого NPC считается недовольным (Grumpy), 0…1.</summary>
    public const float GrumpyThreshold01 = 0.15f;

    /// <summary>Порог, при котором вежливое пробуждение тоже делает NPC ворчливым.</summary>
    public const float AlreadyGrumpyThreshold01 = 0.45f;

    /// <summary>Базовый прирост недовольства для интерактивного пробуждения.</summary>
    public const float InteractiveDelta01 = 0.12f;

    /// <summary>Базовый прирост недовольства для крика в микрофон.</summary>
    public const float ShoutDelta01 = 0.32f;

    /// <summary>Базовый прирост недовольства для резкого шума.</summary>
    public const float LoudNoiseDelta01 = 0.36f;

    /// <summary>Базовый прирост недовольства для сирены.</summary>
    public const float SirenDelta01 = 0.45f;

    /// <summary>Базовый прирост недовольства для толчка.</summary>
    public const float ShoveDelta01 = 0.40f;

    /// <summary>Базовый прирост недовольства для цепочки соседей.</summary>
    public const float NeighborDelta01 = 0.22f;

    /// <summary>Максимальный прирост недовольства за одну попытку.</summary>
    public const float MaxDelta01 = 0.55f;

    /// <summary>Максимальная надбавка к ценам, ‰.</summary>
    public const int MaxPricePenaltyPermille = 150;

    /// <summary>Максимальное снижение качества сервиса, ‰.</summary>
    public const int MaxServicePenaltyPermille = 250;

    /// <summary>
    /// Оценивает попытку пробуждения без изменения записи.
    /// </summary>
    /// <param name="record">Запись NPC.</param>
    /// <param name="request">Запрос.</param>
    /// <param name="root">Корневой сид <see cref="SleepSeeds.Root(ulong)"/>.</param>
    /// <param name="placeSeed">Сид станции/города.</param>
    /// <param name="thresholds">Пороги крика (по умолчанию <see cref="ShoutThresholds.Default"/>).</param>
    public static WakeResult Evaluate(
        NpcSleepRecord record,
        WakeRequest request,
        ulong root,
        ulong placeSeed,
        ShoutThresholds? thresholds = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(request);

        long second = Math.Max(request.GameSecond, record.LastUpdatedSecond);
        ulong npcKey = SleepSeeds.NpcKey(record.NpcId);
        WakeMethod method = request.Method;
        if (!Enum.IsDefined(method))
        {
            return Build(record, request, second, WakeOutcome.Invalid, method, 0.0f, 0.0f, 0, Array.Empty<string>(), root, placeSeed);
        }

        if (record.State is not (NpcSleepStateKind.Sleeping or NpcSleepStateKind.ReturningToSleep))
        {
            return Build(record, request, second, WakeOutcome.NotSleeping, method, 0.0f, record.Grumpiness01, 0, Array.Empty<string>(), root, placeSeed);
        }

        if (second < record.CooldownUntilSecond)
        {
            int remaining = (int)Math.Clamp(record.CooldownUntilSecond - second, 1L, int.MaxValue);
            return Build(record, request, second, WakeOutcome.Cooldown, method, 0.0f, record.Grumpiness01, remaining, Array.Empty<string>(), root, placeSeed);
        }

        long day = NpcSleepSchedule.DayIndex(second);
        int wakesToday = record.WakeDayIndex == day ? record.WakesToday : 0;
        if (wakesToday >= MaxWakesPerDay)
        {
            return Build(record, request, second, WakeOutcome.LimitReached, method, 0.0f, record.Grumpiness01, 0, Array.Empty<string>(), root, placeSeed);
        }

        if (method == WakeMethod.MicrophoneShout)
        {
            ShoutThresholds limits = thresholds ?? ShoutThresholds.Default;
            float volume = float.IsFinite(request.Volume01) ? Math.Clamp(request.Volume01, 0.0f, 1.0f) : 0.0f;
            float duration = float.IsFinite(request.DurationSeconds) ? Math.Max(0.0f, request.DurationSeconds) : 0.0f;
            if (volume < limits.MinShoutLevel01 || duration < limits.MinShoutDurationSeconds)
            {
                return Build(record, request, second, WakeOutcome.TooQuiet, method, 0.0f, record.Grumpiness01, 0, Array.Empty<string>(), root, placeSeed);
            }
        }

        SleepRoleProfile profile = NpcSleepSchedule.ProfileFor(record.Role);
        if (method == WakeMethod.Interactive)
        {
            ulong hash = SleepSeeds.For(root, SleepSeedPurpose.RefusalRoll, npcKey, placeSeed, record.Slot, second + record.WakeCount);
            int chance = profile.RefusalChancePermille;
            if (record.Energy01 <= NpcSleepSchedule.FatigueThreshold01)
            {
                chance += chance / 2;
            }

            if (SleepSeeds.Permille(hash) < chance)
            {
                return Build(record, request, second, WakeOutcome.Refused, method, 0.0f, record.Grumpiness01, RefusalCooldownSeconds, Array.Empty<string>(), root, placeSeed);
            }
        }

        float sensitivity = float.IsFinite(profile.GrumpinessSensitivity01)
            ? Math.Clamp(profile.GrumpinessSensitivity01, 0.5f, 1.5f)
            : 1.0f;
        float baseDelta = method switch
        {
            WakeMethod.Interactive => InteractiveDelta01,
            WakeMethod.MicrophoneShout => ShoutDelta01,
            WakeMethod.LoudNoise => LoudNoiseDelta01,
            WakeMethod.Siren => SirenDelta01,
            WakeMethod.Shove => ShoveDelta01,
            WakeMethod.NeighborChain => NeighborDelta01,
            _ => InteractiveDelta01,
        };
        float delta = baseDelta * sensitivity;
        if (method == WakeMethod.MicrophoneShout)
        {
            ShoutThresholds limits = thresholds ?? ShoutThresholds.Default;
            float volume = float.IsFinite(request.Volume01) ? Math.Clamp(request.Volume01, 0.0f, 1.0f) : 0.0f;
            float over = Math.Clamp((volume - limits.MinShoutLevel01) / Math.Max(0.01f, 1.0f - limits.MinShoutLevel01), 0.0f, 1.0f);
            delta += 0.08f * over;
        }

        if (record.LastWakeSecond >= 0 && second - record.LastWakeSecond <= RepeatWindowSeconds)
        {
            delta += 0.08f;
        }

        float current = float.IsFinite(record.Grumpiness01) ? Math.Clamp(record.Grumpiness01, 0.0f, 1.0f) : 0.0f;
        float clampedDelta = Math.Clamp(delta, 0.0f, MaxDelta01);
        float after = Math.Clamp(current + clampedDelta, 0.0f, 1.0f);
        bool grumpy = method == WakeMethod.Interactive
            ? after >= AlreadyGrumpyThreshold01 || current >= GrumpyThreshold01
            : after >= GrumpyThreshold01;
        WakeOutcome outcome = grumpy ? WakeOutcome.GrumpyWoken : WakeOutcome.Woken;

        return Build(record, request, second, outcome, method, clampedDelta, after, WakeCooldownSeconds, Array.Empty<string>(), root, placeSeed);
    }

    /// <summary>Применяет результат пробуждения к записи NPC (мутация состояния).</summary>
    /// <param name="record">Запись NPC.</param>
    /// <param name="result">Результат <see cref="Evaluate"/>.</param>
    public static void Apply(NpcSleepRecord record, WakeResult result)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(result);

        long second = result.GameSecond;
        record.Grumpiness01 = float.IsFinite(result.GrumpinessAfter01)
            ? Math.Clamp(result.GrumpinessAfter01, 0.0f, 1.0f)
            : record.Grumpiness01;
        record.LastLine = result.MainLine ?? string.Empty;
        record.LastUpdatedSecond = Math.Max(record.LastUpdatedSecond, second);

        switch (result.Outcome)
        {
            case WakeOutcome.Woken:
            case WakeOutcome.GrumpyWoken:
                record.State = NpcSleepStateKind.Waking;
                record.LastWokenAt = second;
                record.LastWakeSecond = second;
                record.LastMethod = result.Method;
                record.CooldownUntilSecond = second + WakeCooldownSeconds;
                record.WakeCount = Math.Clamp(record.WakeCount + 1, 0, 1_000_000);
                long day = NpcSleepSchedule.DayIndex(second);
                if (record.WakeDayIndex != day)
                {
                    record.WakeDayIndex = day;
                    record.WakesToday = 0;
                }

                record.WakesToday = Math.Clamp(record.WakesToday + 1, 0, 1_000_000);
                record.ReturningUntilSecond = 0;
                break;

            case WakeOutcome.Refused:
                record.RefusalCount = Math.Clamp(record.RefusalCount + 1, 0, 1_000_000);
                record.LastWakeSecond = second;
                record.LastMethod = result.Method;
                record.CooldownUntilSecond = second + Math.Max(1, result.CooldownSeconds);
                break;

            case WakeOutcome.TooQuiet:
                record.LastMethod = result.Method;
                break;
        }
    }

    /// <summary>
    /// Оценивает социальное действие по отношению к разбуженному NPC: извинение, угощение
    /// или просьбу вернуться ко сну. Не мутирует запись.
    /// </summary>
    /// <param name="record">Запись NPC.</param>
    /// <param name="action">Действие.</param>
    /// <param name="gameSecond">Игровая секунда.</param>
    /// <param name="root">Корневой сид.</param>
    /// <param name="placeSeed">Сид места.</param>
    public static SleepSocialResult EvaluateSocial(
        NpcSleepRecord record,
        SleepSocialAction action,
        long gameSecond,
        ulong root,
        ulong placeSeed)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (!Enum.IsDefined(action))
        {
            action = SleepSocialAction.Apology;
        }

        long second = Math.Max(gameSecond, record.LastUpdatedSecond);
        ulong npcKey = SleepSeeds.NpcKey(record.NpcId);
        float current = float.IsFinite(record.Grumpiness01) ? Math.Clamp(record.Grumpiness01, 0.0f, 1.0f) : 0.0f;
        bool asleep = record.State is NpcSleepStateKind.Sleeping or NpcSleepStateKind.ReturningToSleep;
        if (asleep)
        {
            return new SleepSocialResult
            {
                NpcId = record.NpcId,
                Accepted = false,
                Action = action,
                GameSecond = second,
                GrumpinessDelta01 = 0.0f,
                GrumpinessAfter01 = current,
                Band = NpcSleepSchedule.BandFor(current),
                RelationDelta = 0,
                State = record.State,
                Line = "Тс-с-с… я сплю.",
                ToastText = "NPC спит — сначала разбудите.",
                CooldownSeconds = 0,
                Tts = NpcSleepContent.TtsHookFor(record.NpcId, "Тс-с-с… я сплю.", grumpy: false, sleepy: true),
                Markov = NpcSleepContent.MarkovHookFor(WakeOutcome.Refused, WakeMethod.Interactive, SleepSeeds.For(root, SleepSeedPurpose.SocialLine, npcKey, placeSeed, record.Slot, second)),
            };
        }

        if (action == SleepSocialAction.LetSleep && second < record.CooldownUntilSecond)
        {
            int remaining = (int)Math.Clamp(record.CooldownUntilSecond - second, 1L, int.MaxValue);
            return new SleepSocialResult
            {
                NpcId = record.NpcId,
                Accepted = false,
                Action = action,
                GameSecond = second,
                GrumpinessDelta01 = 0.0f,
                GrumpinessAfter01 = current,
                Band = NpcSleepSchedule.BandFor(current),
                RelationDelta = 0,
                State = record.State,
                Line = "Погоди секунду, я ещё не решил…",
                ToastText = "Кулдаун: NPC просит подождать.",
                CooldownSeconds = remaining,
                Tts = NpcSleepContent.TtsHookFor(record.NpcId, "Погоди секунду, я ещё не решил…", grumpy: false, sleepy: true),
                Markov = NpcSleepContent.MarkovHookFor(WakeOutcome.Cooldown, WakeMethod.Interactive, SleepSeeds.For(root, SleepSeedPurpose.SocialLine, npcKey, placeSeed, record.Slot, second)),
            };
        }

        float delta;
        int relation;
        string toast;
        NpcSleepStateKind nextState = record.State;
        switch (action)
        {
            case SleepSocialAction.Treat:
                delta = -Math.Clamp(MathF.Max(0.20f, current * 0.8f), 0.0f, MathF.Min(current, 0.40f));
                relation = 8;
                toast = "NPC угощён: недовольство заметно спало.";
                break;
            case SleepSocialAction.LetSleep:
                delta = -Math.Clamp(current * 0.35f, 0.0f, 0.25f);
                relation = 3;
                nextState = NpcSleepStateKind.ReturningToSleep;
                toast = "NPC возвращается ко сну.";
                break;
            default:
                delta = -Math.Clamp(current * 0.6f, 0.0f, 0.25f);
                relation = 4;
                toast = "Извинения приняты (почти).";
                break;
        }

        float after = Math.Clamp(current + delta, 0.0f, 1.0f);
        string line = NpcSleepContent.SocialLine(action, root, npcKey, placeSeed, record.Slot, second);
        ulong socialHash = SleepSeeds.For(root, SleepSeedPurpose.SocialLine, npcKey, placeSeed, record.Slot, second + 7);
        return new SleepSocialResult
        {
            NpcId = record.NpcId,
            Accepted = true,
            Action = action,
            GameSecond = second,
            GrumpinessDelta01 = delta,
            GrumpinessAfter01 = after,
            Band = NpcSleepSchedule.BandFor(after),
            RelationDelta = relation,
            State = nextState,
            Line = line,
            ToastText = toast,
            CooldownSeconds = SocialCooldownSeconds,
            Tts = NpcSleepContent.TtsHookFor(record.NpcId, line, grumpy: false, sleepy: action == SleepSocialAction.LetSleep),
            Markov = NpcSleepContent.MarkovHookFor(WakeOutcome.Woken, WakeMethod.Interactive, socialHash),
            Achievement = NpcSleepContent.AchievementForSocial(action),
        };
    }

    /// <summary>Применяет социальное действие к записи (мутация состояния).</summary>
    /// <param name="record">Запись NPC.</param>
    /// <param name="result">Результат <see cref="EvaluateSocial"/>.</param>
    /// <param name="root">Корневой сид (для расчёта длительности возврата ко сну).</param>
    /// <param name="placeSeed">Сид места.</param>
    public static void ApplySocial(NpcSleepRecord record, SleepSocialResult result, ulong root, ulong placeSeed)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(result);
        if (!result.Accepted)
        {
            return;
        }

        long second = result.GameSecond;
        record.Grumpiness01 = float.IsFinite(result.GrumpinessAfter01)
            ? Math.Clamp(result.GrumpinessAfter01, 0.0f, 1.0f)
            : record.Grumpiness01;
        record.LastLine = result.Line ?? string.Empty;
        record.LastUpdatedSecond = Math.Max(record.LastUpdatedSecond, second);
        record.CooldownUntilSecond = second + Math.Max(0, result.CooldownSeconds);

        if (result.Action == SleepSocialAction.LetSleep)
        {
            record.State = NpcSleepStateKind.ReturningToSleep;
            record.ReturningUntilSecond = second + (long)NpcSleepSimulation.ReturningDelaySeconds;
            long day = NpcSleepSchedule.DayIndex(second);
            int duration = NpcSleepSchedule.SleepDurationSeconds(record.Role, root, SleepSeeds.NpcKey(record.NpcId), placeSeed, record.Slot, day);
            record.PlannedWakeAt = second + (long)NpcSleepSimulation.ReturningDelaySeconds + Math.Max(1800, duration);
            return;
        }

        if (record.State is NpcSleepStateKind.Waking or NpcSleepStateKind.Woken or NpcSleepStateKind.Grumpy)
        {
            if (record.Grumpiness01 < WakeService.GrumpyThreshold01 && record.State == NpcSleepStateKind.Grumpy)
            {
                record.State = NpcSleepStateKind.Woken;
            }
        }
    }

    private static WakeResult Build(
        NpcSleepRecord record,
        WakeRequest request,
        long second,
        WakeOutcome outcome,
        WakeMethod method,
        float delta,
        float after,
        int cooldown,
        IReadOnlyList<string> neighborLines,
        ulong root,
        ulong placeSeed)
    {
        bool accepted = outcome is WakeOutcome.Woken or WakeOutcome.GrumpyWoken;
        bool grumpy = outcome == WakeOutcome.GrumpyWoken;
        bool sleepy = outcome is WakeOutcome.Refused or WakeOutcome.Cooldown or WakeOutcome.Woken;
        ulong npcKey = SleepSeeds.NpcKey(record.NpcId);
        string name = string.IsNullOrWhiteSpace(record.DisplayName) ? record.NpcId : record.DisplayName;
        string line = NpcSleepContent.WakeLine(record.Role, outcome, method, root, npcKey, placeSeed, record.Slot, second);
        string follow = accepted ? NpcSleepContent.FollowUpLine(outcome, root, npcKey, placeSeed, record.Slot, second) : string.Empty;
        string toast = NpcSleepContent.Toast(outcome, name);
        SleepDiaryEntry diary = NpcSleepContent.DiaryEntry(outcome, method, name, string.Empty, root, npcKey, placeSeed, record.Slot, second);
        SleepMediaHook media = NpcSleepContent.MediaHook(outcome, method, name, root, npcKey, placeSeed, record.Slot, second);
        SleepTtsHook tts = NpcSleepContent.TtsHookFor(record.NpcId, line, grumpy, sleepy);
        SleepMarkovHook markov = NpcSleepContent.MarkovHookFor(outcome, method, SleepSeeds.For(root, SleepSeedPurpose.ToastPick, npcKey, placeSeed, record.Slot, second));
        SleepAchievementHook? achievement = accepted ? NpcSleepContent.AchievementFor(outcome, method, neighborChain: method == WakeMethod.NeighborChain, totalWakes: record.WakeCount + 1) : null;
        float clampedAfter = float.IsFinite(after) ? Math.Clamp(after, 0.0f, 1.0f) : 0.0f;
        return new WakeResult
        {
            NpcId = record.NpcId,
            DisplayName = name,
            Outcome = outcome,
            Method = method,
            GameSecond = second,
            GrumpinessDelta01 = float.IsFinite(delta) ? Math.Clamp(delta, 0.0f, MaxDelta01) : 0.0f,
            GrumpinessAfter01 = clampedAfter,
            Band = NpcSleepSchedule.BandFor(clampedAfter),
            Mood = grumpy ? NpcMood.Wary : sleepy ? NpcMood.Tired : NpcMood.Calm,
            RelationDelta = accepted ? -Math.Max(1, (int)MathF.Round(delta * 40.0f)) : 0,
            PricePenaltyPermille = accepted ? (int)MathF.Round(clampedAfter * MaxPricePenaltyPermille) : 0,
            ServiceQualityPenaltyPermille = accepted ? (int)MathF.Round(clampedAfter * MaxServicePenaltyPermille) : 0,
            CooldownSeconds = cooldown,
            MainLine = line,
            FollowUpLine = follow,
            ToastText = toast,
            DiaryEntry = diary,
            Media = media,
            Tts = tts,
            Markov = markov,
            Achievement = achievement,
            NeighborLines = neighborLines,
        };
    }
}
