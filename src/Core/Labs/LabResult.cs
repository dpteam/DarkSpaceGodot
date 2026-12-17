using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DarkSpace.Core.Labs;

/// <summary>
/// Итоговый результат прохождения научной лаборатории (JSON schema 1).
/// </summary>
/// <remarks>
/// Сериализуется в camelCase со строковыми перечислениями; <see cref="FromJson"/> отвергает пустой/
/// повреждённый JSON, чужую версию схемы и незавершённый результат через <see cref="InvalidDataException"/>.
/// <see cref="Normalize"/> чинит null-коллекции, неизвестные идентификаторы, отрицательные значения и
/// превышения лимитов. Награды — только данные (<see cref="LabRewardHook"/>).
/// </remarks>
public sealed class LabResult
{
    /// <summary>Текущая версия схемы результата.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число гуков наград в результате.</summary>
    public const int MaxRewards = 32;

    /// <summary>Версия схемы (0 — не задана; актуальная версия — <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; }

    /// <summary>Вид лаборатории.</summary>
    public LabKind Kind { get; set; }

    /// <summary>Сид сессии.</summary>
    public ulong Seed { get; set; }

    /// <summary>Сложность (1..3).</summary>
    public int Difficulty { get; set; } = LabConstants.DefaultDifficulty;

    /// <summary>Вариант эксперимента.</summary>
    public int Variant { get; set; }

    /// <summary>Итог (Success/Partial/Fail).</summary>
    public LabOutcome Outcome { get; set; }

    /// <summary>Итоговый счёт (0..1000).</summary>
    public int Score { get; set; }

    /// <summary>Число кадров, прошедших в сессии.</summary>
    public int Frames { get; set; }

    /// <summary>Прошедшее игровое время, секунды.</summary>
    public double ElapsedSeconds { get; set; }

    /// <summary>Краткое описание результата.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Идентификаторы открытий.</summary>
    public List<string> Discoveries { get; set; } = new();

    /// <summary>Гуки наград (данные для хоста/мира).</summary>
    public List<LabRewardHook> Rewards { get; set; } = new();

    /// <summary>Сериализует результат в JSON схемы 1 (с нормализацией копии).</summary>
    public string ToJson() => LabJson.Serialize(Clamped());

