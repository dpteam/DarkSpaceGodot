using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Data.Save;

/// <summary>Почему «Архитектор спас»: какая опасность только началась.</summary>
public enum SpontaneousSaveCause
{
    /// <summary>Опасности нет (или она продолжается с прошлого кадра).</summary>
    None,

    /// <summary>Началась погоня/розыск.</summary>
    Pursuit,

    /// <summary>Здоровье пилота/корпуса просело до опасного порога (ещё до критического).</summary>
    HullCritical,

    /// <summary>Посадка завершилась на опасном мире (токсичном, вулканическом, радиоактивном).</summary>
    DangerousLanding,

    /// <summary>Пилот вышел на поверхность и сразу попал в опасную вылазку (здоровье/кислород).</summary>
    ExpeditionDistress,

    /// <summary>Начался бой (задел: боя в игре пока нет, флаг передаёт вызывающий).</summary>
    Combat,
}

/// <summary>
/// Снимок «опасных» флагов мира для чистой проверки «спонтанного» сейва.
/// </summary>
/// <param name="RunActive">Смена активна.</param>
/// <param name="InCombat">Идёт бой.</param>
/// <param name="UnderPursuit">Идёт погоня/розыск.</param>
/// <param name="Health">Здоровье пилота/корпуса (0..100).</param>
/// <param name="Landed">Корабль стоит на площадке.</param>
/// <param name="DangerousLanding">Площадка на опасном мире (токсичный/вулканический/радиоактивный).</param>
/// <param name="ExpeditionOutside">Пилот снаружи корабля.</param>
/// <param name="OxygenSeconds">Остаток кислорода скафандра, секунды.</param>
/// <param name="RadiationDose">Доза радиации (0..100).</param>
public readonly record struct SpontaneousSaveState(
    bool RunActive,
    bool InCombat,
    bool UnderPursuit,
    double Health,
    bool Landed,
    bool DangerousLanding,
    bool ExpeditionOutside,
    double OxygenSeconds,
    double RadiationDose)
{
    /// <summary>Спокойный кадр: смена идёт, опасностей нет.</summary>
    public static SpontaneousSaveState Calm => new(
        RunActive: true,
        InCombat: false,
        UnderPursuit: false,
        Health: 100.0,
        Landed: false,
        DangerousLanding: false,
        ExpeditionOutside: false,
        OxygenSeconds: 600.0,
        RadiationDose: 0.0);
}

/// <summary>Решение политики «спонтанного» сейва.</summary>
/// <param name="Trigger">Сейчас надо записать «милость» Архитектора.</param>
/// <param name="Cause">Какая опасность только началась (заполняется и при отказе броска — для счётчика случаев).</param>
/// <param name="Reason">Причина записи для метаданных (пусто, если записи нет).</param>
/// <param name="Message">Фраза игроку с временем уйти (пусто, если записи нет).</param>
/// <param name="Chance">Шанс «милости» для текущего пилота (0..1).</param>
public readonly record struct SpontaneousSaveDecision(
    bool Trigger,
    SpontaneousSaveCause Cause,
    string Reason,
    string Message,
    double Chance)
{
    /// <summary>Записи нет и опасности нет.</summary>
    public static SpontaneousSaveDecision None => new(false, SpontaneousSaveCause.None, string.Empty, string.Empty, 1.0);

    /// <summary>Опасность распознана, но бросок/кулдаун не дал записи.</summary>
    /// <param name="cause">Причина опасности.</param>
    /// <param name="chance">Шанс «милости».</param>
    public static SpontaneousSaveDecision Skip(SpontaneousSaveCause cause, double chance) => new(false, cause, string.Empty, string.Empty, chance);
}

