using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace DarkSpace.Core.Labs;

/// <summary>
/// Отчёт о применении наград завершённой лабораторной сессии у станционного терминала:
/// очки исследований, научные данные, пересчитанные в кредиты, и полученные чертежи/разблокировки.
/// </summary>
/// <remarks>
/// <see cref="Applied"/> равно <see langword="false"/>, если результат уже применялся раньше
/// (он есть в сохранённой истории) или если кредиты не удалось провести через приёмник.
/// Очки исследований и чертежи учитываются в <see cref="LabSaveState"/> самим
/// <see cref="LabService"/> при фиксации сессии, поэтому отчёт их только подтверждает.
/// </remarks>
public sealed class LabRewardApplication
{
    /// <summary>Результат учтён впервые (повторное применение не начисляло награды).</summary>
    public bool Applied { get; init; }

    /// <summary>Вид лаборатории.</summary>
    public LabKind Kind { get; init; }

    /// <summary>Итог сессии.</summary>
    public LabOutcome Outcome { get; init; }

    /// <summary>Итоговый счёт сессии (0..1000).</summary>
    public int Score { get; init; }

    /// <summary>Очки исследований из гуков наград.</summary>
    public int ResearchPoints { get; init; }

    /// <summary>Единицы научных данных из гуков наград.</summary>
    public int ResearchData { get; init; }

    /// <summary>Кредиты, выведенные из научных данных (0, если данных не было).</summary>
    public double Credits { get; init; }

    /// <summary>Кредиты действительно переданы приёмнику кошелька.</summary>
    public bool CreditsApplied { get; init; }

