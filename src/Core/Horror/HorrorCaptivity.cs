using System;

namespace DarkSpace.Core.Horror;

/// <summary>Результат действия игрока в плену.</summary>
public sealed class HorrorCaptivityOutcome
{
    /// <summary>Создаёт результат действия.</summary>
    /// <param name="action">Действие.</param>
    /// <param name="kind">Итог.</param>
    /// <param name="ended">Закончился ли плен.</param>
    /// <param name="injuries">Полученные травмы (абсолютный флаг состояния).</param>
    /// <param name="lostGearUnits">Потерянные единицы снаряжения.</param>
    /// <param name="lostCredits">Потерянные кредиты.</param>
    /// <param name="fearAdded">Прибавка к стрессу.</param>
    /// <param name="tormentCount">Сколько раз пленители «играли» с жертвой.</param>
    /// <param name="weaknessRevealed">Открыто ли слабое место расы.</param>
    /// <param name="text">Текст для журнала.</param>
    public HorrorCaptivityOutcome(
        HorrorCaptivityAction action,
        HorrorCaptivityOutcomeKind kind,
        bool ended,
        HorrorInjuries injuries,
        int lostGearUnits,
        int lostCredits,
        int fearAdded,
        int tormentCount,
        bool weaknessRevealed,
        string text)
    {
        Action = action;
        Kind = kind;
        Ended = ended;
        Injuries = injuries;
        LostGearUnits = Math.Max(0, lostGearUnits);
        LostCredits = Math.Max(0, lostCredits);
        FearAdded = Math.Clamp(fearAdded, 0, 100);
        TormentCount = Math.Max(0, tormentCount);
        WeaknessRevealed = weaknessRevealed;
        Text = text ?? string.Empty;
    }

    /// <summary>Действие игрока.</summary>
    public HorrorCaptivityAction Action { get; }

    /// <summary>Итог действия.</summary>
    public HorrorCaptivityOutcomeKind Kind { get; }

    /// <summary>Закончился ли плен этим действием.</summary>
    public bool Ended { get; }

    /// <summary>Абсолютный набор травм после действия.</summary>
    public HorrorInjuries Injuries { get; }

    /// <summary>Потерянные единицы снаряжения.</summary>
    public int LostGearUnits { get; }

    /// <summary>Потерянные кредиты.</summary>
    public int LostCredits { get; }

    /// <summary>Прибавка к стрессу 0..100.</summary>
    public int FearAdded { get; }

    /// <summary>Сколько раз пленители «играли» с жертвой.</summary>
    public int TormentCount { get; }

    /// <summary>Открыто ли слабое место расы.</summary>
    public bool WeaknessRevealed { get; }

    /// <summary>Текст для журнала.</summary>
    public string Text { get; }

    /// <summary>Летальный ли исход.</summary>
    public bool IsLethal => Kind == HorrorCaptivityOutcomeKind.Killed;

    /// <summary>Возвращает итог встречи, соответствующий исходу плена.</summary>
    public HorrorEncounterVerdict ToVerdict() => Kind switch
    {
        HorrorCaptivityOutcomeKind.Escaped => HorrorEncounterVerdict.Escaped,
        HorrorCaptivityOutcomeKind.Rescued => HorrorEncounterVerdict.Rescued,
        HorrorCaptivityOutcomeKind.Ransomed => HorrorEncounterVerdict.Ransomed,
        HorrorCaptivityOutcomeKind.Evacuated => HorrorEncounterVerdict.Evacuated,
        HorrorCaptivityOutcomeKind.Killed => HorrorEncounterVerdict.Killed,
        _ => HorrorEncounterVerdict.Captured,
    };

    /// <summary>Возвращает культуронезависимое описание результата.</summary>
    public string Describe() => $"{Kind}: {Text}";
}

/// <summary>
/// Состояние плена: кто держит, где, сколько раз «играли», сколько попыток и какие травмы.
/// </summary>
/// <remarks>
/// Плен — не мгновенная смерть: у игрока всегда есть действия (наблюдать, бежать, выкуп,
/// ждать спасения, эвакуироваться). Летальный исход возможен только при полной интенсивности,
/// включённой летальности и исчерпанных попытках.
/// </remarks>
public sealed class HorrorCaptivity
{
    private readonly HorrorConfig _config;

