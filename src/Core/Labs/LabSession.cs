using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DarkSpace.Core.Labs;

/// <summary>
/// Базовая детерминированная сессия научной мини-лаборатории: сид, параметры, пошаговое
/// продвижение кадров и команд, статус/счёт/открытия и сбор результата.
/// </summary>
/// <remarks>
/// <para>
/// Симуляция идёт фиксированными кадрами длительностью <see cref="LabConstants.FixedDeltaSeconds"/>.
/// Команды применяются между кадрами и журналируются (<see cref="ActionLog"/>); благодаря этому
/// сессию можно точно восстановить из сохранения (<see cref="LabSessionFactory.Restore"/>) —
/// повторное применение того же сида, конфигурации и журнала команд даёт тот же результат.
/// </para>
/// <para>
/// Наследники реализуют <see cref="OnAction"/>, <see cref="OnStepFrame"/> и <see cref="OnTimeout"/>.
/// Вся случайность процедурной генерации берётся из <see cref="Utils.DeterministicRandom"/>;
/// запрещённые источники (<c>System.Random</c>, время, GUID, хеш-коды объектов) не используются.
/// </para>
/// </remarks>
public abstract class LabSession
{
    private readonly List<string> _discoveries = new();
    private readonly List<LabTimedAction> _actionLog = new();

