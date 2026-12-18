using System;
using System.Globalization;

namespace DarkSpace.Core.Quests;

/// <summary>
/// Единая политика сроков заданий: масштабирование от типа/сложности/объёма целей,
/// разумные минимумы и форматирование для журнала, панели предложения и HUD.
/// </summary>
/// <remarks>
/// <para>
/// Срок задания — игровые секунды (<see cref="QuestRuntime.SimTime"/>), а не системное время:
/// <see cref="DateTime"/> и локаль здесь не используются, поэтому подписи одинаковы на любой машине.
/// </para>
/// <para>
/// Контракты смены (<c>MissionGenerator</c>) считают срок от расстояния до цели; у заданий маркер
/// и стриминг задают путь, поэтому здесь срок масштабируется типом, сложностью и числом целей.
/// Минимум не даёт «трёхминутному» заданию остаться невыполнимым, потолок — превратиться
/// в бессрочное. Гонки и испытания на время (<see cref="QuestObjectiveDefinition.TimeLimitSeconds"/>)
/// сохраняют авторский жёсткий лимит: это правило мини-игры, а не запас на дорогу.
/// </para>
/// <para>
/// Формула чистая и детерминированная: зависит только от полей определения, поэтому один и тот же
/// каталог/слот всегда даёт тот же срок (никаких ГПСЧ, часов и хешей платформы).
/// </para>
/// </remarks>
public static class QuestDeadline
{
    /// <summary>Минимальный срок обычного задания, с (4 минуты: осмотреться и вернуться).</summary>
    public const double MinSeconds = 240.0;

    /// <summary>Максимальный срок обычного задания, с (1 час: дольше — уже не срок, а режим).</summary>
    public const double MaxSeconds = 3600.0;

    /// <summary>Срок при некорректном (NaN/∞) авторском значении, с (10 минут).</summary>
    public const double DefaultSeconds = 600.0;

    /// <summary>Прибавка за пункт сложности: 1 % от базы (сложность 20 → +20 %, 80 → +80 %).</summary>
    public const double DifficultyFactorPerPoint = 0.01;

    /// <summary>Прибавка за каждую обязательную цель сверх первой, с.</summary>
    public const double ExtraObjectiveSeconds = 60.0;

    /// <summary>Прибавка за каждую необязательную цель, с.</summary>
    public const double OptionalObjectiveSeconds = 30.0;

    /// <summary>Множитель срока сюжетных глав (цепочка длиннее одной сцены).</summary>
    public const double StoryFactor = 1.25;

    /// <summary>Множитель срока личных поручений NPC.</summary>
    public const double PersonalFactor = 1.15;

    /// <summary>Множитель срока рейсовых типов (доставка, эскорт, спасение, разведка).</summary>
    public const double TravelFactor = 1.10;

    /// <summary>Нижняя граница жёсткого лимита мини-игры/гонки, с.</summary>
    public const double HardLimitMinSeconds = 30.0;

    /// <summary>Базовый срок личного поручения о спасении/пропаже, с.</summary>
    public const double PersonalUrgentSeconds = 600.0;

    /// <summary>Базовый срок остальных личных поручений, с.</summary>
    public const double PersonalBaseSeconds = 900.0;

    /// <summary>
    /// Считает срок задания по его определению: база × тип × сложность + цели, с зажимом в
    /// <see cref="MinSeconds"/>..<see cref="MaxSeconds"/>.
    /// </summary>
    /// <param name="definition">Определение задания (не изменяется).</param>
    /// <returns>Срок выполнения с момента принятия, игровые секунды.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public static double Scale(QuestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.DeadlineSeconds <= 0.0)
        {
            // Авторский «0» означает «без срока»: политика не выдумывает дедлайн там, где его нет.
            return 0.0;
        }

        double baseSeconds = double.IsFinite(definition.DeadlineSeconds)
            ? definition.DeadlineSeconds
            : DefaultSeconds;

        CountObjectives(definition, out int required, out int optional);
        if (HasHardTimeLimit(definition))
        {
            // Гонка/испытание на время: авторский лимит важнее общего масштаба.
            return Math.Clamp(baseSeconds, HardLimitMinSeconds, MaxSeconds);
        }