    /// <summary>Создаёт плен из встречи.</summary>
    /// <param name="id">Идентификатор плена.</param>
    /// <param name="seed">Производный сид.</param>
    /// <param name="encounter">Встреча, которая захватила игрока.</param>
    /// <param name="capturedAtSecond">Игровая секунда захвата.</param>
    internal HorrorCaptivity(ulong id, ulong seed, HorrorEncounter encounter, long capturedAtSecond)
    {
        Id = id;
        Seed = seed;
        EncounterId = encounter.Id;
        Race = encounter.Race;
        RaceId = encounter.Race.Id;
        SiteKey = encounter.SiteKey;
        CapturedAtSecond = Math.Max(0, capturedAtSecond);
        _config = encounter.Config;
        LastOutcome = HorrorCaptivityOutcomeKind.Pending;
    }

    /// <summary>Восстанавливает плен из сохранения.</summary>
    /// <param name="id">Идентификатор плена.</param>
    /// <param name="seed">Производный сид.</param>
    /// <param name="race">Раса.</param>
    /// <param name="siteKey">Ключ места.</param>
    /// <param name="encounterId">Идентификатор встречи.</param>
    /// <param name="capturedAtSecond">Игровая секунда захвата.</param>
    /// <param name="tormentCount">Число «игр».</param>
    /// <param name="failedAttempts">Число провалов.</param>
    /// <param name="injuries">Травмы.</param>
    /// <param name="lostGearUnits">Потерянное снаряжение.</param>
    /// <param name="lostCredits">Потерянные кредиты.</param>
    /// <param name="config">Нормализованные настройки.</param>
    internal HorrorCaptivity(
        ulong id,
        ulong seed,
        HorrorRaceDefinition race,
        ulong siteKey,
        ulong encounterId,
        long capturedAtSecond,
        int tormentCount,
        int failedAttempts,
        HorrorInjuries injuries,
        int lostGearUnits,
        int lostCredits,
        HorrorConfig config)
    {
        Id = id;
        Seed = seed;
        Race = race;
        RaceId = race.Id;
        SiteKey = siteKey;
        EncounterId = encounterId;
        CapturedAtSecond = capturedAtSecond;
        TormentCount = tormentCount;
        FailedAttempts = failedAttempts;
        Injuries = injuries;
        LostGearUnits = lostGearUnits;
        LostCredits = lostCredits;
        _config = config;
        LastOutcome = HorrorCaptivityOutcomeKind.Pending;
    }

    /// <summary>Идентификатор плена.</summary>
    public ulong Id { get; }

    /// <summary>Производный сид плена.</summary>
    public ulong Seed { get; }

    /// <summary>Идентификатор встречи, из которой возник плен.</summary>
    public ulong EncounterId { get; }

    /// <summary>Раса-пленитель.</summary>
    public HorrorRaceDefinition Race { get; }

    /// <summary>Слаг расы-пленителя.</summary>
    public string RaceId { get; }

    /// <summary>Ключ места логова.</summary>
    public ulong SiteKey { get; }

    /// <summary>Игровая секунда захвата.</summary>
    public long CapturedAtSecond { get; }

    /// <summary>Сколько раз пленители «играли» с жертвой.</summary>
    public int TormentCount { get; private set; }

    /// <summary>Сколько попыток закончилось провалом.</summary>
    public int FailedAttempts { get; private set; }

    /// <summary>Накопленные травмы и потери.</summary>
    public HorrorInjuries Injuries { get; private set; }

    /// <summary>Потерянные единицы снаряжения.</summary>
    public int LostGearUnits { get; private set; }

    /// <summary>Потерянные кредиты.</summary>
    public int LostCredits { get; private set; }

    /// <summary>Закончился ли плен.</summary>
    public bool Ended { get; private set; }

    /// <summary>Последний исход.</summary>
    public HorrorCaptivityOutcomeKind LastOutcome { get; private set; }

    /// <summary>Настройки, с которыми создан плен.</summary>
    public HorrorConfig Config => _config;

    /// <summary>Вклад плена в накопленный стресс, 0..100.</summary>
    public int FearContribution => Math.Clamp(10 + (TormentCount * 5), 0, 100);