    /// <summary>Идентификаторы чертежей/разблокировок, которые уже открыты в сохранении.</summary>
    public IReadOnlyList<string> Blueprints { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Мост станционного научного терминала: открытие/закрытие панели лабораторий, учёт наград
/// завершённых сессий и перенос состояния <see cref="LabSaveState"/> в JSON.
/// </summary>
/// <remarks>
/// <para>
/// Класс принадлежит детерминированному ядру (<c>src/Core</c>): без Godot-типов, без времени и
/// без мутации мира. Он держит единственный <see cref="LabService"/> (его же использует панель),
/// поэтому очки исследований и открытия фиксируются ровно один раз — при завершении сессии.
/// </para>
/// <para>
/// Награды применяются по данным-хукам <see cref="LabResult.Rewards"/>: очки исследований и
/// чертежи уже лежат в <see cref="LabSaveState"/>, а научные данные превращаются в кредиты через
/// необязательный приёмник <c>creditSink</c> (предрейсовый кошелёк хаба). Приёмник может честно
/// вернуть <see langword="false"/> (например, в доке кредиты принадлежат симуляции) — тогда
/// <see cref="LabRewardApplication.CreditsApplied"/> останется <see langword="false"/>.
/// </para>
/// <para>
/// Повторное применение одного и того же результата отсекается по ключу (вид, сид, итог, счёт,
/// кадры) в пределах жизни моста: панель поднимает <c>SessionCompleted</c> один раз на завершённую
/// сессию, а мост дополнительно защищает от двойного начисления при повторном вызове. Сохранённая
/// <see cref="LabSaveState.History"/> служит для чтения истории и статистики, а не для дедупликации:
/// восстановленная игра не переигрывает старые результаты, поэтому награды не начисляются дважды.
/// </para>
/// </remarks>
public sealed class LabTerminalBridge
{
    /// <summary>Курс научных данных: сколько кредитов даёт одна единица данных.</summary>
    public const double CreditsPerResearchData = 25.0;

    /// <summary>Максимальное число отчётов о наградах, которые хранит мост за сессию.</summary>
    public const int MaxApplications = 64;

    private const string RootTag = "lab-terminal";

    private readonly List<LabRewardApplication> _applications = new();
    private readonly HashSet<string> _appliedKeys = new(StringComparer.Ordinal);
    private readonly Func<double, bool>? _creditSink;

    /// <summary>
    /// Создаёт мост для мира: корневой сид сессий выводится из <paramref name="worldSeed"/>,
    /// поэтому одинаковый мир всегда даёт одинаковую последовательность экспериментов.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="state">
    /// Сохранённое состояние лабораторий; если оно от другого мира (другой корневой сид),
    /// оно игнорируется и начинается новая история.
    /// </param>
    /// <param name="creditSink">
    /// Приёмник кредитов: возвращает <see langword="true"/>, если сумма зачислена кошельком.
    /// <see langword="null"/> — кредиты только показываются в отчёте (док/сеть).
    /// </param>
    public LabTerminalBridge(ulong worldSeed, LabSaveState? state = null, Func<double, bool>? creditSink = null)
    {
        WorldSeed = worldSeed;
        _creditSink = creditSink;
        ulong rootSeed = RootSeedFor(worldSeed);
        LabSaveState? restored = state;
        if (restored is not null && restored.RootSeed != rootSeed)
        {
            restored = null;
        }

        Service = restored is null ? new LabService(rootSeed) : new LabService(restored);
    }

    /// <summary>Мировой сид, для которого построен мост.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Сервис лабораторий (та же сессия и то же состояние, что у панели).</summary>
    public LabService Service { get; }

    /// <summary>Терминал открыт (панель лабораторий на экране).</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Последний отчёт о наградах или <see langword="null"/>.</summary>
    public LabRewardApplication? LastApplication => _applications.Count > 0 ? _applications[^1] : null;

    /// <summary>Отчёты о наградах за эту сессию терминала (не более <see cref="MaxApplications"/>).</summary>
    public IReadOnlyList<LabRewardApplication> Applications => _applications;

    /// <summary>Суммарные очки исследований, подтверждённые отчётами за сессию.</summary>
    public int TotalResearchPointsAwarded { get; private set; }

    /// <summary>Суммарные кредиты, зачисленные приёмником за сессию.</summary>
    public double TotalCreditsBanked { get; private set; }

    /// <summary>Число записей в сохранённой истории результатов.</summary>
    public int HistoryCount => Service.State.History.Count;

    /// <summary>Терминал открылся.</summary>
    public event Action? Opened;

    /// <summary>Терминал закрылся.</summary>
    public event Action? Closed;

    /// <summary>Выводит корневой сид сессий лабораторий для мира.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Детерминированный корневой сид лабораторий.</returns>
    public static ulong RootSeedFor(ulong worldSeed) => LabSeeds.Derive(worldSeed, RootTag);

    /// <summary>Открывает терминал.</summary>
    /// <returns><see langword="true"/>, если состояние изменилось.</returns>
    public bool Open()
    {
        if (IsOpen)
        {
            return false;
        }

        IsOpen = true;
        Opened?.Invoke();
        return true;
    }

    /// <summary>Закрывает терминал.</summary>
    /// <returns><see langword="true"/>, если состояние изменилось.</returns>
    public bool Close()
    {
        if (!IsOpen)
        {
            return false;
        }

        IsOpen = false;
        Closed?.Invoke();
        return true;
    }

    /// <summary>Переключает терминал.</summary>
    /// <returns><see langword="true"/>, если терминал открыт после вызова.</returns>
    public bool Toggle() => IsOpen ? Close() : Open();

    /// <summary>
    /// Применяет награды завершённой сессии: подтверждает очки исследований, переводит научные
    /// данные в кредиты через приёмник и собирает открытые чертежи. Повторный вызов с тем же
    /// результатом наград не начисляет.
    /// </summary>
    /// <param name="result">Результат завершённой сессии (обычно <see cref="LabService.LastResult"/>).</param>
    /// <returns>Отчёт о наградах или <see langword="null"/>, если результат пуст/не завершён.</returns>
    public LabRewardApplication? ApplyResult(LabResult? result)
    {
        if (result is null || result.Outcome == LabOutcome.InProgress)
        {
            return null;
        }

        LabResult normalized = result.Clamped();
        string key = string.Create(
            CultureInfo.InvariantCulture,
            $"{normalized.Kind}|{normalized.Seed}|{normalized.Outcome}|{normalized.Score}|{normalized.Frames}");
        bool duplicate = !_appliedKeys.Add(key);
        int points = 0;
        int data = 0;
        var blueprints = new List<string>();
        for (int i = 0; i < normalized.Rewards.Count; i++)
        {
            LabRewardHook hook = normalized.Rewards[i];
            if (string.Equals(hook.Kind, LabRewardKinds.ResearchPoints, StringComparison.Ordinal))
            {
                points += Math.Max(0, hook.Amount);
            }
            else if (string.Equals(hook.Kind, LabRewardKinds.Resource, StringComparison.Ordinal))
            {
                data += Math.Max(0, hook.Amount);
            }
            else if ((string.Equals(hook.Kind, LabRewardKinds.Blueprint, StringComparison.Ordinal)
                    || string.Equals(hook.Kind, LabRewardKinds.Achievement, StringComparison.Ordinal))
                && Service.IsUnlocked(hook.Id)
                && !blueprints.Contains(hook.Id))
            {
                blueprints.Add(hook.Id);
            }
        }

        double credits = data * CreditsPerResearchData;
        bool creditsApplied = false;
        bool applied = !duplicate;
        if (applied && credits > 0.0 && _creditSink is not null)
        {
            creditsApplied = _creditSink(credits);
        }

        if (applied)
        {
            TotalResearchPointsAwarded = Math.Min(LabConstants.MaxCounter, TotalResearchPointsAwarded + points);
            if (creditsApplied)
            {
                TotalCreditsBanked += credits;
            }
        }

        var application = new LabRewardApplication
        {
            Applied = applied,
            Kind = normalized.Kind,
            Outcome = normalized.Outcome,
            Score = normalized.Score,
            ResearchPoints = points,
            ResearchData = data,
            Credits = credits,
            CreditsApplied = creditsApplied,
            Blueprints = blueprints,
        };
        _applications.Add(application);
        while (_applications.Count > MaxApplications)
        {
            _applications.RemoveAt(0);
        }

        return application;
    }

    /// <summary>Сериализует состояние лабораторий (история, очки, открытия) в JSON схемы 1.</summary>
    /// <returns>JSON состояния.</returns>
    public string ToJson() => Service.State.ToJson();

    /// <summary>Восстанавливает мост из JSON состояния лабораторий.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="creditSink">Приёмник кредитов (см. основной конструктор).</param>
    /// <returns>Мост с восстановленной историей.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static LabTerminalBridge FromJson(string json, ulong worldSeed, Func<double, bool>? creditSink = null)
        => new(worldSeed, LabSaveState.FromJson(json), creditSink);

    /// <summary>Форматирует короткую строку отчёта для HUD/лога (инвариантная культура).</summary>
    /// <param name="application">Отчёт о наградах.</param>
    /// <returns>Строка вида «Ускоритель частиц: успех · счёт 812 · +100 оч. · +25 кр.».</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="application"/> равен <see langword="null"/>.</exception>
    public static string FormatApplication(LabRewardApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);
        string outcome = application.Outcome switch
        {
            LabOutcome.Success => "успех",
            LabOutcome.Partial => "частично",
            _ => "провал",
        };
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{LabCatalog.Get(application.Kind).Title}: {outcome} · счёт {application.Score} · +{application.ResearchPoints} оч.");
        if (application.Credits > 0.0)
        {
            line += application.CreditsApplied
                ? string.Create(CultureInfo.InvariantCulture, $" · +{application.Credits:0} кр.")
                : string.Create(CultureInfo.InvariantCulture, $" · {application.Credits:0} кр. в фонд");
        }

        return line;
    }
}