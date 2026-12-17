using System;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Labs;

/// <summary>Детерминированный вывод сидов лабораторий от корневого сида и строкового тега.</summary>
public static class LabSeeds
{
    /// <summary>
    /// Смешивает родительский сид, строковый тег и произвольное число дополнительных значений
    /// (сложность, вариант, индекс и т.п.) в один детерминированный сид.
    /// </summary>
    /// <param name="seed">Родительский сид.</param>
    /// <param name="tag">Тег подсистемы лаборатории.</param>
    /// <param name="extra">Дополнительные значения.</param>
    /// <returns>Детерминированный сид.</returns>
    public static ulong Derive(ulong seed, string tag, params ulong[] extra)
        => SeedHelper.Combine(seed, SeedHelper.FromString(tag), extra);
}

/// <summary>Идентификатор научной мини-лаборатории.</summary>
public enum LabKind
{
    /// <summary>Ускоритель частиц: разгон, фокусировка, столкновение и открытие.</summary>
    ParticleAccelerator = 0,

    /// <summary>Спектрометр: калибровка по эталонной лампе и определение элемента по линиям.</summary>
    Spectrometer = 1,

    /// <summary>Химическая лаборатория: титрование и определение эквивалентного объёма по pH.</summary>
    ChemistryTitration = 2,

    /// <summary>Телескоп/астрометрия: измерение периода и глубины транзита экзопланеты.</summary>
    TelescopeAstrometry = 3,
}

/// <summary>Итог прохождения научной мини-лаборатории.</summary>
public enum LabOutcome
{
    /// <summary>Сессия ещё идёт.</summary>
    InProgress = 0,

    /// <summary>Успех: цель достигнута в допуске, начисляются открытие и награды.</summary>
    Success = 1,

    /// <summary>Частичный результат: цель близка к допуску или время вышло на хорошем прогрессе.</summary>
    Partial = 2,

    /// <summary>Провал: грубая ошибка, потеря пучка/перелив/неверный ответ и т.п.</summary>
    Fail = 3,
}

/// <summary>Команда управления лабораторией (клавиша/кнопка/действие).</summary>
public enum LabActionKind
{
    /// <summary>Увеличить основной параметр (вверх).</summary>
    Up = 0,

    /// <summary>Уменьшить основной параметр (вниз).</summary>
    Down = 1,

    /// <summary>Уменьшить боковой параметр (влево).</summary>
    Left = 2,

    /// <summary>Увеличить боковой параметр (вправо).</summary>
    Right = 3,

    /// <summary>Основное действие лаборатории (столкновение, подтверждение, стоп, измерение).</summary>
    Primary = 4,

    /// <summary>Дополнительное действие (сброс ВЧ, скан спектра, капля, смена скорости времени).</summary>
    Secondary = 5,
}

/// <summary>Одна команда управления лабораторией.</summary>
/// <param name="Kind">Вид команды.</param>
public readonly record struct LabAction(LabActionKind Kind)
{
    /// <summary>Команда «вверх».</summary>
    public static LabAction Up => new(LabActionKind.Up);

    /// <summary>Команда «вниз».</summary>
    public static LabAction Down => new(LabActionKind.Down);

    /// <summary>Команда «влево».</summary>
    public static LabAction Left => new(LabActionKind.Left);

    /// <summary>Команда «вправо».</summary>
    public static LabAction Right => new(LabActionKind.Right);

    /// <summary>Основное действие.</summary>
    public static LabAction Primary => new(LabActionKind.Primary);

    /// <summary>Дополнительное действие.</summary>
    public static LabAction Secondary => new(LabActionKind.Secondary);

    /// <summary>Создаёт команду указанного вида.</summary>
    /// <param name="kind">Вид команды.</param>
    public static LabAction Of(LabActionKind kind) => new(kind);
}

/// <summary>Запись журнала команд сессии (номер кадра и вид команды) для детерминированного восстановления.</summary>
public sealed class LabTimedAction
{
    /// <summary>Создаёт пустую запись (для JSON).</summary>
    public LabTimedAction()
    {
    }

    /// <summary>Создаёт запись команды на указанном кадре.</summary>
    /// <param name="frame">Номер кадра, на котором применена команда.</param>
    /// <param name="action">Вид команды.</param>
    public LabTimedAction(int frame, LabActionKind action)
    {
        Frame = frame;
        Action = action;
    }

    /// <summary>Номер кадра, на котором применена команда (0 — до первого шага симуляции).</summary>
    public int Frame { get; set; }

    /// <summary>Вид команды.</summary>
    public LabActionKind Action { get; set; }

    /// <summary>Возвращает копию записи.</summary>
    public LabTimedAction Clone() => new(Frame, Action);
}

/// <summary>Виды данных-хуков наград лабораторий (мир их применяет отдельно; ядро лишь отдаёт данные).</summary>
public static class LabRewardKinds
{
    /// <summary>Очки исследований.</summary>
    public const string ResearchPoints = "researchPoints";