    /// <summary>Секунда следующей «игры» пленителей.</summary>
    public long NextTormentAtSecond
        => CapturedAtSecond + ((long)(TormentCount + 1) * _config.CaptivityTormentIntervalSeconds);

    /// <summary>Превышен ли лимит времени в плену.</summary>
    /// <param name="nowSeconds">Игровая секунда.</param>
    public bool IsOverdueAt(long nowSeconds)
        => !Ended && nowSeconds - CapturedAtSecond >= _config.CaptivityMaxSeconds;

    internal void AddTorment(int count = 1)
    {
        TormentCount = Math.Clamp(TormentCount + Math.Max(0, count), 0, 1000);
    }

    internal void AddFailure()
    {
        FailedAttempts = Math.Clamp(FailedAttempts + 1, 0, 100);
    }

    internal void AddInjuries(HorrorInjuries injuries)
    {
        Injuries |= injuries;
    }

    internal void AddLosses(int gearUnits, int credits)
    {
        LostGearUnits = Math.Clamp(LostGearUnits + Math.Max(0, gearUnits), 0, 1000);
        LostCredits = Math.Clamp(LostCredits + Math.Max(0, credits), 0, 1000000);
    }

    internal void End(HorrorCaptivityOutcomeKind kind)
    {
        Ended = true;
        LastOutcome = kind;
    }
}

/// <summary>
/// Детерминированные правила плена: побег, выкуп, спасение и аварийная эвакуация.
/// </summary>
/// <remarks>
/// <para>
/// Все броски выводятся из сида плена, идентификатора и номера действия; результат не зависит
/// от часов и культуры. <see cref="HorrorCaptivityAction.Evacuate"/> всегда заканчивает плен
/// с потерями (fail-forward) — это гарантия, что игрок не застрянет и не погибнет «мгновенно».
/// </para>
/// <para>
/// Летальный исход возможен только при <see cref="HorrorConfig.AllowLethalOutcomes"/>,
/// <see cref="HorrorIntensity.Full"/> и исчерпанном лимите провалов.
/// </para>
/// </remarks>
public static class HorrorCaptivityRules
{
    /// <summary>
    /// Выполняет действие игрока в плену и возвращает результат.
    /// </summary>
    /// <param name="captivity">Состояние плена.</param>
    /// <param name="action">Действие игрока.</param>
    /// <param name="config">Настройки; <see langword="null"/> — настройки плена.</param>
    /// <param name="alliesAvailable">Сколько союзников может вмешаться.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="captivity"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если действие неизвестно.</exception>
    /// <exception cref="InvalidOperationException">Если плен уже закончился.</exception>
    public static HorrorCaptivityOutcome Act(
        HorrorCaptivity captivity,
        HorrorCaptivityAction action,
        HorrorConfig? config = null,
        int alliesAvailable = 0)
    {
        ArgumentNullException.ThrowIfNull(captivity);
        if (!Enum.IsDefined(typeof(HorrorCaptivityAction), action))
        {
            throw new ArgumentOutOfRangeException(nameof(action), action, "Неизвестное действие в плену.");
        }

        if (captivity.Ended)
        {
            throw new InvalidOperationException("Плен уже закончился.");
        }

        HorrorConfig cfg = (config ?? captivity.Config).Normalize();
        long attempt = captivity.TormentCount + (long)captivity.FailedAttempts;
        ulong actionSeed = HorrorSeeds.For(
            captivity.Seed,
            HorrorDomain.Captivity,
            captivity.Id,
            HorrorSeeds.PurposeCaptivityRoll,
            ((int)action * 100L) + attempt);
        int roll = HorrorSeeds.Permille(actionSeed);
        int secondRoll = HorrorSeeds.Permille(HorrorSeeds.Mix(actionSeed ^ 0x5DEECE66DUL));

        return action switch
        {
            HorrorCaptivityAction.Observe => Observe(captivity, roll),
            HorrorCaptivityAction.Escape => Escape(captivity, cfg, roll, secondRoll),
            HorrorCaptivityAction.Ransom => Ransom(captivity, cfg, roll, secondRoll),
            HorrorCaptivityAction.Rescue => Rescue(captivity, cfg, roll, Math.Max(0, alliesAvailable)),
            HorrorCaptivityAction.Evacuate => Evacuate(captivity, roll, secondRoll, " маяк сработал, и тебя вытащили почти без тебя."),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Неизвестное действие в плену."),
        };
    }