    /// <summary>Разбирает и нормализует JSON результата схемы 1.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <returns>Результат.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён, версия схемы несовместима или результат незавершён.</exception>
    public static LabResult FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON результата лаборатории.");
        }

        try
        {
            LabResult? result = LabJson.Deserialize<LabResult>(json);
            if (result is null)
            {
                throw new InvalidDataException("JSON результата лаборатории не содержит объекта.");
            }

            if (result.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException($"Несовместимая версия схемы результата лаборатории: {result.SchemaVersion}.");
            }

            if (result.Outcome == LabOutcome.InProgress)
            {
                throw new InvalidDataException("Результат лаборатории не может быть незавершённым.");
            }

            result.Normalize();
            return result;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON результата лаборатории повреждён.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("JSON результата лаборатории имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON результата без исключения.</summary>
    /// <param name="json">JSON результата.</param>
    /// <param name="result">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out LabResult? result)
    {
        result = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            result = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Возвращает нормализованную копию результата.</summary>
    public LabResult Clamped()
    {
        LabResult copy = Clone();
        copy.Normalize();
        return copy;
    }

    /// <summary>Возвращает поверхностную копию результата без нормализации.</summary>
    public LabResult Clone()
    {
        var copy = new LabResult
        {
            SchemaVersion = SchemaVersion,
            Kind = Kind,
            Seed = Seed,
            Difficulty = Difficulty,
            Variant = Variant,
            Outcome = Outcome,
            Score = Score,
            Frames = Frames,
            ElapsedSeconds = ElapsedSeconds,
            Summary = Summary,
        };
        if (Discoveries is not null)
        {
            copy.Discoveries = new List<string>(Discoveries);
        }

        if (Rewards is not null)
        {
            for (int i = 0; i < Rewards.Count; i++)
            {
                if (Rewards[i] is not null)
                {
                    copy.Rewards.Add(Rewards[i].Clone());
                }
            }
        }

        return copy;
    }

    /// <summary>Нормализует поля результата: версию, перечисления, числа, открытия, награды, лимиты.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        if (!Enum.IsDefined(Kind))
        {
            Kind = LabKind.ParticleAccelerator;
        }

        Difficulty = LabConstants.ClampDifficulty(Difficulty);
        Variant = Math.Clamp(Variant, 0, LabConstants.MaxVariant);
        if (!Enum.IsDefined(Outcome) || Outcome == LabOutcome.InProgress)
        {
            Outcome = LabOutcome.Fail;
        }

        Score = Math.Clamp(Score, 0, LabConstants.MaxScore);
        Frames = Math.Clamp(Frames, 0, LabConstants.MaxFrames);
        ElapsedSeconds = double.IsNaN(ElapsedSeconds) || double.IsInfinity(ElapsedSeconds)
            ? 0.0
            : Math.Round(Math.Clamp(ElapsedSeconds, 0.0, LabConstants.MaxTimeLimitSeconds), 3, MidpointRounding.AwayFromZero);
        Summary = Truncate(Summary, LabConstants.MaxTextLength);

        var discoveries = new List<string>();
        if (Discoveries is not null)
        {
            for (int i = 0; i < Discoveries.Count && discoveries.Count < LabConstants.MaxDiscoveries; i++)
            {
                string? id = Discoveries[i];
                if (string.IsNullOrWhiteSpace(id) || id.Length > LabConstants.MaxIdLength)
                {
                    continue;
                }

                if (!LabDiscoveryCatalog.TryGet(id, out _) || discoveries.Contains(id))
                {
                    continue;
                }

                discoveries.Add(id);
            }
        }

        Discoveries = discoveries;

        var rewards = new List<LabRewardHook>();
        if (Rewards is not null)
        {
            for (int i = 0; i < Rewards.Count && rewards.Count < MaxRewards; i++)
            {
                LabRewardHook? hook = Rewards[i];
                if (hook is null || !IsKnownRewardKind(hook.Kind))
                {
                    continue;
                }

                string id = (hook.Id ?? string.Empty).Trim();
                if (id.Length == 0 || id.Length > LabConstants.MaxIdLength)
                {
                    continue;
                }

                rewards.Add(new LabRewardHook
                {
                    Kind = hook.Kind,
                    Id = id,
                    Amount = Math.Clamp(hook.Amount, 0, LabConstants.MaxRewardAmount),
                    Description = Truncate(hook.Description, LabConstants.MaxTextLength),
                });
            }
        }

        Rewards = rewards;
    }

    private static bool IsKnownRewardKind(string? kind)
        => string.Equals(kind, LabRewardKinds.ResearchPoints, StringComparison.Ordinal)
            || string.Equals(kind, LabRewardKinds.Blueprint, StringComparison.Ordinal)
            || string.Equals(kind, LabRewardKinds.Resource, StringComparison.Ordinal)
            || string.Equals(kind, LabRewardKinds.Achievement, StringComparison.Ordinal);

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}

/// <summary>
/// Детерминированные правила наград лабораторий: формируют только данные-хуки
/// (очки исследований, научные данные, чертежи, достижение) без изменения мира.
/// </summary>
public static class LabRewardRules
{
    /// <summary>Порог высокого счёта, дающий улучшенный чертёж и бонус очков.</summary>
    public const int HighScoreThreshold = 900;

    /// <summary>Строит список гуков наград по завершённой сессии и её результату.</summary>
    /// <param name="session">Завершённая сессия.</param>
    /// <param name="result">Результат сессии (или его заготовка с итогом и счётом).</param>
    /// <returns>Гуки наград в стабильном порядке.</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static List<LabRewardHook> Build(LabSession session, LabResult result)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(result);
        var hooks = new List<LabRewardHook>();
        LabOutcome outcome = result.Outcome;
        if (outcome == LabOutcome.InProgress)
        {
            return hooks;
        }

        int difficulty = LabConstants.ClampDifficulty(session.Difficulty);
        bool success = outcome == LabOutcome.Success;
        bool high = success && result.Score >= HighScoreThreshold;

        int basePoints = outcome switch
        {
            LabOutcome.Success => 100,
            LabOutcome.Partial => 40,
            _ => 10,
        };
        int points = (basePoints * difficulty) + (high ? 50 : 0);
        hooks.Add(new LabRewardHook
        {
            Kind = LabRewardKinds.ResearchPoints,
            Id = "research_points",
            Amount = points,
            Description = "Очки исследований",
        });

        if (!success)
        {
            return hooks;
        }

        LabInfo info = LabCatalog.Get(session.Kind);
        hooks.Add(new LabRewardHook
        {
            Kind = LabRewardKinds.Resource,
            Id = "research_data",
            Amount = high ? 2 : 1,
            Description = "Научные данные",
        });
        hooks.Add(new LabRewardHook
        {
            Kind = LabRewardKinds.Blueprint,
            Id = info.UnlockId,
            Amount = 1,
            Description = info.UnlockTitle,
        });
        if (high)
        {
            hooks.Add(new LabRewardHook
            {
                Kind = LabRewardKinds.Blueprint,
                Id = info.Tier2UnlockId,
                Amount = 1,
                Description = info.Tier2UnlockTitle,
            });
        }

        hooks.Add(new LabRewardHook
        {
            Kind = LabRewardKinds.Achievement,
            Id = info.AchievementId,
            Amount = 1,
            Description = info.AchievementTitle,
        });
        return hooks;
    }
}