    /// <summary>Чертёж/разблокировка.</summary>
    public const string Blueprint = "blueprint";

    /// <summary>Научный ресурс (данные наблюдений).</summary>
    public const string Resource = "resource";

    /// <summary>Достижение.</summary>
    public const string Achievement = "achievement";
}

/// <summary>
/// Гук награды за прохождение лаборатории. Это только данные: ядро лабораторий не меняет
/// экономику, инвентарь, снимок мира или достижения — применение остаётся за хостом/миром.
/// </summary>
public sealed class LabRewardHook
{
    /// <summary>Вид награды (<see cref="LabRewardKinds"/>).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>Идентификатор награды/разблокировки/достижения.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Количество (очки, единицы ресурса, 1 для разблокировки).</summary>
    public int Amount { get; set; }

    /// <summary>Человекочитаемое описание для UI/лога.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Возвращает копию гука.</summary>
    public LabRewardHook Clone() => new()
    {
        Kind = Kind,
        Id = Id,
        Amount = Amount,
        Description = Description,
    };
}

/// <summary>Общие константы и лимиты научных лабораторий.</summary>
public static class LabConstants
{
    /// <summary>Корневой сид сессий по умолчанию (фиксирован для воспроизводимости).</summary>
    public const ulong DefaultRootSeed = 0x1AB0A7105C1E17CEUL;

    /// <summary>Частота фиксированного шага симуляции, кадров в секунду.</summary>
    public const int TickRate = 30;

    /// <summary>Длительность одного кадра симуляции, секунды.</summary>
    public const double FixedDeltaSeconds = 1.0 / TickRate;

    /// <summary>Минимальная сложность эксперимента.</summary>
    public const int MinDifficulty = 1;

    /// <summary>Максимальная сложность эксперимента.</summary>
    public const int MaxDifficulty = 3;

    /// <summary>Сложность по умолчанию.</summary>
    public const int DefaultDifficulty = 1;

    /// <summary>Минимальный лимит времени сессии, секунды.</summary>
    public const double MinTimeLimitSeconds = 5.0;

    /// <summary>Максимальный лимит времени сессии, секунды.</summary>
    public const double MaxTimeLimitSeconds = 120.0;

    /// <summary>Лимит времени сессии по умолчанию, секунды.</summary>
    public const double DefaultTimeLimitSeconds = 30.0;

    /// <summary>Максимальный вариант эксперимента.</summary>
    public const int MaxVariant = 999;

    /// <summary>Максимальный итоговый счёт сессии.</summary>
    public const int MaxScore = 1000;

    /// <summary>Максимальное число кадров сессии (при максимальном лимите времени).</summary>
    public const int MaxFrames = (int)(MaxTimeLimitSeconds * TickRate);

    /// <summary>Максимальное число команд в журнале одной сессии/сейва.</summary>
    public const int MaxLoggedActions = 2048;

    /// <summary>Максимальное число результатов в истории сейва.</summary>
    public const int MaxHistory = 32;

    /// <summary>Максимальное число открытий в сейве.</summary>
    public const int MaxDiscoveries = 64;

    /// <summary>Максимальное число разблокировок в сейве.</summary>
    public const int MaxUnlocked = 64;

    /// <summary>Максимальная длина строкового идентификатора.</summary>
    public const int MaxIdLength = 64;

    /// <summary>Максимальная длина текстового описания.</summary>
    public const int MaxTextLength = 240;

    /// <summary>Максимальное накопленное значение очков исследований/счётчиков в сейве.</summary>
    public const int MaxCounter = 10_000_000;

    /// <summary>Максимальное количество очков в одном гуке награды.</summary>
    public const int MaxRewardAmount = 1_000_000;

    /// <summary>Возвращает число кадров для указанного лимита времени (с клампом).</summary>
    /// <param name="seconds">Лимит времени, секунды.</param>
    /// <returns>Число кадров в диапазоне [5·TickRate; 120·TickRate].</returns>
    public static int FramesForSeconds(double seconds)
    {
        double normalized = double.IsNaN(seconds) || double.IsInfinity(seconds)
            ? DefaultTimeLimitSeconds
            : Math.Clamp(seconds, MinTimeLimitSeconds, MaxTimeLimitSeconds);
        int frames = (int)Math.Round(normalized * TickRate, MidpointRounding.AwayFromZero);
        return Math.Clamp(frames, (int)(MinTimeLimitSeconds * TickRate), MaxFrames);
    }

    /// <summary>Кламп сложности в допустимый диапазон.</summary>
    /// <param name="difficulty">Запрошенная сложность.</param>
    /// <returns>Сложность в диапазоне [1; 3].</returns>
    public static int ClampDifficulty(int difficulty)
        => Math.Clamp(difficulty, MinDifficulty, MaxDifficulty);
}