    /// <summary>
    /// Принудительная эвакуация по истечении времени в плену (fail-forward).
    /// </summary>
    /// <param name="captivity">Состояние плена.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="captivity"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если плен уже закончился.</exception>
    public static HorrorCaptivityOutcome ForceFailForward(HorrorCaptivity captivity)
    {
        ArgumentNullException.ThrowIfNull(captivity);
        if (captivity.Ended)
        {
            throw new InvalidOperationException("Плен уже закончился.");
        }

        ulong seed = HorrorSeeds.For(
            captivity.Seed,
            HorrorDomain.Captivity,
            captivity.Id,
            HorrorSeeds.PurposeCaptivityRoll,
            900);
        int roll = HorrorSeeds.Permille(seed);
        int secondRoll = HorrorSeeds.Permille(HorrorSeeds.Mix(seed ^ 0x5DEECE66DUL));
        return Evacuate(captivity, roll, secondRoll, " прошло слишком много времени; остатки сигнала вывели спасателей.");
    }

    private static HorrorCaptivityOutcome Observe(HorrorCaptivity captivity, int roll)
    {
        captivity.AddTorment();
        captivity.AddInjuries(HorrorInjuries.FearTrauma);
        bool revealed = roll < 300;
        return new HorrorCaptivityOutcome(
            HorrorCaptivityAction.Observe,
            HorrorCaptivityOutcomeKind.StillCaptive,
            false,
            captivity.Injuries,
            0,
            0,
            8,
            captivity.TormentCount,
            revealed,
            revealed
                ? "Ты запомнил, чего оно боится. Теперь главное — дожить до применения."
                : "Оно заставляет смотреть и слушать. Ты запоминаешь слишком много.");
    }

    private static HorrorCaptivityOutcome Escape(
        HorrorCaptivity captivity,
        HorrorConfig config,
        int roll,
        int secondRoll)
    {
        int chance = Math.Clamp(
            captivity.Race.EscapeBaseChancePermille + config.EscapeBonusPermille - (captivity.FailedAttempts * 50),
            0,
            900);

        if (roll < chance)
        {
            captivity.AddInjuries(HorrorInjuries.Wounds | HorrorInjuries.FearTrauma);
            captivity.End(HorrorCaptivityOutcomeKind.Escaped);
            return new HorrorCaptivityOutcome(
                HorrorCaptivityAction.Escape,
                HorrorCaptivityOutcomeKind.Escaped,
                true,
                captivity.Injuries,
                0,
                0,
                12,
                captivity.TormentCount,
                false,
                "Ты вырвался, пока оно считало. Ноги помнят дорогу лучше тебя.");
        }

        captivity.AddFailure();
        captivity.AddTorment();
        captivity.AddInjuries(HorrorInjuries.Wounds);

        bool lethal = config.AllowLethalOutcomes
            && config.Intensity == HorrorIntensity.Full
            && captivity.FailedAttempts >= config.MaxFailedAttemptsBeforeDeath
            && secondRoll < captivity.Race.KillAppetitePermille;

        if (lethal)
        {
            captivity.End(HorrorCaptivityOutcomeKind.Killed);
            return new HorrorCaptivityOutcome(
                HorrorCaptivityAction.Escape,
                HorrorCaptivityOutcomeKind.Killed,
                true,
                captivity.Injuries | HorrorInjuries.FearTrauma,
                0,
                0,
                100,
                captivity.TormentCount,
                false,
                "Последняя попытка не удалась. В журнале останется запись, а не ты.");
        }

        return new HorrorCaptivityOutcome(
            HorrorCaptivityAction.Escape,
            HorrorCaptivityOutcomeKind.StillCaptive,
            false,
            captivity.Injuries,
            0,
            0,
            18,
            captivity.TormentCount,
            false,
            "Тебя вернули. Оно не злится — оно ведёт учёт.");
    }