/// <summary>
/// Чистая политика «спонтанного» сейва («Архитектор спас»): детерминированная «милость»
/// <b>перед</b> опасностью, а не в момент провала.
/// </summary>
/// <remarks>
/// <para>
/// Событие срабатывает на <b>фронте</b> опасности: погоня началась, здоровье просело до опасного
/// порога (но ещё не до критического), посадка на опасный мир, выход в опасную вылазку, начало боя.
/// Состояние пишется сразу на фронте, поэтому в слоте остаётся почти «доопасный» кадр и у игрока
/// есть время уйти; это не спасение после смерти.
/// </para>
/// <para>
/// Правила частоты: не чаще одного раза за смену и не чаще, чем раз в
/// <see cref="MinGapSeconds"/> игровых секунд; шанс — <see cref="CrossChance"/> у носящих крестик и
/// <see cref="AtheistChance"/> у «Атеиста» (по роадмапу чаще у крестика, но не только у него).
/// Бросок детерминирован: сид — мировой сид, номер смены, причина и номер случая
/// (<c>SeedHelper</c> + <c>DeterministicRandom</c>), поэтому одинаковые входные данные дают
/// одинаковый результат и событие не «спамится» при повторных кадрах.
/// </para>
/// <para>
/// Политика не подменяет <see cref="SavePolicy"/>: ручное сохранение по-прежнему отказывает в бою
/// и погоне, а «спонтанный» сейв — отдельная милость, которая пишется в автослот.
/// </para>
/// </remarks>
public static class SpontaneousSavePolicy
{
    /// <summary>Причина записи в метаданных слота.</summary>
    public const string ReasonPrefix = "спонтанный сейв (Архитектор спас)";

    /// <summary>Фраза игроку: состояние записано, есть время уйти.</summary>
    public const string GraceMessage = "АРХИТЕКТОР СПАС · ЗАПИСАНО ДО ОПАСНОСТИ · ЕСТЬ ВРЕМЯ УЙТИ";

    /// <summary>Шанс «милости» у пилота с крестиком.</summary>
    public const double CrossChance = 0.55;

    /// <summary>Шанс «милости» у «Атеиста» (реже, но не ноль).</summary>
    public const double AtheistChance = 0.30;

    /// <summary>Порог здоровья, ниже которого опасность считается начавшейся (критический порог политики — 20).</summary>
    public const double HealthDangerThreshold = 35.0;

    /// <summary>Порог кислорода вылазки, ниже которого начинается опасность, секунды.</summary>
    public const double ExpeditionOxygenThreshold = 60.0;

    /// <summary>Минимальный интервал между «спонтанными» сейвами в игровых секундах.</summary>
    public const double MinGapSeconds = 240.0;

    /// <summary>Строковый тег сида броска (стабильный: менять нельзя, иначе поедут реплеи).</summary>
    private const string RollTag = "spontaneous-save";

    /// <summary>Шанс «милости» для конкретного пилота.</summary>
    /// <param name="hasCross">Есть ли у пилота крестик.</param>
    /// <returns>Вероятность 0..1.</returns>
    public static double ChanceFor(bool hasCross) => hasCross ? CrossChance : AtheistChance;

    /// <summary>
    /// Распознаёт фронт опасности между двумя кадрами. Продолжающаяся опасность второй раз не считается.
    /// </summary>
    /// <param name="previous">Предыдущий кадр.</param>
    /// <param name="current">Текущий кадр.</param>
    /// <returns>Причина или <see cref="SpontaneousSaveCause.None"/>.</returns>
    public static SpontaneousSaveCause DetectCause(in SpontaneousSaveState previous, in SpontaneousSaveState current)
    {
        if (!current.RunActive)
        {
            return SpontaneousSaveCause.None;
        }

        if (!previous.UnderPursuit && current.UnderPursuit)
        {
            return SpontaneousSaveCause.Pursuit;
        }

        if (!previous.InCombat && current.InCombat)
        {
            return SpontaneousSaveCause.Combat;
        }

        // Вылазка: опасность на фронте выхода/ухудшения, а не после провала.
        bool outsideDanger = current.ExpeditionOutside
            && (current.Health <= HealthDangerThreshold
                || (double.IsFinite(current.OxygenSeconds) && current.OxygenSeconds <= ExpeditionOxygenThreshold));
        bool previousOutsideDanger = previous.ExpeditionOutside
            && (previous.Health <= HealthDangerThreshold
                || (double.IsFinite(previous.OxygenSeconds) && previous.OxygenSeconds <= ExpeditionOxygenThreshold));
        if (outsideDanger && !previousOutsideDanger)
        {
            return SpontaneousSaveCause.ExpeditionDistress;
        }

        if (previous.Health > HealthDangerThreshold && current.Health <= HealthDangerThreshold)
        {
            return SpontaneousSaveCause.HullCritical;
        }

        if (current.Landed && current.DangerousLanding && !(previous.Landed && previous.DangerousLanding))
        {
            return SpontaneousSaveCause.DangerousLanding;
        }

        return SpontaneousSaveCause.None;
    }

