using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Quests;

/// <summary>Запись задания в журнале (предложение, активное, завершённое и т.п.).</summary>
public sealed class QuestEntry
{
    /// <summary>Уникальный id записи/предложения (детерминированный).</summary>
    public string InstanceId { get; set; } = string.Empty;

    /// <summary>Id определения из каталога/генератора.</summary>
    public string DefinitionId { get; set; } = string.Empty;

    /// <summary>Слот выдачи.</summary>
    public int Slot { get; set; }

    /// <summary>Снимок определения (включая сгенерированные имена и награды).</summary>
    public QuestDefinition Definition { get; set; } = new();

    /// <summary>Статус записи.</summary>
    public QuestStatus Status { get; set; }

    /// <summary>Игровое время появления предложения, с.</summary>
    public double OfferedAtSimTime { get; set; }

    /// <summary>Игровое время принятия, с.</summary>
    public double AcceptedAtSimTime { get; set; }

    /// <summary>Игровое время истечения срока, с (0 — без срока).</summary>
    public double DeadlineSimTime { get; set; }

    /// <summary>Игровое время завершения/провала, с.</summary>
    public double CompletedAtSimTime { get; set; }

    /// <summary>Игровое время окончания кулдауна повтора, с.</summary>
    public double RepeatAvailableAtSimTime { get; set; }

    /// <summary>Прогресс целей.</summary>
    public List<QuestObjectiveProgress> Progress { get; set; } = new();

    /// <summary>Выбранный при сдаче вариант.</summary>
    public string SelectedChoiceId { get; set; } = string.Empty;

    /// <summary>Выбранная ветка/глава.</summary>
    public string BranchId { get; set; } = string.Empty;

    /// <summary>Отслеживается в HUD.</summary>
    public bool Tracked { get; set; }

    /// <summary>В избранном журнала.</summary>
    public bool Favorite { get; set; }

    /// <summary>NPC-заказчик.</summary>
    public ulong IssuerNpcId { get; set; }

    /// <summary>Имя NPC-заказчика.</summary>
    public string IssuerNpcName { get; set; } = string.Empty;

    /// <summary>Архетип NPC-заказчика.</summary>
    public NpcArchetype? IssuerArchetype { get; set; }

    /// <summary>Раса NPC-заказчика.</summary>
    public string IssuerRaceName { get; set; } = string.Empty;

    /// <summary>Имя локации выдачи.</summary>
    public string LocationName { get; set; } = string.Empty;

    /// <summary>Тема личного поручения.</summary>
    public PersonalQuestTheme? Theme { get; set; }

    /// <summary>Реплика-просьба NPC.</summary>
    public string RequestLine { get; set; } = string.Empty;

    /// <summary>Реплика при принятии.</summary>
    public string AcceptLine { get; set; } = string.Empty;

    /// <summary>Реплика при отказе.</summary>
    public string DeclineLine { get; set; } = string.Empty;

    /// <summary>Реплика при возврате с отчётом.</summary>
    public string ReturnLine { get; set; } = string.Empty;

    /// <summary>Реплика благодарности.</summary>
    public string ThankLine { get; set; } = string.Empty;

    /// <summary>Хуки к другим системам.</summary>
    public QuestHooks Hooks { get; set; } = new();

    /// <summary>Сколько раз задание уже завершалось.</summary>
    public int RepeatCount { get; set; }

    /// <summary>Причина провала/оставления.</summary>
    public string FailureReason { get; set; } = string.Empty;

    /// <summary>Краткое описание последствия выбора.</summary>
    public string OutcomeSummary { get; set; } = string.Empty;

    /// <summary>Id следующего задания, открытого завершением.</summary>
    public string NextQuestId { get; set; } = string.Empty;

    /// <summary>Запись ещё открыта (не завершена/не провалена/не отклонена).</summary>
    public bool IsOpen => Status is QuestStatus.Offered or QuestStatus.Active or QuestStatus.ReadyToReturn or QuestStatus.Deferred;

    /// <summary>Запись является предложением.</summary>
    public bool IsOffer => Status == QuestStatus.Offered;

    /// <summary>Запись активна (включая готовность к сдаче).</summary>
    public bool IsActive => Status is QuestStatus.Active or QuestStatus.ReadyToReturn;