    /// <summary>Создаёт сессию с нормализованной конфигурацией.</summary>
    /// <param name="config">Конфигурация запуска.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    protected LabSession(LabSessionConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Config = config.Clamped();
        MaxFrames = Config.MaxFrames;
    }

    /// <summary>Нормализованная конфигурация сессии.</summary>
    public LabSessionConfig Config { get; }

    /// <summary>Вид лаборатории.</summary>
    public LabKind Kind => Config.Kind;

    /// <summary>Сид сессии.</summary>
    public ulong Seed => Config.Seed;

    /// <summary>Сложность эксперимента (1..3).</summary>
    public int Difficulty => Config.Difficulty;

    /// <summary>Вариант эксперимента.</summary>
    public int Variant => Config.Variant;

    /// <summary>Лимит времени сессии, секунды.</summary>
    public double TimeLimitSeconds => Config.TimeLimitSeconds;

    /// <summary>Максимальное число кадров сессии.</summary>
    public int MaxFrames { get; }

    /// <summary>Текущий кадр сессии (0 — до первого шага симуляции).</summary>
    public int Frame { get; private set; }

    /// <summary>Прошедшее игровое время сессии, секунды.</summary>
    public double ElapsedSeconds => Frame * LabConstants.FixedDeltaSeconds;

    /// <summary>Оставшееся время сессии, секунды (не меньше нуля).</summary>
    public double RemainingSeconds => Math.Max(0.0, TimeLimitSeconds - ElapsedSeconds);

    /// <summary>Текущий итог сессии.</summary>
    public LabOutcome Outcome { get; protected set; } = LabOutcome.InProgress;

    /// <summary>Итоговый счёт (0..1000); осмыслен после завершения.</summary>
    public int Score { get; protected set; }

    /// <summary>Сессия завершена (успех, частичный результат или провал).</summary>
    public bool IsFinished => Outcome != LabOutcome.InProgress;

    /// <summary>Идентификаторы открытий, совершённых в сессии.</summary>
    public IReadOnlyList<string> Discoveries => _discoveries;

    /// <summary>Журнал применённых команд (для восстановления/реплея).</summary>
    public IReadOnlyList<LabTimedAction> ActionLog => _actionLog;

    /// <summary>Описание лаборатории из каталога.</summary>
    public LabInfo Info => LabCatalog.Get(Kind);

    /// <summary>Краткий итог сессии (заполняется при завершении).</summary>
    public string Summary { get; protected set; } = string.Empty;

    /// <summary>Динамическая строка состояния для UI/подсказок (не влияет на симуляцию).</summary>
    public abstract string StatusText { get; }

    /// <summary>
    /// Применяет команду игрока, если сессия активна и журнал команд не переполнен.
    /// </summary>
    /// <param name="action">Команда.</param>
    /// <returns><see langword="true"/>, если команда обработана и записана в журнал.</returns>
    public bool ApplyAction(LabAction action)
    {
        if (IsFinished || !Enum.IsDefined(action.Kind))
        {
            return false;
        }

        if (_actionLog.Count >= LabConstants.MaxLoggedActions)
        {
            return false;
        }

        if (!OnAction(action))
        {
            return false;
        }

        _actionLog.Add(new LabTimedAction(Frame, action.Kind));
        return true;
    }

    /// <summary>
    /// Продвигает симуляцию на один фиксированный кадр. На последнем кадре вызывает
    /// <see cref="OnTimeout"/>, если сессия ещё не завершена; после завершения — ничего не делает.
    /// </summary>
    public void StepFrame()
    {
        if (IsFinished)
        {
            return;
        }

        if (Frame >= MaxFrames)
        {
            OnTimeout();
            return;
        }

        Frame++;
        OnStepFrame();
        if (!IsFinished && Frame >= MaxFrames)
        {
            OnTimeout();
        }
    }

    /// <summary>Собирает итоговый результат сессии (сессия должна быть завершена).</summary>
    /// <returns>Результат с открытиями и данными-хуками наград.</returns>
    /// <exception cref="InvalidOperationException">Если сессия ещё не завершена.</exception>
    public LabResult BuildResult()
    {
        if (!IsFinished)
        {
            throw new InvalidOperationException("Сессия лаборатории ещё не завершена.");
        }

        var result = new LabResult
        {
            SchemaVersion = LabResult.CurrentSchemaVersion,
            Kind = Kind,
            Seed = Seed,
            Difficulty = Difficulty,
            Variant = Variant,
            Outcome = Outcome,
            Score = Score,
            Frames = Frame,
            ElapsedSeconds = Math.Round(ElapsedSeconds, 3, MidpointRounding.AwayFromZero),
            Summary = Truncate(Summary, LabConstants.MaxTextLength),
            Discoveries = new List<string>(_discoveries),
        };
        result.Rewards = LabRewardRules.Build(this, result);
        return result;
    }

    /// <summary>Обрабатывает команду в конкретной лаборатории.</summary>
    /// <param name="action">Проверенная команда с известным видом.</param>
    /// <returns><see langword="true"/>, если команда что-то изменила.</returns>
    protected abstract bool OnAction(LabAction action);

    /// <summary>Продвигает физику/модель лаборатории на один кадр (после увеличения <see cref="Frame"/>).</summary>
    protected abstract void OnStepFrame();

    /// <summary>Завершает сессию по истечении лимита времени.</summary>
    protected abstract void OnTimeout();

    /// <summary>Завершает сессию, фиксируя итог, счёт и краткое описание (повторный вызов игнорируется).</summary>
    /// <param name="outcome">Итог (не <see cref="LabOutcome.InProgress"/>).</param>
    /// <param name="score">Счёт (клампится в 0..1000).</param>
    /// <param name="summary">Краткое описание результата.</param>
    protected void Finish(LabOutcome outcome, int score, string summary)
    {
        if (IsFinished)
        {
            return;
        }

        Outcome = outcome == LabOutcome.InProgress ? LabOutcome.Partial : outcome;
        Score = Math.Clamp(score, 0, LabConstants.MaxScore);
        Summary = summary ?? string.Empty;
    }

    /// <summary>Добавляет открытие каталога, если оно относится к этой лаборатории и ещё не добавлено.</summary>
    /// <param name="id">Идентификатор открытия.</param>
    /// <returns><see langword="true"/>, если открытие добавлено.</returns>
    protected bool AddDiscovery(string id)
    {
        if (_discoveries.Count >= LabConstants.MaxDiscoveries || _discoveries.Contains(id))
        {
            return false;
        }

        if (!LabDiscoveryCatalog.TryGet(id, out LabDiscovery? discovery) || discovery is null || discovery.Kind != Kind)
        {
            return false;
        }

        _discoveries.Add(id);
        return true;
    }

    /// <summary>
    /// Применяет команду при восстановлении из журнала и восстанавливает запись в <see cref="ActionLog"/>
    /// на исходном кадре (чтобы повторное сохранение восстановленной сессии не теряло историю команд).
    /// </summary>
    internal bool ReplayAction(int frame, LabActionKind kind)
    {
        if (IsFinished || !Enum.IsDefined(kind))
        {
            return false;
        }

        if (!OnAction(new LabAction(kind)))
        {
            return false;
        }

        if (_actionLog.Count < LabConstants.MaxLoggedActions)
        {
            _actionLog.Add(new LabTimedAction(Math.Clamp(frame, 0, Frame), kind));
        }

        return true;
    }

    /// <summary>Кламп значения в [0; 1].</summary>
    /// <param name="value">Значение.</param>
    protected static double Clamp01(double value) => Math.Clamp(value, 0.0, 1.0);

    /// <summary>Округляет значение с инвариантной культурой (для стабильных JSON/строк).</summary>
    /// <param name="value">Значение.</param>
    /// <param name="digits">Число знаков после запятой.</param>
    protected static double Round(double value, int digits)
        => Math.Round(value, digits, MidpointRounding.AwayFromZero);

    /// <summary>Обрезает строку до максимальной длины.</summary>
    /// <param name="value">Строка.</param>
    /// <param name="maxLength">Максимальная длина.</param>
    protected static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }

    /// <summary>Форматирует число с инвариантной культурой для строк статуса/итогов.</summary>
    /// <param name="format">Формат .NET.</param>
    /// <param name="value">Значение.</param>
    protected static string FormatInvariant(string format, double value)
        => value.ToString(format, CultureInfo.InvariantCulture);
}