    /// <summary>
    /// Детерминированный бросок «милости»: одинаковые сид, смена, причина и номер случая
    /// всегда дают один и тот же результат.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="cause">Причина опасности.</param>
    /// <param name="shiftNumber">Номер смены (1..N).</param>
    /// <param name="occasion">Номер случая опасности в этой смене (0..N, растёт на каждом фронте).</param>
    /// <param name="chance">Шанс 0..1.</param>
    /// <returns><see langword="true"/>, если Архитектор вмешивается.</returns>
    public static bool Roll(ulong worldSeed, SpontaneousSaveCause cause, int shiftNumber, int occasion, double chance)
    {
        if (cause == SpontaneousSaveCause.None || double.IsNaN(chance))
        {
            return false;
        }

        ulong seed = SeedHelper.Combine(
            SeedHelper.Combine(worldSeed, RollTag, unchecked((ulong)(uint)cause)),
            unchecked((ulong)(uint)Math.Max(0, shiftNumber)),
            unchecked((ulong)(uint)Math.Max(0, occasion)));
        return new DeterministicRandom(seed).NextDouble() < Math.Clamp(chance, 0.0, 1.0);
    }

    /// <summary>
    /// Полное решение: фронт опасности + кулдаун «раз в смену» + детерминированный бросок.
    /// </summary>
    /// <param name="previous">Предыдущий кадр флагов.</param>
    /// <param name="current">Текущий кадр флагов.</param>
    /// <param name="hasCross">Есть ли у пилота крестик (влияет только на шанс).</param>
    /// <param name="worldSeed">Мировой сид вселенной (для детерминированного броска).</param>
    /// <param name="shiftNumber">Номер смены (1..N).</param>
    /// <param name="occasion">Номер случая опасности в смене (растёт на каждом фронте, считает вызывающий).</param>
    /// <param name="simTimeSeconds">Текущее игровое время, секунды.</param>
    /// <param name="lastSavedShiftNumber">Смена последнего «спонтанного» сейва (-1 — не было).</param>
    /// <param name="lastSavedSimTime">Игровое время последнего «спонтанного» сейва (<c>NaN</c> — не было).</param>
    /// <param name="minGapSeconds">Минимальный интервал между записями, секунды.</param>
    /// <returns>Решение: писать ли слот и с какой причиной.</returns>
    public static SpontaneousSaveDecision Evaluate(
        in SpontaneousSaveState previous,
        in SpontaneousSaveState current,
        bool hasCross,
        ulong worldSeed,
        int shiftNumber,
        int occasion,
        double simTimeSeconds,
        int lastSavedShiftNumber = -1,
        double lastSavedSimTime = double.NaN,
        double minGapSeconds = MinGapSeconds)
    {
        SpontaneousSaveCause cause = DetectCause(previous, current);
        double chance = ChanceFor(hasCross);
        if (cause == SpontaneousSaveCause.None)
        {
            return SpontaneousSaveDecision.None;
        }

        // Не чаще одного раза за смену: событие памятное, а не кнопка.
        if (shiftNumber == lastSavedShiftNumber)
        {
            return SpontaneousSaveDecision.Skip(cause, chance);
        }

        if (double.IsFinite(lastSavedSimTime) && double.IsFinite(simTimeSeconds)
            && simTimeSeconds - lastSavedSimTime < minGapSeconds)
        {
            return SpontaneousSaveDecision.Skip(cause, chance);
        }

        if (!Roll(worldSeed, cause, shiftNumber, occasion, chance))
        {
            return SpontaneousSaveDecision.Skip(cause, chance);
        }

        return new SpontaneousSaveDecision(
            Trigger: true,
            Cause: cause,
            Reason: ReasonPrefix + " · " + DescribeCause(cause),
            Message: GraceMessage,
            Chance: chance);
    }

    /// <summary>Короткое название причины опасности для метаданных и уведомления.</summary>
    /// <param name="cause">Причина.</param>
    /// <returns>Фраза в нижнем регистре.</returns>
    public static string DescribeCause(SpontaneousSaveCause cause) => cause switch
    {
        SpontaneousSaveCause.Pursuit => "погоня",
        SpontaneousSaveCause.HullCritical => "корпус на грани",
        SpontaneousSaveCause.DangerousLanding => "посадка на опасный мир",
        SpontaneousSaveCause.ExpeditionDistress => "вылазка на грани",
        SpontaneousSaveCause.Combat => "бой",
        _ => "опасность",
    };
}