    /// <summary>Остаток срока, с (0 — без срока или истёк).</summary>
    /// <param name="simTime">Текущее игровое время, с.</param>
    public double RemainingSeconds(double simTime)
    {
        if (DeadlineSimTime <= 0.0 || !double.IsFinite(simTime))
        {
            return 0.0;
        }

        return Math.Max(0.0, DeadlineSimTime - simTime);
    }

    /// <summary>Имеется ли срок и истёк ли он.</summary>
    /// <param name="simTime">Текущее игровое время, с.</param>
    public bool IsExpired(double simTime)
        => DeadlineSimTime > 0.0 && double.IsFinite(simTime) && simTime >= DeadlineSimTime;

    /// <summary>Все ли обязательные цели выполнены.</summary>
    public bool AllRequiredComplete()
    {
        if (Progress is null || Progress.Count == 0)
        {
            return false;
        }

        bool anyRequired = false;
        for (int i = 0; i < Progress.Count; i++)
        {
            QuestObjectiveProgress? item = Progress[i];
            if (item is null || item.Optional)
            {
                continue;
            }

            // Цель-выбор выполняется самим фактом выбора при сдаче и не блокирует готовность.
            QuestObjectiveDefinition? objective = Definition?.FindObjective(item.ObjectiveId);
            if (objective is not null && objective.Kind == QuestObjectiveKind.Choice)
            {
                continue;
            }

            anyRequired = true;
            if (!item.Completed)
            {
                return false;
            }
        }

        return anyRequired;
    }

    /// <summary>Находит прогресс цели по id.</summary>
    /// <param name="objectiveId">Id цели.</param>
    public QuestObjectiveProgress? FindProgress(string? objectiveId)
    {
        if (Progress is null || string.IsNullOrEmpty(objectiveId))
        {
            return null;
        }

        for (int i = 0; i < Progress.Count; i++)
        {
            if (Progress[i] is not null && string.Equals(Progress[i].ObjectiveId, objectiveId, StringComparison.Ordinal))
            {
                return Progress[i];
            }
        }

        return null;
    }