/// <summary>Фабрика создания и детерминированного восстановления сессий лабораторий.</summary>
public static class LabSessionFactory
{
    /// <summary>Создаёт новую сессию указанного вида с нормализованной конфигурацией.</summary>
    /// <param name="config">Конфигурация запуска.</param>
    /// <returns>Новая сессия.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public static LabSession Create(LabSessionConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        LabSessionConfig normalized = config.Clamped();
        return normalized.Kind switch
        {
            LabKind.ParticleAccelerator => new ParticleAcceleratorLab(normalized),
            LabKind.Spectrometer => new SpectrometerLab(normalized),
            LabKind.ChemistryTitration => new ChemistryTitrationLab(normalized),
            LabKind.TelescopeAstrometry => new TelescopeAstrometryLab(normalized),
            _ => new ParticleAcceleratorLab(normalized),
        };
    }

    /// <summary>
    /// Восстанавливает сессию, повторно проигрывая журнал команд и шаги до указанного кадра.
    /// Результат полностью совпадает с исходной сессией при том же сиде/конфигурации/журнале.
    /// </summary>
    /// <param name="config">Конфигурация сессии.</param>
    /// <param name="targetFrame">Кадр, на котором нужно восстановить сессию (клампится в [0; MaxFrames]).</param>
    /// <param name="actions">Журнал команд (может быть <see langword="null"/>); кадры клампятся, команды стабильно сортируются по кадру.</param>
    /// <returns>Восстановленная сессия.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    public static LabSession Restore(LabSessionConfig config, int targetFrame, IEnumerable<LabTimedAction>? actions)
    {
        ArgumentNullException.ThrowIfNull(config);
        LabSessionConfig normalized = config.Clamped();
        int target = Math.Clamp(targetFrame, 0, normalized.MaxFrames);
        List<LabTimedAction> ordered = NormalizeActions(actions, target);
        LabSession session = Create(normalized);
        for (int i = 0; i < ordered.Count; i++)
        {
            LabTimedAction entry = ordered[i];
            while (session.Frame < entry.Frame && !session.IsFinished)
            {
                session.StepFrame();
            }

            if (session.IsFinished)
            {
                break;
            }

            session.ReplayAction(entry.Frame, entry.Action);
        }

        while (session.Frame < target && !session.IsFinished)
        {
            session.StepFrame();
        }

        return session;
    }

    /// <summary>
    /// Нормализует журнал команд: отбрасывает null и неизвестные виды, клампит кадры в [0; targetFrame],
    /// ограничивает длину и стабильно сортирует по кадру.
    /// </summary>
    /// <param name="actions">Исходный журнал.</param>
    /// <param name="targetFrame">Целевой кадр восстановления (≥ 0).</param>
    /// <returns>Нормализованный журнал.</returns>
    public static List<LabTimedAction> NormalizeActions(IEnumerable<LabTimedAction>? actions, int targetFrame)
    {
        var result = new List<LabTimedAction>();
        if (actions is null)
        {
            return result;
        }

        int target = Math.Max(0, targetFrame);
        foreach (LabTimedAction? entry in actions)
        {
            if (result.Count >= LabConstants.MaxLoggedActions)
            {
                break;
            }

            if (entry is null || !Enum.IsDefined(entry.Action))
            {
                continue;
            }

            result.Add(new LabTimedAction(Math.Clamp(entry.Frame, 0, target), entry.Action));
        }

        return result.OrderBy(static entry => entry.Frame).ToList();
    }
}