        return ScaleBase(baseSeconds, definition.Difficulty, required, optional, TypeFactor(definition.Type));
    }

    /// <summary>
    /// Общая формула: <c>clamp(round(база × множитель × (1 + сложность/100) + цели), min, max)</c>.
    /// </summary>
    /// <param name="baseSeconds">Базовый срок, с (неположительный/нечисловой трактуется как <see cref="DefaultSeconds"/>).</param>
    /// <param name="difficulty">Сложность 0..100 (значения вне диапазона зажимаются).</param>
    /// <param name="requiredObjectives">Обязательные цели (минимум 1).</param>
    /// <param name="optionalObjectives">Необязательные цели (отрицательные трактуются как 0).</param>
    /// <param name="typeFactor">Множитель типа (неположительный/нечисловой трактуется как 1).</param>
    /// <returns>Срок в игровых секундах, округлённый и зажатый в границы политики.</returns>
    public static double ScaleBase(
        double baseSeconds,
        int difficulty,
        int requiredObjectives,
        int optionalObjectives,
        double typeFactor)
    {
        double basis = baseSeconds > 0.0 && double.IsFinite(baseSeconds) ? baseSeconds : DefaultSeconds;
        double factor = typeFactor > 0.0 && double.IsFinite(typeFactor) ? typeFactor : 1.0;
        int difficultyClamped = Math.Clamp(difficulty, 0, 100);
        int required = Math.Max(1, requiredObjectives);
        int optional = Math.Max(0, optionalObjectives);

        double raw = basis * factor * (1.0 + (difficultyClamped * DifficultyFactorPerPoint))
            + ((required - 1) * ExtraObjectiveSeconds)
            + (optional * OptionalObjectiveSeconds);
        return Math.Clamp(Math.Round(raw, MidpointRounding.AwayFromZero), MinSeconds, MaxSeconds);
    }

    /// <summary>Множитель срока по типу задания.</summary>
    /// <param name="type">Тип задания.</param>
    /// <returns>Множитель для формулы <see cref="ScaleBase"/>.</returns>
    public static double TypeFactor(QuestType type) => type switch
    {
        QuestType.Story => StoryFactor,
        QuestType.PersonalNpc => PersonalFactor,
        QuestType.Delivery or QuestType.Escort or QuestType.Rescue or QuestType.Survey
            or QuestType.Exploration or QuestType.Archaeology => TravelFactor,
        _ => 1.0,
    };

    /// <summary>Есть ли у задания жёсткий лимит времени на цель (гонка/испытание).</summary>
    /// <param name="definition">Определение задания.</param>
    /// <returns><see langword="true"/>, если хотя бы одна цель имеет <see cref="QuestObjectiveDefinition.TimeLimitSeconds"/>.</returns>
    public static bool HasHardTimeLimit(QuestDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Objectives is null)
        {
            return false;
        }

        for (int i = 0; i < definition.Objectives.Count; i++)
        {
            if (definition.Objectives[i].TimeLimitSeconds > 0.0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Максимальное отображаемое значение срока, с; дальше формат насыщается.</summary>
    /// <remarks>
    /// Предохранитель от переполнения при приведении к целому: битый сейв может хранить
    /// <c>DeadlineSimTime</c> порядка 1e300, и без границы часы/int давали бы «00:00» —
    /// то есть срок выглядел бы истёкшим, хотя задание ещё активно.
    /// </remarks>
    public const double MaxDisplaySeconds = 359_999_999_999.0;

    /// <summary>Форматирует срок как <c>мм:сс</c>, а от часа — <c>ч:мм:сс</c> (округление вверх).</summary>
    /// <param name="seconds">Секунды (отрицательные/нечисловые трактуются как 0).</param>
    /// <returns><c>12:00</c> или <c>1:05:30</c>.</returns>
    public static string Format(double seconds)
    {
        long total = TotalSeconds(seconds);
        long hours = total / 3600L;
        long minutes = (total % 3600L) / 60L;
        long remainder = total % 60L;
        if (hours > 0L)
        {
            return hours.ToString(CultureInfo.InvariantCulture)
                + ":" + minutes.ToString("00", CultureInfo.InvariantCulture)
                + ":" + remainder.ToString("00", CultureInfo.InvariantCulture);
        }

        return minutes.ToString("00", CultureInfo.InvariantCulture)
            + ":" + remainder.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Форматирует срок «по-человечески»: секунды, минуты или часы с минутами.</summary>
    /// <param name="seconds">Секунды (отрицательные/нечисловые трактуются как 0).</param>
    /// <returns><c>45 с</c>, <c>12 мин</c>, <c>1 ч</c> или <c>1 ч 05 мин</c>.</returns>
    public static string FormatSpan(double seconds)
    {
        long total = TotalSeconds(seconds);
        if (total < 60L)
        {
            return total.ToString(CultureInfo.InvariantCulture) + " с";
        }

        // Минуты округляются вверх: «≈7 мин» не должно занижать запас времени.
        long minutes = (total + 59L) / 60L;
        if (minutes < 60L)
        {
            return minutes.ToString(CultureInfo.InvariantCulture) + " мин";
        }

        long hours = minutes / 60L;
        long rest = minutes % 60L;
        return rest == 0L
            ? hours.ToString(CultureInfo.InvariantCulture) + " ч"
            : hours.ToString(CultureInfo.InvariantCulture)
                + " ч " + rest.ToString("00", CultureInfo.InvariantCulture) + " мин";
    }

    /// <summary>Собирает подпись срока: <c>срок 12:00 (≈12 мин)</c>.</summary>
    /// <param name="deadlineSeconds">Полный срок задания, с.</param>
    /// <returns>Текст для карточки журнала, панели предложения или уведомления.</returns>
    public static string Describe(double deadlineSeconds)
        => "срок " + Format(deadlineSeconds) + " (≈" + FormatSpan(deadlineSeconds) + ")";

    /// <summary>Короткая подпись остатка: <c>осталось 04:12 (≈5 мин)</c>.</summary>
    /// <param name="remainingSeconds">Остаток срока, с.</param>
    /// <returns>Текст для журнала и HUD-трекера.</returns>
    public static string DescribeRemaining(double remainingSeconds)
        => "осталось " + Format(remainingSeconds) + " (≈" + FormatSpan(remainingSeconds) + ")";

    private static void CountObjectives(QuestDefinition definition, out int required, out int optional)
    {
        required = 0;
        optional = 0;
        if (definition.Objectives is null)
        {
            return;
        }

        for (int i = 0; i < definition.Objectives.Count; i++)
        {
            if (definition.Objectives[i].Optional)
            {
                optional++;
            }
            else
            {
                required++;
            }
        }

        if (required == 0)
        {
            required = 1;
        }
    }

    private static double FiniteOrZero(double value) => double.IsFinite(value) ? value : 0.0;

    /// <summary>Целые секунды с округлением вверх, зажатые в <c>0..MaxDisplaySeconds</c>.</summary>
    private static long TotalSeconds(double seconds)
    {
        double value = Math.Min(FiniteOrZero(seconds), MaxDisplaySeconds);
        if (value <= 0.0)
        {
            return 0L;
        }

        return (long)Math.Ceiling(value - 1e-9);
    }
}