    /// <summary>Первая незавершённая обязательная цель (или null).</summary>
    public QuestObjectiveProgress? FirstIncompleteRequired()
    {
        if (Progress is null)
        {
            return null;
        }

        for (int i = 0; i < Progress.Count; i++)
        {
            QuestObjectiveProgress? item = Progress[i];
            if (item is not null && !item.Optional && !item.Completed)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Первая незавершённая цель заданного типа (или null).</summary>
    /// <param name="kind">Тип цели.</param>
    /// <param name="targetId">Необязательный id цели/места.</param>
    public QuestObjectiveProgress? FindIncompleteObjective(QuestObjectiveKind kind, string? targetId = null)
    {
        if (Progress is null || Definition?.Objectives is null)
        {
            return null;
        }

        for (int i = 0; i < Progress.Count; i++)
        {
            QuestObjectiveProgress? progress = Progress[i];
            if (progress is null || progress.Completed)
            {
                continue;
            }

            QuestObjectiveDefinition? def = Definition.FindObjective(progress.ObjectiveId);
            if (def is null || def.Kind != kind)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(targetId)
                && !string.Equals(def.TargetId, targetId, StringComparison.Ordinal)
                && !string.Equals(def.Id, targetId, StringComparison.Ordinal))
            {
                continue;
            }

            return progress;
        }

        return null;
    }

    /// <summary>Обновляет статус Active → ReadyToReturn, если все обязательные цели выполнены.</summary>
    public void SyncReadyStatus()
    {
        if (Status == QuestStatus.Active && AllRequiredComplete())
        {
            Status = QuestStatus.ReadyToReturn;
        }
    }

    /// <summary>Глубокая копия записи.</summary>
    public QuestEntry Clone()
    {
        var copy = new QuestEntry
        {
            InstanceId = InstanceId,
            DefinitionId = DefinitionId,
            Slot = Slot,
            Definition = Definition?.Clone() ?? new QuestDefinition(),
            Status = Status,
            OfferedAtSimTime = OfferedAtSimTime,
            AcceptedAtSimTime = AcceptedAtSimTime,
            DeadlineSimTime = DeadlineSimTime,
            CompletedAtSimTime = CompletedAtSimTime,
            RepeatAvailableAtSimTime = RepeatAvailableAtSimTime,
            SelectedChoiceId = SelectedChoiceId,
            BranchId = BranchId,
            Tracked = Tracked,
            Favorite = Favorite,
            IssuerNpcId = IssuerNpcId,
            IssuerNpcName = IssuerNpcName,
            IssuerArchetype = IssuerArchetype,
            IssuerRaceName = IssuerRaceName,
            LocationName = LocationName,
            Theme = Theme,
            RequestLine = RequestLine,
            AcceptLine = AcceptLine,
            DeclineLine = DeclineLine,
            ReturnLine = ReturnLine,
            ThankLine = ThankLine,
            Hooks = Hooks?.Clone() ?? new QuestHooks(),
            RepeatCount = RepeatCount,
            FailureReason = FailureReason,
            OutcomeSummary = OutcomeSummary,
            NextQuestId = NextQuestId,
        };
        if (Progress is not null)
        {
            for (int i = 0; i < Progress.Count; i++)
            {
                if (Progress[i] is not null)
                {
                    copy.Progress.Add(Progress[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует запись: поля, цели, прогресс, статусы, таймеры.</summary>
    public void Normalize()
    {
        Definition ??= new QuestDefinition();
        Definition.Normalize();
        InstanceId = QuestMath.Text(InstanceId, QuestLimits.MaxShortLength, Definition.Id);
        DefinitionId = QuestMath.Text(DefinitionId, QuestLimits.MaxShortLength, Definition.Id);
        Slot = Math.Max(0, Slot);
        if (!Enum.IsDefined(typeof(QuestStatus), Status))
        {
            Status = QuestStatus.Offered;
        }

        OfferedAtSimTime = QuestMath.TimeOrZero(OfferedAtSimTime);
        AcceptedAtSimTime = Math.Max(0.0, QuestMath.TimeOrZero(AcceptedAtSimTime));
        DeadlineSimTime = Math.Max(0.0, QuestMath.TimeOrZero(DeadlineSimTime));
        CompletedAtSimTime = Math.Max(0.0, QuestMath.TimeOrZero(CompletedAtSimTime));
        RepeatAvailableAtSimTime = Math.Max(0.0, QuestMath.TimeOrZero(RepeatAvailableAtSimTime));
        SelectedChoiceId = QuestMath.Text(SelectedChoiceId, QuestLimits.MaxShortLength);
        BranchId = QuestMath.Text(BranchId, QuestLimits.MaxShortLength);
        IssuerNpcName = QuestMath.Text(IssuerNpcName, QuestLimits.MaxShortLength);
        if (IssuerArchetype is { } archetype && !Enum.IsDefined(typeof(NpcArchetype), archetype))
        {
            IssuerArchetype = null;
        }

        IssuerRaceName = QuestMath.Text(IssuerRaceName, QuestLimits.MaxShortLength);
        LocationName = QuestMath.Text(LocationName, QuestLimits.MaxTitleLength);
        if (Theme is { } theme && !Enum.IsDefined(typeof(PersonalQuestTheme), theme))
        {
            Theme = null;
        }

        RequestLine = QuestMath.Text(RequestLine, QuestLimits.MaxTextLength);
        AcceptLine = QuestMath.Text(AcceptLine, QuestLimits.MaxTextLength);
        DeclineLine = QuestMath.Text(DeclineLine, QuestLimits.MaxTextLength);
        ReturnLine = QuestMath.Text(ReturnLine, QuestLimits.MaxTextLength);
        ThankLine = QuestMath.Text(ThankLine, QuestLimits.MaxTextLength);
        Hooks ??= new QuestHooks();
        Hooks.Normalize();
        RepeatCount = QuestMath.Clamp(RepeatCount, 0, 1_000_000);
        FailureReason = QuestMath.Text(FailureReason, QuestLimits.MaxTextLength);
        OutcomeSummary = QuestMath.Text(OutcomeSummary, QuestLimits.MaxTextLength);
        NextQuestId = QuestMath.Text(NextQuestId, QuestLimits.MaxShortLength);

        var progress = new List<QuestObjectiveProgress>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (Progress is not null)
        {
            for (int i = 0; i < Progress.Count && progress.Count < QuestLimits.MaxObjectives; i++)
            {
                QuestObjectiveProgress? item = Progress[i];
                if (item is null)
                {
                    continue;
                }

                item.Normalize();
                if (seen.Add(item.ObjectiveId))
                {
                    progress.Add(item);
                }
            }
        }

        if (Definition.Objectives is not null)
        {
            for (int i = 0; i < Definition.Objectives.Count && progress.Count < QuestLimits.MaxObjectives; i++)
            {
                QuestObjectiveDefinition? objective = Definition.Objectives[i];
                if (objective is null)
                {
                    continue;
                }

                if (seen.Add(objective.Id))
                {
                    progress.Add(new QuestObjectiveProgress
                    {
                        ObjectiveId = objective.Id,
                        Current = 0,
                        Required = objective.RequiredCount,
                        Optional = objective.Optional,
                        Completed = false,
                    });
                }
            }

            for (int i = 0; i < progress.Count; i++)
            {
                QuestObjectiveDefinition? objective = Definition.FindObjective(progress[i].ObjectiveId);
                if (objective is not null)
                {
                    progress[i].Required = objective.RequiredCount;
                    progress[i].Optional = objective.Optional;
                    progress[i].Normalize();
                }
            }
        }

        Progress = progress;

        if (Status is QuestStatus.Active or QuestStatus.ReadyToReturn)
        {
            if (DeadlineSimTime <= 0.0 && Definition.DeadlineSeconds > 0.0)
            {
                DeadlineSimTime = AcceptedAtSimTime + Definition.DeadlineSeconds;
            }
        }

        if (Status == QuestStatus.Completed)
        {
            for (int i = 0; i < Progress.Count; i++)
            {
                if (!Progress[i].Optional)
                {
                    Progress[i].Current = Progress[i].Required;
                    Progress[i].Completed = true;
                }
            }
        }
        else if (Status == QuestStatus.Active && AllRequiredComplete())
        {
            Status = QuestStatus.ReadyToReturn;
        }

        if (Status is not (QuestStatus.Offered or QuestStatus.Active or QuestStatus.ReadyToReturn or QuestStatus.Deferred))
        {
            Tracked = false;
        }
    }

    /// <summary>Создаёт запись журнала из предложения.</summary>
    /// <param name="offer">Предложение.</param>
    /// <param name="status">Начальный статус (Offered/Active).</param>
    /// <param name="simTime">Игровое время.</param>
    public static QuestEntry FromOffer(QuestOffer offer, QuestStatus status, double simTime)
    {
        ArgumentNullException.ThrowIfNull(offer);
        QuestOffer copy = offer.Clone();
        copy.Normalize();
        var entry = new QuestEntry
        {
            InstanceId = copy.OfferId,
            DefinitionId = copy.Definition.Id,
            Slot = copy.Slot,
            Definition = copy.Definition,
            Status = status,
            OfferedAtSimTime = QuestMath.TimeOrZero(simTime),
            IssuerNpcId = copy.IssuerNpcId,
            IssuerNpcName = copy.IssuerNpcName,
            IssuerArchetype = copy.IssuerArchetype,
            IssuerRaceName = copy.IssuerRaceName,
            LocationName = copy.LocationName,
            Theme = copy.Theme,
            RequestLine = copy.RequestLine.Length > 0 ? copy.RequestLine : copy.Definition.IntroLine,
            AcceptLine = copy.AcceptLine.Length > 0 ? copy.AcceptLine : copy.Definition.AcceptLine,
            DeclineLine = copy.DeclineLine.Length > 0 ? copy.DeclineLine : copy.Definition.DeclineLine,
            ReturnLine = copy.ReturnLine.Length > 0 ? copy.ReturnLine : copy.Definition.ReturnLine,
            ThankLine = copy.ThankLine.Length > 0 ? copy.ThankLine : copy.Definition.ThankLine,
            Hooks = copy.Hooks,
            Progress = copy.Definition.CreateProgress(),
        };
        if (status is QuestStatus.Active or QuestStatus.ReadyToReturn)
        {
            entry.AcceptedAtSimTime = QuestMath.TimeOrZero(simTime);
            if (copy.Definition.DeadlineSeconds > 0.0)
            {
                entry.DeadlineSimTime = entry.AcceptedAtSimTime + copy.Definition.DeadlineSeconds;
            }

            entry.SyncReadyStatus();
        }

        return entry;
    }
}

/// <summary>Журнал заданий: записи всех статусов, цепочки, счётчики и лимиты.</summary>
public sealed class QuestLog
{
    /// <summary>Записи журнала.</summary>
    public List<QuestEntry> Entries { get; set; } = new();

    /// <summary>Состояния цепочек.</summary>
    public List<QuestChainState> Chains { get; set; } = new();

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущее игровое время журнала, с.</summary>
    public double SimTime { get; set; }

    /// <summary>Данные сохранены в изолированном песочном режиме.</summary>
    public bool SandboxIsolated { get; set; }

    /// <summary>Всего завершено заданий.</summary>
    public int TotalCompleted { get; set; }

    /// <summary>Всего провалено/просрочено заданий.</summary>
    public int TotalFailed { get; set; }

    /// <summary>Находит запись по id.</summary>
    /// <param name="instanceId">Id записи.</param>
    public QuestEntry? Find(string? instanceId)
    {
        if (string.IsNullOrEmpty(instanceId) || Entries is null)
        {
            return null;
        }

        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i] is not null && string.Equals(Entries[i].InstanceId, instanceId, StringComparison.Ordinal))
            {
                return Entries[i];
            }
        }

        return null;
    }

    /// <summary>Находит первую открытую запись по id определения.</summary>
    /// <param name="definitionId">Id определения.</param>
    public QuestEntry? FindOpenByDefinition(string? definitionId)
    {
        if (string.IsNullOrEmpty(definitionId) || Entries is null)
        {
            return null;
        }

        for (int i = 0; i < Entries.Count; i++)
        {
            QuestEntry? entry = Entries[i];
            if (entry is not null && entry.IsOpen && string.Equals(entry.DefinitionId, definitionId, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>Количество активных записей (Active/ReadyToReturn).</summary>
    public int ActiveCount
    {
        get
        {
            int count = 0;
            if (Entries is not null)
            {
                for (int i = 0; i < Entries.Count; i++)
                {
                    if (Entries[i] is not null && Entries[i].IsActive)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }

    /// <summary>Количество отслеживаемых записей.</summary>
    public int TrackedCount
    {
        get
        {
            int count = 0;
            if (Entries is not null)
            {
                for (int i = 0; i < Entries.Count; i++)
                {
                    if (Entries[i] is not null && Entries[i].Tracked)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }

    /// <summary>Ищет состояние цепочки по id.</summary>
    /// <param name="chainId">Id цепочки.</param>
    public QuestChainState? FindChain(string? chainId)
    {
        if (string.IsNullOrEmpty(chainId) || Chains is null)
        {
            return null;
        }

        for (int i = 0; i < Chains.Count; i++)
        {
            if (Chains[i] is not null && string.Equals(Chains[i].ChainId, chainId, StringComparison.Ordinal))
            {
                return Chains[i];
            }
        }

        return null;
    }

    /// <summary>Записи, отфильтрованные по статусу/категории/типу/строке поиска (детерминированный порядок).</summary>
    /// <param name="status">Статус или null — любой.</param>
    /// <param name="kind">Категория или null — любая.</param>
    /// <param name="type">Тип или null — любой.</param>
    /// <param name="query">Поиск по заголовку/описанию (регистронезависимо, ordinal).</param>
    public List<QuestEntry> Query(QuestStatus? status = null, QuestKind? kind = null, QuestType? type = null, string? query = null)
    {
        var result = new List<QuestEntry>();
        if (Entries is null)
        {
            return result;
        }

        string needle = (query ?? string.Empty).Trim();
        for (int i = 0; i < Entries.Count; i++)
        {
            QuestEntry? entry = Entries[i];
            if (entry is null)
            {
                continue;
            }

            if (status is { } s && entry.Status != s)
            {
                continue;
            }

            if (kind is { } k && entry.Definition.Kind != k)
            {
                continue;
            }

            if (type is { } t && entry.Definition.Type != t)
            {
                continue;
            }

            if (needle.Length > 0 && !Matches(entry, needle))
            {
                continue;
            }

            result.Add(entry);
        }

        return result;
    }

    private static bool Matches(QuestEntry entry, string needle)
        => entry.Definition.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || entry.Definition.Summary.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || entry.IssuerNpcName.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || entry.LocationName.Contains(needle, StringComparison.OrdinalIgnoreCase);

    /// <summary>Глубокая копия журнала.</summary>
    public QuestLog Clone()
    {
        var copy = new QuestLog
        {
            WorldSeed = WorldSeed,
            SimTime = SimTime,
            SandboxIsolated = SandboxIsolated,
            TotalCompleted = TotalCompleted,
            TotalFailed = TotalFailed,
        };
        if (Entries is not null)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i] is not null)
                {
                    copy.Entries.Add(Entries[i].Clone());
                }
            }
        }

        if (Chains is not null)
        {
            for (int i = 0; i < Chains.Count; i++)
            {
                if (Chains[i] is not null)
                {
                    copy.Chains.Add(Chains[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует журнал: лимиты, дубликаты, статусы, цепочки.</summary>
    public void Normalize()
    {
        SimTime = QuestMath.TimeOrZero(SimTime);
        TotalCompleted = QuestMath.Clamp(TotalCompleted, 0, 10_000_000);
        TotalFailed = QuestMath.Clamp(TotalFailed, 0, 10_000_000);
        var entries = new List<QuestEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (Entries is not null)
        {
            for (int i = 0; i < Entries.Count && entries.Count < QuestLimits.MaxEntries; i++)
            {
                QuestEntry? entry = Entries[i];
                if (entry is null)
                {
                    continue;
                }

                entry.Normalize();
                if (seen.Add(entry.InstanceId))
                {
                    entries.Add(entry);
                }
            }
        }

        Entries = entries;
        int tracked = 0;
        for (int i = 0; i < Entries.Count; i++)
        {
            QuestEntry entry = Entries[i];
            if (entry.Tracked)
            {
                if (entry.IsActive && tracked < QuestLimits.MaxTracked)
                {
                    tracked++;
                }
                else
                {
                    entry.Tracked = false;
                }
            }
        }

        int active = 0;
        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i].IsActive)
            {
                active++;
                if (active > QuestLimits.MaxActive)
                {
                    // Лишние активные записи (битый сейв) откладываем, а не теряем.
                    Entries[i].Status = QuestStatus.Deferred;
                    Entries[i].Tracked = false;
                }
            }
        }

        var chains = new List<QuestChainState>();
        var seenChains = new HashSet<string>(StringComparer.Ordinal);
        if (Chains is not null)
        {
            for (int i = 0; i < Chains.Count && chains.Count < QuestLimits.MaxChains; i++)
            {
                QuestChainState? chain = Chains[i];
                if (chain is null)
                {
                    continue;
                }

                chain.Normalize();
                if (chain.ChainId.Length > 0 && seenChains.Add(chain.ChainId))
                {
                    chains.Add(chain);
                }
            }
        }

        Chains = chains;
    }
}

/// <summary>Применённые данные награды/последствий (мир/инвентарь применяет интегратор).</summary>
public sealed class QuestRewardApplication
{
    /// <summary>Начислено кредитов.</summary>
    public int Credits { get; set; }

    /// <summary>Выдано предметов-данных.</summary>
    public List<QuestItemStack> Items { get; set; } = new();

    /// <summary>Изменения репутации.</summary>
    public List<QuestReputationDelta> Reputation { get; set; } = new();

    /// <summary>Изменение отношения NPC.</summary>
    public int RelationDelta { get; set; }

    /// <summary>Подарок.</summary>
    public string GiftId { get; set; } = string.Empty;

    /// <summary>Достижение.</summary>
    public string AchievementId { get; set; } = string.Empty;

    /// <summary>Титул.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Разблокировка.</summary>
    public string UnlockId { get; set; } = string.Empty;

    /// <summary>Изменение религиозной шкалы.</summary>
    public int ReligionDelta { get; set; }

    /// <summary>Изменение розыска.</summary>
    public int WantedDelta { get; set; }

    /// <summary>Заголовок для СМИ (данные).</summary>
    public string MediaHeadline { get; set; } = string.Empty;

    /// <summary>Запись в дневник (данные).</summary>
    public string DiaryEntry { get; set; } = string.Empty;

    /// <summary>Флаги мира/игрока.</summary>
    public List<string> Flags { get; set; } = new();

    /// <summary>Id следующего задания/главы.</summary>
    public string NextQuestId { get; set; } = string.Empty;

    /// <summary>Награды подавлены изоляцией песочницы.</summary>
    public bool SuppressedBySandbox { get; set; }

    /// <summary>Краткое описание последствия.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Нет применённых эффектов.</summary>
    public bool IsEmpty =>
        Credits == 0 && Items.Count == 0 && Reputation.Count == 0 && RelationDelta == 0
        && string.IsNullOrEmpty(GiftId) && string.IsNullOrEmpty(AchievementId) && string.IsNullOrEmpty(Title)
        && string.IsNullOrEmpty(UnlockId) && ReligionDelta == 0 && WantedDelta == 0
        && string.IsNullOrEmpty(MediaHeadline) && string.IsNullOrEmpty(DiaryEntry)
        && Flags.Count == 0 && string.IsNullOrEmpty(NextQuestId) && string.IsNullOrEmpty(Summary);

    /// <summary>Глубокая копия.</summary>
    public QuestRewardApplication Clone()
    {
        var copy = new QuestRewardApplication
        {
            Credits = Credits,
            RelationDelta = RelationDelta,
            GiftId = GiftId,
            AchievementId = AchievementId,
            Title = Title,
            UnlockId = UnlockId,
            ReligionDelta = ReligionDelta,
            WantedDelta = WantedDelta,
            MediaHeadline = MediaHeadline,
            DiaryEntry = DiaryEntry,
            NextQuestId = NextQuestId,
            SuppressedBySandbox = SuppressedBySandbox,
            Summary = Summary,
        };
        for (int i = 0; i < Items.Count; i++)
        {
            copy.Items.Add(Items[i].Clone());
        }

        for (int i = 0; i < Reputation.Count; i++)
        {
            copy.Reputation.Add(Reputation[i].Clone());
        }

        copy.Flags.AddRange(Flags);
        return copy;
    }
}

/// <summary>Результат операции сервиса заданий.</summary>
public sealed class QuestResult
{
    /// <summary>Операция успешна.</summary>
    public bool Success { get; set; }

    /// <summary>Машиночитаемый код результата (ok/not-found/requirements/max-active/cooldown/...).</summary>
    public string Code { get; set; } = "ok";

    /// <summary>Пояснение для UI/лога.</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Запись журнала, к которой относится операция.</summary>
    public QuestEntry? Entry { get; set; }

    /// <summary>Применённые данные награды/последствий.</summary>
    public QuestRewardApplication? Reward { get; set; }

    /// <summary>Выбранный вариант/ветка.</summary>
    public string ChoiceId { get; set; } = string.Empty;

    /// <summary>Id следующего задания/главы.</summary>
    public string NextQuestId { get; set; } = string.Empty;

    /// <summary>Реплика NPC (для диалога/возврата).</summary>
    public string NpcReply { get; set; } = string.Empty;

    /// <summary>Создаёт успешный результат.</summary>
    public static QuestResult Ok(QuestEntry? entry = null, string message = "", string code = "ok")
        => new() { Success = true, Code = code, Message = message, Entry = entry };

    /// <summary>Создаёт неуспешный результат.</summary>
    public static QuestResult Fail(string code, string message, QuestEntry? entry = null)
        => new() { Success = false, Code = code, Message = message, Entry = entry };
}

/// <summary>Данные waypoint-метки для HUD/карты бесшовного мира.</summary>
public sealed class QuestWaypoint
{
    /// <summary>Id записи журнала.</summary>
    public string InstanceId { get; set; } = string.Empty;

    /// <summary>Заголовок задания.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Id текущей цели.</summary>
    public string ObjectiveId { get; set; } = string.Empty;

    /// <summary>Текст текущей цели.</summary>
    public string ObjectiveText { get; set; } = string.Empty;

    /// <summary>Метка/якорь.</summary>
    public QuestMarker Marker { get; set; } = new();

    /// <summary>Отслеживается игроком.</summary>
    public bool Tracked { get; set; }
}