    private static HorrorCaptivityOutcome Ransom(
        HorrorCaptivity captivity,
        HorrorConfig config,
        int roll,
        int secondRoll)
    {
        if (captivity.Race.RansomInterestPermille <= 0)
        {
            captivity.AddTorment();
            return new HorrorCaptivityOutcome(
                HorrorCaptivityAction.Ransom,
                HorrorCaptivityOutcomeKind.StillCaptive,
                false,
                captivity.Injuries,
                0,
                0,
                10,
                captivity.TormentCount,
                false,
                "Выкуп не берут. Похоже, ты уже включён в смету как расход.");
        }

        int cost = 100 + (secondRoll % 400);
        if (roll < captivity.Race.RansomInterestPermille)
        {
            captivity.AddLosses(0, cost);
            captivity.AddInjuries(HorrorInjuries.LostCredits);
            bool betrayed = secondRoll < config.RansomBetrayalPermille;
            if (betrayed)
            {
                captivity.AddInjuries(HorrorInjuries.Marked);
            }

            captivity.End(HorrorCaptivityOutcomeKind.Ransomed);
            return new HorrorCaptivityOutcome(
                HorrorCaptivityAction.Ransom,
                HorrorCaptivityOutcomeKind.Ransomed,
                true,
                captivity.Injuries,
                0,
                captivity.LostCredits,
                6,
                captivity.TormentCount,
                false,
                betrayed
                    ? "Тебя отпустили за выкуп и запомнили. Это не считалось услугой."
                    : "Тебя отпустили за выкуп. Счёт был честным, условия — нет.");
        }

        captivity.AddLosses(0, cost / 2);
        captivity.AddInjuries(HorrorInjuries.LostCredits);
        captivity.AddTorment();
        return new HorrorCaptivityOutcome(
            HorrorCaptivityAction.Ransom,
            HorrorCaptivityOutcomeKind.StillCaptive,
            false,
            captivity.Injuries,
            0,
            captivity.LostCredits,
            8,
            captivity.TormentCount,
            false,
            "Аванс взяли, торг отложили. Аванс, разумеется, невозвратный.");
    }

    private static HorrorCaptivityOutcome Rescue(
        HorrorCaptivity captivity,
        HorrorConfig config,
        int roll,
        int alliesAvailable)
    {
        int chance = Math.Clamp(
            config.RescueBaseChancePermille + (alliesAvailable * config.AllyRescueBonusPermille),
            0,
            1000);

        if (roll < chance)
        {
            captivity.AddInjuries(HorrorInjuries.Wounds);
            captivity.End(HorrorCaptivityOutcomeKind.Rescued);
            return new HorrorCaptivityOutcome(
                HorrorCaptivityAction.Rescue,
                HorrorCaptivityOutcomeKind.Rescued,
                true,
                captivity.Injuries,
                0,
                0,
                6,
                captivity.TormentCount,
                false,
                alliesAvailable > 0
                    ? "Союзники ворвались в логово. Кто-то из них теперь тоже в отчёте."
                    : "Патруль Ордена проходил мимо. Ему не понравилось то, что он увидел.");
        }

        captivity.AddFailure();
        captivity.AddTorment();
        captivity.AddInjuries(HorrorInjuries.Wounds);
        return new HorrorCaptivityOutcome(
            HorrorCaptivityAction.Rescue,
            HorrorCaptivityOutcomeKind.StillCaptive,
            false,
            captivity.Injuries,
            0,
            0,
            10,
            captivity.TormentCount,
            false,
            "Сигнал ушёл в пустоту. Ответа нет, но ты ещё жив.");
    }

    private static HorrorCaptivityOutcome Evacuate(
        HorrorCaptivity captivity,
        int roll,
        int secondRoll,
        string suffix)
    {
        int gear = 1 + (roll % 3);
        int credits = 50 + (secondRoll % 200);
        captivity.AddLosses(gear, credits);
        captivity.AddInjuries(
            HorrorInjuries.Wounds
            | HorrorInjuries.FearTrauma
            | HorrorInjuries.LostGear
            | HorrorInjuries.LostCredits);
        captivity.End(HorrorCaptivityOutcomeKind.Evacuated);

        return new HorrorCaptivityOutcome(
            HorrorCaptivityAction.Evacuate,
            HorrorCaptivityOutcomeKind.Evacuated,
            true,
            captivity.Injuries,
            gear,
            credits,
            15,
            captivity.TormentCount,
            false,
            "Ты жив. Снаряжение — нет:" + suffix);
    }
}